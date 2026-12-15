using System.Net.WebSockets;
using Bacnet.Net.SC.Hub;

namespace Bacnet.Net.SC.Tests;

public class HubFunctionTests
{
    private static readonly byte[] Npdu = [0x01, 0x20, 0xFF, 0xFF, 0x00, 0xFF, 0x10, 0x08];

    [Fact]
    public async Task Connect_accept_carries_hub_identity_and_request_message_id()
    {
        await using var server = await HubServer.StartAsync(o => o.HubDeviceVmac = new ScVmac(0, 0, 0, 0, 0, 9));
        await using var node = await TestNode.ConnectAsync(server, TestNode.MakeVmac(1), handshake: false);

        var reply = await node.HandshakeAsync();

        Assert.Equal(ScMessageFunction.ConnectAccept, reply.Function);
        Assert.True(ScConnectPayload.TryParse(reply.Payload.Span, out var payload));
        Assert.Equal(new ScVmac(0, 0, 0, 0, 0, 9), payload.Vmac);
        await Wait.UntilAsync(() => server.Hub.ConnectedCount == 1);
    }

    [Fact]
    public async Task Duplicate_vmac_with_different_uuid_is_refused_with_nak_151()
    {
        await using var server = await HubServer.StartAsync();
        var vmac = TestNode.MakeVmac(2);
        await using var first = await TestNode.ConnectAsync(server, vmac);
        await using var second = await TestNode.ConnectAsync(server, vmac, handshake: false);

        var reply = await second.HandshakeAsync();

        Assert.Equal(ScMessageFunction.BvlcResult, reply.Function);
        Assert.True(ScBvlcResultPayload.TryParse(reply.Payload.Span, out var result));
        Assert.True(result.IsNak);
        Assert.Equal(ScConstants.ErrorCodeNodeDuplicateVmac, result.ErrorCode);
        Assert.True(await second.WaitClosedAsync());
        Assert.Equal(1, server.Hub.ConnectedCount);
    }

    [Fact]
    public async Task Reconnect_with_same_uuid_replaces_old_session_and_new_session_stays_reachable()
    {
        await using var server = await HubServer.StartAsync();
        var uuid = Guid.NewGuid();
        var vmac = TestNode.MakeVmac(3);
        await using var sender = await TestNode.ConnectAsync(server, TestNode.MakeVmac(30));
        await using var oldSession = await TestNode.ConnectAsync(server, vmac, uuid);
        await using var newSession = await TestNode.ConnectAsync(server, vmac, uuid);

        Assert.True(await oldSession.WaitClosedAsync());
        // Give the old session's cleanup time to run; before the fix it removed the new session's entries.
        await Task.Delay(300);
        Assert.Equal(2, server.Hub.ConnectedCount);

        await sender.SendAsync(ScMessage.CreateEncapsulatedNpdu(null, vmac, Npdu));
        var received = await newSession.ReceiveAsync();
        Assert.NotNull(received);
        Assert.Equal(ScMessageFunction.EncapsulatedNpdu, received!.Function);
        Assert.Equal(sender.Vmac, received.Originating);
    }

    [Fact]
    public async Task Disconnect_events_fire_once_per_session_on_replacement()
    {
        await using var server = await HubServer.StartAsync();
        var disconnects = 0;
        server.Hub.NodeDisconnected += (_, e) => Interlocked.Increment(ref disconnects);
        var uuid = Guid.NewGuid();
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(4), uuid);
        await using var b = await TestNode.ConnectAsync(server, TestNode.MakeVmac(4), uuid);
        Assert.True(await a.WaitClosedAsync());
        await Task.Delay(300);

