using System.Buffers.Binary;
using System.Collections.Concurrent;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Client.Network;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Client.Tests;

/// <summary>
/// A BACnet/IP network (an in-memory bus) with a client and a router. The router hosts virtual
/// network 5 with devices 2007 (MAC 7) and 2008 (MAC 8), like MS/TP devices behind a BACnet router.
/// </summary>
public sealed class RoutedRig : IAsyncDisposable
{
    public static readonly byte[] ClientMac = [192, 168, 1, 10, 0xBA, 0xC0];
    public static readonly byte[] RouterMac = [192, 168, 1, 30, 0xBA, 0xC0];
    public const ushort RemoteNetwork = 5;

    public InMemoryBus Bus { get; } = new();
    public BacnetNode Client { get; }
    public ClientTransactionHandler Transactions { get; }
    public BacnetNetworkLayer Router { get; } = new();
    public BacnetVirtualNetwork Hosted { get; }
    public ConcurrentQueue<(BacnetAddress Source, uint Instance)> IAms { get; } = new();

    public RoutedRig()
    {
        Client = new BacnetNode(NullLogger<BacnetNode>.Instance, Bus.Attach("IP", ClientMac));
        Transactions = new ClientTransactionHandler(NullLogger.Instance, Client, new BacnetDriverConfig { TimeoutMs = 2000 });
        Client.RegisterHandler(Transactions);
        Client.RegisterHandler(new IAmRecorder(IAms));
        Router.AddPort(Bus.Attach("IP", RouterMac));
        Hosted = new BacnetVirtualNetwork(Router, RemoteNetwork);
        AddDevice(2007, 7);
        AddDevice(2008, 8);
    }

    public async Task StartAsync()
    {
        await Client.StartAsync();
        await Router.StartAsync();
    }

    private void AddDevice(uint instance, byte mac)
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, instance);
        database.AddOrUpdateObject(new DeviceObject(deviceId, database, Array.Empty<IDeviceServiceCapability>()));
        database.AddOrUpdateObject(new BacnetObjectId(BacnetObjectType.AnalogOutput, 1), "AO-1");
        var handler = new DeviceDatabaseHandler(NullLogger.Instance, database, deviceId);
        IBacnetSender? sender = null;
        sender = Hosted.AddStation([mac], d => handler.HandleIncomingMessageAsync(sender!, d.Source, d.PduType, d.Apdu));
        handler.RegisterSender(sender);
    }

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync();
        Hosted.Dispose();
        await Router.DisposeAsync();
    }

    private sealed class IAmRecorder(ConcurrentQueue<(BacnetAddress, uint)> sink) : IBacnetServiceHandler
    {
        public string Name => "I-Am recorder";

        public Task<bool> HandleIncomingMessageAsync(IBacnetSender sender, BacnetAddress source, BacnetPduType pduType, ReadOnlyMemory<byte> apdu)
        {
            if (pduType == BacnetPduType.UnconfirmedRequest && apdu.Length > 2 && apdu.Span[1] == (byte)BacnetUnconfirmedServiceChoice.IAm)
            {
                var reader = new BacnetReader(apdu.Span[2..]);
                if (IAm.TryDecode(ref reader, out var iAm) && iAm != null)
                {
                    sink.Enqueue((source, iAm.IAmDeviceIdentifier.Instance));
                }
            }
            return Task.FromResult(false);
        }
    }
}

