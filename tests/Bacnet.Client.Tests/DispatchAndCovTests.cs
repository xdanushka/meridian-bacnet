using System.Collections.Concurrent;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.IO;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Client.Tests;

public class DispatchAndCovTests
{
    private static readonly BacnetDevice B = new(2007, new BacnetAddress(RoutedRig.RemoteNetwork, [7]));
    private static readonly BacnetObjectId Ao1 = new(BacnetObjectType.AnalogOutput, 1);

    private sealed class CountingHandler(string name, bool claims) : IBacnetServiceHandler
    {
        public int Calls;
        public readonly ConcurrentQueue<byte> Order = new();
        public string Name => name;
        public async Task<bool> HandleIncomingMessageAsync(IBacnetSender sender, BacnetAddress source, BacnetPduType pduType, ReadOnlyMemory<byte> apdu)
        {
            Interlocked.Increment(ref Calls);
            if (pduType == BacnetPduType.UnconfirmedRequest && apdu.Length > 2)
            {
                await Task.Delay(Random.Shared.Next(0, 5));
                Order.Enqueue(apdu.Span[^1]);
            }
            return claims;
        }
    }

    private static async Task<(InMemoryBus Bus, BacnetNode Node, InMemoryLink Peer)> NodeAsync()
    {
        var bus = new InMemoryBus();
        var node = new BacnetNode(NullLogger<BacnetNode>.Instance, bus.Attach("IP", 10, 0, 0, 1, 0xBA, 0xC0));
        var peer = bus.Attach("peer", 10, 0, 0, 2, 0xBA, 0xC0);
        await node.StartAsync();
        await peer.StartAsync();
        return (bus, node, peer);
    }

    private static byte[] Local(byte[] apdu)
    {
        var buffer = new byte[apdu.Length + 2];
        buffer[0] = 1;
        buffer[1] = (byte)(apdu.Length > 0 && apdu[0] >> 4 == 0 ? 0x04 : 0);
        apdu.CopyTo(buffer, 2);
        return buffer;
    }

    [Fact]
    public async Task A_confirmed_request_goes_only_to_the_handler_registered_for_its_service()
    {
        var (bus, node, peer) = await NodeAsync();
        await using var _ = node;
        var owner = new CountingHandler("owner", claims: true);
        var other = new CountingHandler("other", claims: true);
        node.RegisterHandler(other);
        node.RegisterConfirmedServiceHandler(BacnetConfirmedServiceChoice.ReadProperty, owner);

        // ReadProperty, invoke ID 1.
        await peer.SendAsync(new BacnetAddress(0, [10, 0, 0, 1, 0xBA, 0xC0]), Local([0x00, 0x05, 0x01, 0x0C, 0x0C, 0x02, 0x00, 0x00, 0x01, 0x19, 0x4D]));
        await Task.Delay(200);

        Assert.Equal(1, owner.Calls);
        Assert.Equal(0, other.Calls);
    }

    [Fact]
    public async Task A_confirmed_request_nobody_handles_is_rejected()
    {
        var (bus, node, peer) = await NodeAsync();
        await using var _ = node;
        node.RegisterHandler(new CountingHandler("ignores", claims: false));

        await peer.SendAsync(new BacnetAddress(0, [10, 0, 0, 1, 0xBA, 0xC0]), Local([0x00, 0x05, 0x07, 0x0C, 0x0C, 0x02, 0x00, 0x00, 0x01, 0x19, 0x4D]));
        await Task.Delay(200);

        var reply = Assert.Single(bus.Frames, f => f.From == new BacnetAddress(0, [10, 0, 0, 1, 0xBA, 0xC0]));
        var apdu = reply.Payload.AsSpan(2);
        Assert.Equal(BacnetPduType.Reject, (BacnetPduType)(apdu[0] >> 4));
        Assert.Equal(7, apdu[1]);
        Assert.Equal((byte)BacnetRejectReason.UnrecognizedService, apdu[2]);
    }

    [Fact]
    public async Task Requests_from_one_peer_are_handled_in_order()
    {
        var (bus, node, peer) = await NodeAsync();
        await using var _ = node;
        var handler = new CountingHandler("order", claims: true);
        node.RegisterHandler(handler);

        for (byte i = 0; i < 30; i++)
        {
            // Unconfirmed private-transfer-like APDU; the last byte carries the sequence.
            await peer.SendAsync(new BacnetAddress(0, [10, 0, 0, 1, 0xBA, 0xC0]), Local([0x10, 0x04, i]));
        }
        var until = DateTime.UtcNow.AddSeconds(3);
        while (handler.Order.Count < 30 && DateTime.UtcNow < until) await Task.Delay(10);

        Assert.Equal(Enumerable.Range(0, 30).Select(i => (byte)i), handler.Order.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_subscription_manager_collects_COV_values(bool confirmed)
    {
        await using var rig = new RoutedRig();
        var notifications = new BacnetNotificationHandler();
        notifications.Attach(rig.Client);
        await rig.StartAsync();
        rig.Client.Network.AddRoute(RoutedRig.RemoteNetwork, "IP", new BacnetAddress(0, RoutedRig.RouterMac));
        using var manager = new BacnetCovSubscriptionManager(rig.Transactions, notifications, 77, TimeSpan.FromSeconds(60), confirmedNotifications: confirmed);
        var changed = new TaskCompletionSource();
        manager.Changed += (_, _) => changed.TrySetResult();

        var state = await manager.EnsureAsync(B, Ao1);
        Assert.True(state.Subscribed, state.LastResponse.ToString());
        Assert.True((await rig.Transactions.WritePropertyAsync(B, Ao1, BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(55f), priority: (BacnetPriority)8)).IsOk);
        await changed.Task.WaitAsync(TimeSpan.FromSeconds(3));
        await Task.Delay(100);

        state = await manager.EnsureAsync(B, Ao1);
        Assert.Equal(55f, Convert.ToSingle(state.Values[BacnetPropertyIdentifier.PresentValue].RawValue));
        if (confirmed)
        {
            // The handler acknowledged every confirmed notification once: no retries on the bus.
            var notificationsSent = rig.Bus.Frames.Count(f => f.From == new BacnetAddress(0, RoutedRig.RouterMac) && f.Payload.Length > 8 && f.Payload[f.Payload.Length - 0 - 1] != 0 && IsConfirmedCov(f.Payload));
            var acks = rig.Bus.Frames.Count(f => f.From == new BacnetAddress(0, RoutedRig.ClientMac) && IsSimpleAck(f.Payload, BacnetConfirmedServiceChoice.ConfirmedCovNotification));
            Assert.Equal(notificationsSent, acks);
        }
        await manager.StopAllAsync();
    }

    private static bool IsConfirmedCov(byte[] frame) =>
        BacnetNpduCodec.TryDecode(frame, out var npdu, out var n) && !npdu.IsNetworkMessage && frame.Length > n + 3
        && frame[n] >> 4 == 0 && frame[n + 3] == (byte)BacnetConfirmedServiceChoice.ConfirmedCovNotification;

    private static bool IsSimpleAck(byte[] frame, BacnetConfirmedServiceChoice service) =>
        BacnetNpduCodec.TryDecode(frame, out var npdu, out var n) && !npdu.IsNetworkMessage && frame.Length >= n + 3
        && frame[n] >> 4 == 2 && frame[n + 2] == (byte)service;
}