using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Bacnet.Core;

namespace Bacnet.Net.IP.Tests;

public class BacnetIpDataLinkTests
{
    private static int FreePort()
    {
        using var probe = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        return ((IPEndPoint)probe.Client.LocalEndPoint!).Port;
    }

    private static BacnetAddress Mac(IPEndPoint endpoint)
    {
        var mac = new byte[6];
        endpoint.Address.GetAddressBytes().CopyTo(mac, 0);
        BinaryPrimitives.WriteUInt16BigEndian(mac.AsSpan(4), (ushort)endpoint.Port);
        return new BacnetAddress(0, mac);
    }

    private static byte[] Bvlc(BvlcFunction function, byte[] body)
    {
        var frame = new byte[4 + body.Length];
        BvlcCodec.TryEncode(frame, function, body.Length);
        body.CopyTo(frame, 4);
        return frame;
    }

    [Fact]
    public async Task Unicast_frames_arrive_with_the_senders_address()
    {
        await using var a = new BacnetIpDataLink(IPAddress.Loopback, FreePort());
        await using var b = new BacnetIpDataLink(IPAddress.Loopback, FreePort());
        var received = new TaskCompletionSource<BacnetMessageReceivedEventArgs>();
        b.MessageReceived += (_, e) => received.TrySetResult(e);
        await a.StartAsync();
        await b.StartAsync();

        await a.SendAsync(b.LocalAddress, new byte[] { 0x01, 0x00, 0x10, 0x08 });
        var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.Equal(a.LocalAddress, message.SourceAddress);
        Assert.Equal(new byte[] { 0x01, 0x00, 0x10, 0x08 }, message.Payload.ToArray());
        Assert.Equal("BACnet/IP", message.DataLinkName);
    }

    [Fact]
    public async Task An_exclusive_port_cannot_be_bound_twice()
    {
        var port = FreePort();
        await using var first = new BacnetIpDataLink(IPAddress.Loopback, port);

        var error = Assert.Throws<InvalidOperationException>(() => new BacnetIpDataLink(IPAddress.Loopback, port));
        Assert.Contains("already in use", error.Message);
    }

    [Fact]
    public async Task Shared_links_can_bind_the_same_port()
    {
        var port = FreePort();
        var shared = new BacnetIpDataLinkOptions { LocalAddress = IPAddress.Loopback, Port = port, PortSharing = BacnetIpPortSharing.Shared };
        await using var first = new BacnetIpDataLink(shared);
        await using var second = new BacnetIpDataLink(shared);

        Assert.Equal(port, second.BoundEndPoint.Port);
    }

    [Fact]
    public async Task A_foreign_device_registers_re_registers_distributes_broadcasts_and_receives_forwarded_frames()
    {
        using var bbmd = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var bbmdEndpoint = (IPEndPoint)bbmd.Client.LocalEndPoint!;
        await using var link = new BacnetIpDataLink(new BacnetIpDataLinkOptions
        {
            LocalAddress = IPAddress.Loopback,
            Port = FreePort(),
            ForeignDeviceBbmds = [bbmdEndpoint],
            ForeignDeviceTimeToLive = TimeSpan.FromSeconds(2)
        });
        var results = new List<BvlcResult>();
        link.BvlcResultReceived += (_, r) => { lock (results) results.Add(r); };
        var forwarded = new TaskCompletionSource<BacnetMessageReceivedEventArgs>();
        link.MessageReceived += (_, e) => forwarded.TrySetResult(e);
        await link.StartAsync();

        // Register-Foreign-Device with the TTL.
        var register = await bbmd.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal((byte)BvlcFunction.RegisterForeignDevice, register.Buffer[1]);
        Assert.Equal(2, BinaryPrimitives.ReadUInt16BigEndian(register.Buffer.AsSpan(4, 2)));
        await bbmd.SendAsync(Bvlc(BvlcFunction.BvlcResult, [0, 0]), register.RemoteEndPoint);
        var until = DateTime.UtcNow.AddSeconds(2);
        while (!link.ForeignDeviceRegistrations.Single().Registered && DateTime.UtcNow < until) await Task.Delay(10);
        Assert.True(link.ForeignDeviceRegistrations.Single().Registered);

        // Broadcasts go to the BBMD.
        await link.BroadcastAsync(new byte[] { 0x01, 0x20, 0xFF, 0xFF, 0x00, 0xFF, 0x10, 0x08 });
        var distribute = await bbmd.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal((byte)BvlcFunction.DistributeBroadcastToNetwork, distribute.Buffer[1]);

        // Forwarded-NPDU carries the original sender.
        var original = new IPEndPoint(IPAddress.Parse("192.168.5.20"), 47808);
        var body = new byte[6 + 4];
        Mac(original).CopyMacTo(body);
        new byte[] { 0x01, 0x00, 0x10, 0x08 }.CopyTo(body, 6);
        await bbmd.SendAsync(Bvlc(BvlcFunction.ForwardedNpdu, body), register.RemoteEndPoint);
        var message = await forwarded.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(Mac(original), message.SourceAddress);

        // Re-registration before the TTL ends (at half of it).
        var again = await bbmd.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal((byte)BvlcFunction.RegisterForeignDevice, again.Buffer[1]);

        // A NAK is reported and clears the registration.
        await bbmd.SendAsync(Bvlc(BvlcFunction.BvlcResult, [0x00, 0x30]), again.RemoteEndPoint);
        until = DateTime.UtcNow.AddSeconds(2);
        while (link.ForeignDeviceRegistrations.Single().Registered && DateTime.UtcNow < until) await Task.Delay(10);
        Assert.False(link.ForeignDeviceRegistrations.Single().Registered);
        lock (results) Assert.Contains(results, r => r.ResultCode == 0x0030);
    }

    [Fact]
    public void Dispose_does_not_block()
    {
        var link = new BacnetIpDataLink(IPAddress.Loopback, FreePort());
        link.StartAsync().GetAwaiter().GetResult();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        link.Dispose();
        Assert.True(watch.ElapsedMilliseconds < 1000);
    }

    [Fact]
    public void Local_interfaces_include_loopback_with_a_broadcast_address()
    {
        var interfaces = BacnetIpInterfaces.GetIPv4Interfaces();
        Assert.Contains(interfaces, i => i.Address.Equals(IPAddress.Loopback));
        Assert.True(BacnetIpInterfaces.IsLocalAddress(IPAddress.Loopback));
    }
}