public class RoutingTests
{
    private static async Task Eventually(Func<bool> condition, int timeoutMs = 3000)
    {
        var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > until)
            {
                Assert.Fail("Condition not met in time.");
            }
            await Task.Delay(10);
        }
    }

    private static BacnetObjectId ReadObjectIdentifier(BacnetResponse<BacnetValue> response)
    {
        Assert.True(response.IsOk, response.ToString());
        return (BacnetObjectId)response.Value.RawValue!;
    }

    private static BacnetDevice Routed(uint instance, byte mac) => new(instance, new BacnetAddress(RoutedRig.RemoteNetwork, [mac]));

    [Fact]
    public async Task Reads_a_device_behind_a_router_without_discovering_it_first()
    {
        await using var rig = new RoutedRig();
        await rig.StartAsync();

        var ack = await rig.Transactions.ReadPropertyAsync(Routed(2007, 7), new BacnetObjectId(BacnetObjectType.Device, 2007), BacnetPropertyIdentifier.ObjectIdentifier);

        Assert.Equal(new BacnetObjectId(BacnetObjectType.Device, 2007), ReadObjectIdentifier(ack));
        Assert.True(rig.Client.Network.TryGetRoute(RoutedRig.RemoteNetwork, out var route));
        Assert.Equal(new BacnetAddress(0, RoutedRig.RouterMac), route.Router);
        // The request went to the router's IP address, with DNET/DADR for the device.
        var request = rig.Bus.Frames.First(f => f.From == new BacnetAddress(0, RoutedRig.ClientMac) && !f.Npdu.IsNetworkMessage);
        Assert.Equal(new BacnetAddress(0, RoutedRig.RouterMac), request.To);
        Assert.Equal(new BacnetAddress(RoutedRig.RemoteNetwork, [7]), request.Npdu.Destination);
        Assert.True(request.Npdu.ExpectingReply);
    }

    [Fact]
    public async Task Keeps_two_devices_behind_the_same_router_apart()
    {
        await using var rig = new RoutedRig();
        await rig.StartAsync();
        rig.Client.Network.AddRoute(RoutedRig.RemoteNetwork, "IP", new BacnetAddress(0, RoutedRig.RouterMac));

        // Both devices start their invoke IDs at 1, so the two requests share an invoke ID.
        var b = rig.Transactions.ReadPropertyAsync(Routed(2007, 7), new BacnetObjectId(BacnetObjectType.Device, 2007), BacnetPropertyIdentifier.ObjectIdentifier);
        var c = rig.Transactions.ReadPropertyAsync(Routed(2008, 8), new BacnetObjectId(BacnetObjectType.Device, 2008), BacnetPropertyIdentifier.ObjectIdentifier);

        Assert.Equal(2007u, ReadObjectIdentifier(await b).Instance);
        Assert.Equal(2008u, ReadObjectIdentifier(await c).Instance);
    }

    [Fact]
    public async Task Discovery_reports_routed_devices_with_their_own_address_and_learns_the_route()
    {
        await using var rig = new RoutedRig();
        await rig.StartAsync();

        var whoIs = BacnetMessageBuilder.BuildWhoIsPayload()!;
        await rig.Client.SendAsync(BacnetAddress.CreateBroadcast(0xFFFF), whoIs);

        await Eventually(() => rig.IAms.Count >= 2);
        Assert.Contains((new BacnetAddress(RoutedRig.RemoteNetwork, [7]), 2007u), rig.IAms);
        Assert.Contains((new BacnetAddress(RoutedRig.RemoteNetwork, [8]), 2008u), rig.IAms);
        Assert.True(rig.Client.Network.TryGetRoute(RoutedRig.RemoteNetwork, out var route));
        Assert.Equal(BacnetRouteSource.Learned, route.Source);
    }

    [Fact]
    public async Task A_hosted_device_answers_a_client_on_another_network_through_that_networks_router()
    {
        await using var rig = new RoutedRig();
        await rig.StartAsync();
        byte[] otherRouterMac = [192, 168, 1, 40, 0xBA, 0xC0];
        var otherRouter = rig.Bus.Attach("other", otherRouterMac);
        await otherRouter.StartAsync();

        // Workstation 9:03 reads device 2007 through the other router.
        var apdu = EncodeReadProperty(1, new BacnetObjectId(BacnetObjectType.Device, 2007), BacnetPropertyIdentifier.ObjectIdentifier);
        var request = Frame(new BacnetNpdu(false, true, 0, destination: new BacnetAddress(RoutedRig.RemoteNetwork, [7]), source: new BacnetAddress(9, [3]), hopCount: 254), apdu);
        await otherRouter.SendAsync(new BacnetAddress(0, RoutedRig.RouterMac), request);

        await Eventually(() => rig.Bus.Frames.Any(f => f.From == new BacnetAddress(0, RoutedRig.RouterMac) && !f.Npdu.IsNetworkMessage));
        var reply = rig.Bus.Frames.Single(f => f.From == new BacnetAddress(0, RoutedRig.RouterMac) && !f.Npdu.IsNetworkMessage);
        Assert.Equal(new BacnetAddress(0, otherRouterMac), reply.To); // unicast to the other router, not a broadcast
        Assert.Equal(new BacnetAddress(9, [3]), reply.Npdu.Destination);
        Assert.Equal(new BacnetAddress(RoutedRig.RemoteNetwork, [7]), reply.Npdu.Source);
    }

    [Fact]
    public async Task No_route_gives_a_typed_exception_after_asking_for_routers()
    {
        await using var rig = new RoutedRig();
        await rig.StartAsync();
        rig.Client.Network.RouteDiscoveryTimeout = TimeSpan.FromMilliseconds(200);

        var error = await Assert.ThrowsAsync<BacnetNoRouteException>(() =>
            rig.Client.SendAsync(new BacnetAddress(77, [1]), BacnetMessageBuilder.BuildWhoIsPayload()!));

        Assert.Equal(77, error.Network);
        Assert.Contains(rig.Bus.Frames, f => f.Npdu.IsNetworkMessage && f.Npdu.NetworkMessageType == (byte)BacnetNetworkMessageType.WhoIsRouterToNetwork);
    }

    [Fact]
    public async Task Reject_message_to_network_removes_a_learned_route()
    {
        await using var rig = new RoutedRig();
        await rig.StartAsync();
        byte[] otherMac = [192, 168, 1, 40, 0xBA, 0xC0];
        var other = rig.Bus.Attach("other", otherMac);
        await other.StartAsync();
        BacnetNetworkRejectedEventArgs? rejected = null;
        rig.Client.Network.NetworkRejected += (_, e) => rejected = e;

        await other.SendAsync(new BacnetAddress(0, RoutedRig.ClientMac), Frame(new BacnetNpdu(false, false, 0, source: new BacnetAddress(9, [3])), BacnetMessageBuilder.BuildWhoIsPayload()!));
        await Eventually(() => rig.Client.Network.TryGetRoute(9, out _));

        await other.SendAsync(new BacnetAddress(0, RoutedRig.ClientMac), Frame(new BacnetNpdu(true, false, 0, networkMessageType: 3), [1, 0, 9]));
        await Eventually(() => rejected != null);

        Assert.False(rig.Client.Network.TryGetRoute(9, out _));
        Assert.Equal(9, rejected!.Network);
        Assert.Equal(BacnetRejectMessageReason.NotDirectlyConnected, rejected.Reason);
    }

    [Fact]
    public async Task A_configured_route_is_not_replaced_by_a_learned_one()
    {
        await using var rig = new RoutedRig();
        await rig.StartAsync();
        byte[] otherMac = [192, 168, 1, 40, 0xBA, 0xC0];
        var other = rig.Bus.Attach("other", otherMac);
        await other.StartAsync();
        rig.Client.Network.AddRoute(9, "IP", new BacnetAddress(0, RoutedRig.RouterMac));

        await other.SendAsync(new BacnetAddress(0, RoutedRig.ClientMac), Frame(new BacnetNpdu(false, false, 0, source: new BacnetAddress(9, [3])), BacnetMessageBuilder.BuildWhoIsPayload()!));
        await Task.Delay(100);

        Assert.True(rig.Client.Network.TryGetRoute(9, out var route));
        Assert.Equal(BacnetRouteSource.Configured, route.Source);
        Assert.Equal(new BacnetAddress(0, RoutedRig.RouterMac), route.Router);
    }

    [Fact]
    public async Task The_router_answers_who_is_router_only_for_its_networks()
    {
        await using var rig = new RoutedRig();
        await rig.StartAsync();

        await rig.Client.Network.WhoIsRouterToNetworkAsync(6);
        await Task.Delay(100);
        Assert.DoesNotContain(rig.Bus.Frames, IAmRouter);

        await rig.Client.Network.WhoIsRouterToNetworkAsync(RoutedRig.RemoteNetwork);
        await Eventually(() => rig.Bus.Frames.Any(IAmRouter));
        var answer = rig.Bus.Frames.First(IAmRouter);
        Assert.Null(answer.To);
        Assert.True(rig.Client.Network.TryGetRoute(RoutedRig.RemoteNetwork, out var route));
        Assert.Equal(BacnetRouteSource.Announced, route.Source);
    }

    [Fact]
    public async Task Hosted_devices_reach_each_other_without_leaving_the_router()
    {
        await using var rig = new RoutedRig();
        await rig.StartAsync();
        var received = new TaskCompletionSource<BacnetAddress>();
        rig.Hosted.AddStation([9], d => { received.TrySetResult(d.Source); return Task.CompletedTask; });

        await rig.Hosted.GetSender([7]).SendAsync(new BacnetAddress(RoutedRig.RemoteNetwork, [9]), BacnetMessageBuilder.BuildWhoIsPayload()!);

        Assert.Equal(new BacnetAddress(RoutedRig.RemoteNetwork, [7]), await received.Task.WaitAsync(TimeSpan.FromSeconds(2)));
        Assert.DoesNotContain(rig.Bus.Frames, f => f.From == new BacnetAddress(0, RoutedRig.RouterMac) && !f.Npdu.IsNetworkMessage);
    }

    private static bool IAmRouter(InMemoryBus.Frame f) =>
        f.Npdu.IsNetworkMessage && f.Npdu.NetworkMessageType == (byte)BacnetNetworkMessageType.IAmRouterToNetwork;

    private static byte[] Frame(BacnetNpdu npdu, byte[] body)
    {
        var buffer = new byte[64 + body.Length];
        Assert.True(BacnetNpduCodec.TryEncode(buffer, npdu, out var written));
        body.CopyTo(buffer, written);
        return buffer[..(written + body.Length)];
    }

    private static byte[] EncodeReadProperty(byte invokeId, BacnetObjectId objectId, BacnetPropertyIdentifier property)
    {
        var buffer = new byte[64];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetApduCodec.TryEncodeConfirmedRequest(ref writer, false, false, true, 6, 5, invokeId));
        Assert.True(writer.TryWriteByte((byte)BacnetConfirmedServiceChoice.ReadProperty));
        Assert.True(ReadProperty.TryEncode(ref writer, new Bacnet.Core.Services.BacnetConfirmedServiceRequest.ReadProperty(objectId, property, null)));
        return buffer[..writer.WrittenBytes];
    }
}