        Assert.Equal(1, disconnects);
        Assert.Single(server.Hub.ConnectedNodes);
    }

    [Fact]
    public async Task Broadcast_is_delivered_exactly_once_to_every_other_node()
    {
        await using var server = await HubServer.StartAsync();
        var nodes = new List<TestNode>();
        for (var i = 0; i < 5; i++)
        {
            nodes.Add(await TestNode.ConnectAsync(server, TestNode.MakeVmac(100 + i)));
        }

        try
        {
            var broadcast = ScMessage.CreateEncapsulatedNpdu(null, ScVmac.Broadcast, Npdu, 0x4242);
            await nodes[0].SendAsync(broadcast);

            foreach (var receiver in nodes.Skip(1))
            {
                var message = await receiver.ReceiveAsync();
                Assert.NotNull(message);
                Assert.Equal(nodes[0].Vmac, message!.Originating);
                Assert.True(message.IsBroadcast);
                Assert.Equal(0x4242, message.MessageId);
                Assert.Null(await receiver.ReceiveAsync(TimeSpan.FromMilliseconds(300)));
            }

            Assert.Null(await nodes[0].ReceiveAsync(TimeSpan.FromMilliseconds(300)));
            var stats = server.Hub.GetStatistics();
            Assert.Equal(1, stats.BroadcastsReceived);
            Assert.Equal(4, stats.BroadcastDeliveries);
        }
        finally
        {
            foreach (var node in nodes)
            {
                await node.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task Unicast_forwarding_removes_destination_sets_origin_and_keeps_options()
    {
        await using var server = await HubServer.StartAsync();
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(5));
        await using var b = await TestNode.ConnectAsync(server, TestNode.MakeVmac(6));

        var message = new ScMessage
        {
            Function = ScMessageFunction.EncapsulatedNpdu,
            MessageId = 0x0101,
            Destination = b.Vmac,
            DestinationOptions = [new ScHeaderOption(ScHeaderOption.TypeProprietary, false, new byte[] { 0, 5, 1 })],
            DataOptions = [new ScHeaderOption(ScHeaderOption.TypeSecurePath, false, ReadOnlyMemory<byte>.Empty)],
            Payload = Npdu
        };
        await a.SendAsync(message);

        var received = await b.ReceiveAsync();
        Assert.NotNull(received);
        Assert.Equal(a.Vmac, received!.Originating);
        Assert.Null(received.Destination);
        Assert.Equal(0x0101, received.MessageId);
        Assert.Single(received.DestinationOptions);
        Assert.Single(received.DataOptions);
        Assert.Equal(Npdu, received.Payload.ToArray());
    }

    [Fact]
    public async Task Unicast_to_unknown_vmac_is_counted_as_undeliverable()
    {
        await using var server = await HubServer.StartAsync();
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(7));
        await a.SendAsync(ScMessage.CreateEncapsulatedNpdu(null, TestNode.MakeVmac(999), Npdu));
        await Wait.UntilAsync(() => server.Hub.GetStatistics().Undeliverable == 1);
        Assert.Null(await a.ReceiveAsync(TimeSpan.FromMilliseconds(200)));
    }

    [Fact]
    public async Task Concurrent_senders_to_one_node_deliver_every_frame()
    {
        await using var server = await HubServer.StartAsync();
        await using var target = await TestNode.ConnectAsync(server, TestNode.MakeVmac(8));
        var senders = new List<TestNode>();
        for (var i = 0; i < 4; i++)
        {
            senders.Add(await TestNode.ConnectAsync(server, TestNode.MakeVmac(80 + i)));
        }

        const int perSender = 250;
        try
        {
            await Task.WhenAll(senders.Select(async sender =>
            {
                for (var i = 0; i < perSender; i++)
                {
                    await sender.SendAsync(ScMessage.CreateEncapsulatedNpdu(null, target.Vmac, Npdu));
                }
            }));

            var count = 0;
            while (await target.ReceiveAsync(TimeSpan.FromSeconds(2)) != null)
            {
                count++;
                if (count == senders.Count * perSender)
                {
                    break;
                }
            }

            Assert.Equal(senders.Count * perSender, count);
            Assert.Equal(0, server.Hub.GetStatistics().FramesDropped);
        }
        finally
        {
            foreach (var sender in senders)
            {
                await sender.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task Oversize_frame_is_discarded_and_connection_stays_open()
    {
        await using var server = await HubServer.StartAsync(o => o.MaxBvlcLengthAccepted = 1000);
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(9));
        await using var b = await TestNode.ConnectAsync(server, TestNode.MakeVmac(10));

        await a.SendAsync(ScMessage.CreateEncapsulatedNpdu(null, b.Vmac, new byte[5000]));
        await Wait.UntilAsync(() => server.Hub.GetStatistics().OversizeFrames == 1);

        await a.SendAsync(ScMessage.CreateEncapsulatedNpdu(null, b.Vmac, Npdu));
        var received = await b.ReceiveAsync();
        Assert.NotNull(received);
        Assert.Equal(Npdu, received!.Payload.ToArray());
    }

    [Fact]
    public async Task Heartbeat_request_is_acknowledged_with_same_message_id()
    {
        await using var server = await HubServer.StartAsync();
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(11));
        await a.SendAsync(ScMessage.CreateConnectionLevel(ScMessageFunction.HeartbeatRequest, messageId: 0x7777));
        var reply = await a.ReceiveAsync();
        Assert.Equal(ScMessageFunction.HeartbeatAck, reply!.Function);
        Assert.Equal(0x7777, reply.MessageId);
    }

    [Fact]
    public async Task Silent_node_is_dropped_after_heartbeat_timeout()
    {
        await using var server = await HubServer.StartAsync(o => o.AcceptingHeartbeatTimeout = TimeSpan.FromMilliseconds(800));
        ScDisconnectReason? reason = null;
        server.Hub.NodeDisconnected += (_, e) => reason = e.Reason;
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(12));

        Assert.True(await a.WaitClosedAsync(TimeSpan.FromSeconds(5)));
        await Wait.UntilAsync(() => reason != null);
        Assert.Equal(ScDisconnectReason.HeartbeatTimeout, reason);
        Assert.Equal(0, server.Hub.ConnectedCount);
    }

    [Fact]
    public async Task Socket_without_connect_request_is_closed_after_handshake_timeout()
    {
        await using var server = await HubServer.StartAsync(o => o.ConnectWaitTimeout = TimeSpan.FromMilliseconds(500));
        ScDisconnectReason? reason = null;
        server.Hub.ConnectionRejected += (_, e) => reason = e.Reason;
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(13), handshake: false);

        Assert.True(await a.WaitClosedAsync(TimeSpan.FromSeconds(5)));
        await Wait.UntilAsync(() => reason != null);
        Assert.Equal(ScDisconnectReason.HandshakeTimeout, reason);
        Assert.Equal(0, server.Hub.PendingHandshakeCount);
    }

    [Fact]
    public async Task Unknown_function_gets_bvlc_function_unknown_nak()
    {
        await using var server = await HubServer.StartAsync();
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(14));
        await a.SendRawAsync([0x1F, 0x00, 0x55, 0x66]);

        var reply = await a.ReceiveAsync();
        Assert.Equal(ScMessageFunction.BvlcResult, reply!.Function);
        Assert.Equal(0x5566, reply.MessageId);
        Assert.True(ScBvlcResultPayload.TryParse(reply.Payload.Span, out var result));
        Assert.Equal(ScConstants.ErrorCodeBvlcFunctionUnknown, result.ErrorCode);
    }

    [Fact]
    public async Task Encapsulated_npdu_without_destination_gets_header_encoding_nak()
    {
        await using var server = await HubServer.StartAsync();
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(15));
        await a.SendAsync(ScMessage.CreateEncapsulatedNpdu(null, null, Npdu, 0x0909));

        var reply = await a.ReceiveAsync();
        Assert.Equal(ScMessageFunction.BvlcResult, reply!.Function);
        Assert.True(ScBvlcResultPayload.TryParse(reply.Payload.Span, out var result));
        Assert.Equal(ScMessageFunction.EncapsulatedNpdu, result.ForFunction);
        Assert.Equal(ScConstants.ErrorCodeHeaderEncodingError, result.ErrorCode);
    }

    [Fact]
    public async Task Must_understand_destination_option_on_heartbeat_gets_header_not_understood()
    {
        await using var server = await HubServer.StartAsync();
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(16));
        await a.SendAsync(new ScMessage
        {
            Function = ScMessageFunction.HeartbeatRequest,
            MessageId = 3,
            DestinationOptions = [new ScHeaderOption(ScHeaderOption.TypeProprietary, true, new byte[] { 0, 1, 2 })]
        });

        var reply = await a.ReceiveAsync();
        Assert.True(ScBvlcResultPayload.TryParse(reply!.Payload.Span, out var result));
        Assert.Equal(ScConstants.ErrorCodeHeaderNotUnderstood, result.ErrorCode);
        Assert.NotEqual(0, result.ErrorHeaderMarker);
    }

    [Fact]
    public async Task Text_websocket_message_closes_connection()
    {
        await using var server = await HubServer.StartAsync();
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(17));
        await a.SendTextAsync("hello");
        Assert.True(await a.WaitClosedAsync());
    }

    [Fact]
    public async Task Disconnect_request_from_node_is_acknowledged()
    {
        await using var server = await HubServer.StartAsync();
        ScDisconnectReason? reason = null;
        server.Hub.NodeDisconnected += (_, e) => reason = e.Reason;
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(18));
        await a.SendAsync(ScMessage.CreateConnectionLevel(ScMessageFunction.DisconnectRequest, messageId: 0x0A0A));

        var reply = await a.ReceiveAsync();
        Assert.Equal(ScMessageFunction.DisconnectAck, reply!.Function);
        Assert.Equal(0x0A0A, reply.MessageId);
        Assert.True(await a.WaitClosedAsync());
        await Wait.UntilAsync(() => reason != null);
        Assert.Equal(ScDisconnectReason.DisconnectRequested, reason);
    }

    [Fact]
    public async Task Shutdown_sends_disconnect_request_to_every_node()
    {
        await using var server = await HubServer.StartAsync();
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(19));
        await using var b = await TestNode.ConnectAsync(server, TestNode.MakeVmac(20));

        var shutdown = server.Hub.ShutdownAsync(TimeSpan.FromSeconds(5));
        foreach (var node in new[] { a, b })
        {
            var request = await node.ReceiveAsync();
            Assert.Equal(ScMessageFunction.DisconnectRequest, request!.Function);
            await node.SendAsync(ScMessage.CreateConnectionLevel(ScMessageFunction.DisconnectAck, messageId: request.MessageId));
        }

        await shutdown;
        Assert.True(await a.WaitClosedAsync());
        Assert.True(await b.WaitClosedAsync());
        Assert.Equal(0, server.Hub.ConnectedCount);
    }

    [Fact]
    public async Task Administrative_disconnect_closes_one_session()
    {
        await using var server = await HubServer.StartAsync(o => o.DisconnectWaitTimeout = TimeSpan.FromMilliseconds(300));
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(21));
        await using var b = await TestNode.ConnectAsync(server, TestNode.MakeVmac(22));
        var sessionId = server.Hub.GetSessions().Single(s => s.Vmac == a.Vmac).SessionId;

        Assert.True(await server.Hub.DisconnectSessionAsync(sessionId));
        var request = await a.ReceiveAsync();
        Assert.Equal(ScMessageFunction.DisconnectRequest, request!.Function);
        Assert.True(await a.WaitClosedAsync());
        Assert.Equal(1, server.Hub.ConnectedCount);
    }

    [Fact]
    public async Task Connection_limit_refuses_additional_nodes()
    {
        await using var server = await HubServer.StartAsync(o => o.MaxConnections = 2);
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(23));
        await using var b = await TestNode.ConnectAsync(server, TestNode.MakeVmac(24));
        await using var c = await TestNode.ConnectAsync(server, TestNode.MakeVmac(25), handshake: false);

        var reply = await c.HandshakeAsync();
        Assert.Equal(ScMessageFunction.BvlcResult, reply.Function);
        Assert.True(await c.WaitClosedAsync());
        Assert.Equal(2, server.Hub.ConnectedCount);
    }

    [Fact]
    public async Task Frame_observer_sees_received_and_sent_frames()
    {
        await using var server = await HubServer.StartAsync();
        var observer = new RecordingObserver();
        server.Hub.FrameObserver = observer;
        await using var a = await TestNode.ConnectAsync(server, TestNode.MakeVmac(26));
        await using var b = await TestNode.ConnectAsync(server, TestNode.MakeVmac(27));
        await a.SendAsync(ScMessage.CreateEncapsulatedNpdu(null, b.Vmac, Npdu));
        Assert.NotNull(await b.ReceiveAsync());

        await Wait.UntilAsync(() => observer.Count(ScFrameDirection.Received) >= 3 && observer.Count(ScFrameDirection.Sent) >= 3);
    }

    [Fact]
    public async Task Slow_consumer_is_disconnected_when_queue_stays_full()
    {
        await using var server = await HubServer.StartAsync(o =>
        {
            o.SendQueueCapacity = 16;
            o.SlowConsumerTimeout = TimeSpan.FromMilliseconds(200);
        });
        var reasons = new List<ScDisconnectReason>();
        server.Hub.NodeDisconnected += (_, e) => { lock (reasons) reasons.Add(e.Reason); };

        // A node that never reads: open a raw WebSocket and complete the handshake by hand.
        using var stalled = new ClientWebSocket();
        stalled.Options.AddSubProtocol(ScConstants.HubSubProtocol);
        await stalled.ConnectAsync(server.Uri, CancellationToken.None);
        var stalledVmac = TestNode.MakeVmac(28);
        await stalled.SendAsync(ScMessage.CreateConnectRequest(stalledVmac, Guid.NewGuid()).ToBytes(), WebSocketMessageType.Binary, true, CancellationToken.None);
        await Wait.UntilAsync(() => server.Hub.ConnectedCount == 1);

        await using var sender = await TestNode.ConnectAsync(server, TestNode.MakeVmac(29));
        var big = new byte[60_000];
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            lock (reasons)
            {
                if (reasons.Contains(ScDisconnectReason.SlowConsumer))
                {
                    break;
                }
            }

            await sender.SendAsync(ScMessage.CreateEncapsulatedNpdu(null, stalledVmac, big));
        }

        lock (reasons)
        {
            Assert.Contains(ScDisconnectReason.SlowConsumer, reasons);
        }

        Assert.True(server.Hub.GetStatistics().FramesDropped > 0);
    }

    private sealed class RecordingObserver : IScFrameObserver
    {
        private readonly List<ScFrameDirection> _directions = [];

        public void OnFrame(in ScFrameEvent frame)
        {
            lock (_directions)
            {
                _directions.Add(frame.Direction);
            }
        }

        public int Count(ScFrameDirection direction)
        {
            lock (_directions)
            {
                return _directions.Count(d => d == direction);
            }
        }
    }
}
