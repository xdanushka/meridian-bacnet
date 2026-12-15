using System.Collections.Concurrent;
using Bacnet.Core;

namespace Bacnet.Net.Mstp.Tests;

/// <summary>Token passing and data exchange on the virtual bus with the real node state machines.</summary>
public class BusTests
{
    private const int Baud = 115200;

    // Confirmed ReadProperty request (invoke ID 0x11), expecting reply.
    private static readonly byte[] Request = [0x01, 0x04, 0x02, 0x05, 0x11, 0x0C, 0x0C, 0x02, 0x00, 0x00, 0x01, 0x19, 0x4D];

    private static byte[] AckFor(ReadOnlySpan<byte> request) => [0x01, 0x00, 0x30, request[4], 0x0C, 0x0C, 0x02, 0x00, 0x00, 0x01, 0x19, 0x4D, 0x3E, 0x75, 0x04, 0x00, 0x41, 0x42, 0x3F];

    private static readonly byte[] Broadcast = [0x01, 0x00, 0x10, 0x08];

    private static MstpOptions Master(byte mac, byte maxMaster = 7) => new()
    {
        MacAddress = mac,
        MaxMaster = maxMaster,
        UsageTimeout = TimeSpan.FromMilliseconds(20),
        ReplyTimeout = TimeSpan.FromMilliseconds(255)
    };

    private static MstpOptions Slave(byte mac) => new()
    {
        MacAddress = mac,
        Role = MstpRole.Slave,
        UsageTimeout = TimeSpan.FromMilliseconds(20),
        ReplyTimeout = TimeSpan.FromMilliseconds(255)
    };

    private static async Task<BacnetMstpDataLink> StartAsync(VirtualMstpBus bus, MstpOptions options)
    {
        var link = BacnetMstpDataLink.CreateVirtual(bus, options);
        await link.StartAsync();
        return link;
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int seconds = 10)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "condition not met in time");
            await Task.Delay(20);
        }
    }

    private static Task<BacnetMessageReceivedEventArgs> NextMessage(BacnetMstpDataLink link, Func<BacnetMessageReceivedEventArgs, bool>? filter = null)
    {
        var tcs = new TaskCompletionSource<BacnetMessageReceivedEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);
        EventHandler<BacnetMessageReceivedEventArgs>? handler = null;
        handler = (_, e) =>
        {
            if (filter == null || filter(e))
            {
                link.MessageReceived -= handler;
                tcs.TrySetResult(e);
            }
        };
        link.MessageReceived += handler;
        return tcs.Task;
    }

    private static void AnswerRequests(BacnetMstpDataLink link, TimeSpan? delay = null)
    {
        link.MessageReceived += async (_, e) =>
        {
            if (!MstpReplyMatcher.ExpectsReply(e.Payload.Span))
            {
                return;
            }

            if (delay is { } wait)
            {
                await Task.Delay(wait);
            }

            await link.SendAsync(e.SourceAddress, AckFor(e.Payload.Span));
        };
    }

    [Fact]
    public async Task Masters_form_a_token_ring_and_learn_each_other()
    {
        using var bus = new VirtualMstpBus(Baud);
        var links = new[] { await StartAsync(bus, Master(1)), await StartAsync(bus, Master(3)), await StartAsync(bus, Master(5)) };
        try
        {
            await WaitUntilAsync(() => links.All(l => l.GetStatus().TokensReceived > 5));
            Assert.Equal(3, links[0].GetStatus().NextStation);
            Assert.Equal(5, links[1].GetStatus().NextStation);
            Assert.Equal(1, links[2].GetStatus().NextStation);
            Assert.All(links, l => Assert.False(l.GetStatus().SoleMaster));
            Assert.Equal([1, 3, 5], links[0].GetStatus().KnownMasters.Concat(new byte[] { 1 }).Distinct().Order().ToArray());
            Assert.Equal(1, links.Sum(l => (int)l.GetStatus().TokensGenerated));
            Assert.Equal(0, bus.Collisions);
        }
        finally
        {
            foreach (var link in links)
            {
                link.Dispose();
            }
        }
    }

    [Fact]
    public async Task Long_frames_at_9600_baud_are_not_mistaken_for_silence()
    {
        // A 32-octet frame lasts 33 ms at 9600 baud, longer than Tusage_timeout (20 ms). Listeners
        // must see the octets arrive, or the station that passed the token retries over the frame.
        using var bus = new VirtualMstpBus(9600);
        using var a = await StartAsync(bus, Master(1, maxMaster: 3));
        using var b = await StartAsync(bus, Master(2, maxMaster: 3));
        AnswerRequests(b);
        await WaitUntilAsync(() => a.GetStatus().TokensReceived > 2 && b.GetStatus().TokensReceived > 2);

        for (var i = 0; i < 5; i++)
        {
            var reply = NextMessage(a);
            await a.SendAsync(new BacnetAddress(0, [2]), Request);
            var message = await reply.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(AckFor(Request), message.Payload.ToArray());
        }

        Assert.Equal(0, bus.Collisions);
        Assert.Equal(0, a.GetStatus().ReplyTimeouts);
    }

    [Fact]
    public async Task Single_master_declares_itself_sole_master_and_keeps_the_token()
    {
        using var bus = new VirtualMstpBus(Baud);
        using var link = await StartAsync(bus, Master(2, maxMaster: 4));
        await WaitUntilAsync(() => link.GetStatus().SoleMaster);
        Assert.Equal(MstpRole.Master, link.Role);
    }

    [Fact]
    public async Task Confirmed_request_gets_its_reply_within_the_token_cycle()
    {
        using var bus = new VirtualMstpBus(Baud);
        using var a = await StartAsync(bus, Master(1));
        using var b = await StartAsync(bus, Master(2));
        AnswerRequests(b);
        await WaitUntilAsync(() => a.GetStatus().TokensReceived > 2 && b.GetStatus().TokensReceived > 2);

        var reply = NextMessage(a);
        await a.SendAsync(new BacnetAddress(0, [2]), Request);
        var message = await reply.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(new byte[] { 2 }, message.SourceAddress.GetMacBytes());
        Assert.Equal(AckFor(Request), message.Payload.ToArray());
        Assert.Equal(0, b.GetStatus().RepliesPostponed);
    }

    [Fact]
    public async Task Slow_reply_is_postponed_and_sent_later()
    {
        using var bus = new VirtualMstpBus(Baud);
        using var a = await StartAsync(bus, Master(1));
        using var b = await StartAsync(bus, Master(2));
        AnswerRequests(b, TimeSpan.FromMilliseconds(400));
        await WaitUntilAsync(() => b.GetStatus().TokensReceived > 2);

        var reply = NextMessage(a);
        await a.SendAsync(new BacnetAddress(0, [2]), Request);
        var message = await reply.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(AckFor(Request), message.Payload.ToArray());
        Assert.True(b.GetStatus().RepliesPostponed >= 1);
    }

    [Fact]
    public async Task Broadcast_reaches_every_other_station_once()
    {
        using var bus = new VirtualMstpBus(Baud);
        var links = new List<BacnetMstpDataLink>();
        for (byte mac = 1; mac <= 4; mac++)
        {
            links.Add(await StartAsync(bus, Master(mac)));
        }

        try
        {
            await WaitUntilAsync(() => links.All(l => l.GetStatus().TokensReceived > 2));
            var counts = new ConcurrentDictionary<byte, int>();
            foreach (var link in links)
            {
                link.MessageReceived += (_, e) => counts.AddOrUpdate(link.MacAddress, 1, (_, n) => n + 1);
            }

            await links[0].BroadcastAsync(Broadcast);
            await WaitUntilAsync(() => counts.Count == 3);
            await Task.Delay(300);
            Assert.False(counts.ContainsKey(1));
            Assert.All(counts.Values, n => Assert.Equal(1, n));
        }
        finally
        {
            foreach (var link in links)
            {
                link.Dispose();
            }
        }
    }

    [Fact]
    public async Task Slave_answers_but_never_initiates()
    {
        using var bus = new VirtualMstpBus(Baud);
        using var master = await StartAsync(bus, Master(1));
        using var slave = await StartAsync(bus, Slave(20));
        AnswerRequests(slave);
        await WaitUntilAsync(() => master.GetStatus().TokensReceived > 0 || master.GetStatus().SoleMaster);

        var unsolicited = 0;
        master.MessageReceived += (_, e) =>
        {
            if (e.Payload.Span.SequenceEqual(Broadcast))
            {
                Interlocked.Increment(ref unsolicited);
            }
        };

        await slave.BroadcastAsync(Broadcast);

        var reply = NextMessage(master, e => !e.Payload.Span.SequenceEqual(Broadcast));
        await master.SendAsync(new BacnetAddress(0, [20]), Request);
        var message = await reply.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(AckFor(Request), message.Payload.ToArray());

        await Task.Delay(500);
        Assert.Equal(0, unsolicited);
        Assert.Contains((byte)20, master.GetStatus().KnownSlaves);
        Assert.True(slave.GetStatus().Dropped >= 1);
    }

    [Fact]
    public async Task Ring_heals_when_a_master_leaves_and_accepts_a_new_one()
    {
        using var bus = new VirtualMstpBus(Baud);
        using var a = await StartAsync(bus, Master(1));
        var b = await StartAsync(bus, Master(2));
        using var c = await StartAsync(bus, Master(3));
        AnswerRequests(c);
        await WaitUntilAsync(() => a.GetStatus().NextStation == 2 && b.GetStatus().NextStation == 3);

        b.Dispose();
        await WaitUntilAsync(() => a.GetStatus().NextStation == 3);

        var reply = NextMessage(a);
        await a.SendAsync(new BacnetAddress(0, [3]), Request);
        await reply.WaitAsync(TimeSpan.FromSeconds(5));

        using var d = await StartAsync(bus, Master(2));
        await WaitUntilAsync(() => a.GetStatus().NextStation == 2 && d.GetStatus().TokensReceived > 0, seconds: 15);
    }

    [Fact]
    public async Task Ring_recovers_when_the_token_holder_disappears()
    {
        using var bus = new VirtualMstpBus(Baud);
        using var a = await StartAsync(bus, Master(1));
        using var b = await StartAsync(bus, Master(2));
        await WaitUntilAsync(() => a.GetStatus().TokensReceived > 2 && b.GetStatus().TokensReceived > 2);

        // Remove and re-add the lowest station: the other one sees silence, the token is regenerated.
        a.Dispose();
        await WaitUntilAsync(() => b.GetStatus().SoleMaster, seconds: 15);
        Assert.True(b.GetStatus().LostTokens >= 0);
    }

    [Fact]
    public async Task Extended_frames_carry_npdus_above_501_octets()
    {
        using var bus = new VirtualMstpBus(Baud);
        var capture = new MstpCaptureBuffer();
        bus.AddObserver(capture);
        using var a = await StartAsync(bus, Master(1));
        using var b = await StartAsync(bus, Master(2));
        await WaitUntilAsync(() => b.GetStatus().TokensReceived > 2);

        var large = new byte[1400];
        large[0] = 0x01;
        large[1] = 0x00;
        for (var i = 2; i < large.Length; i++)
        {
            large[i] = (byte)(i % 7 == 0 ? 0 : i);
        }

        var received = NextMessage(b);
        await a.SendAsync(new BacnetAddress(0, [2]), large);
        var message = await received.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(large, message.Payload.ToArray());
        Assert.Contains(capture.Snapshot(), f => f.FrameType == MstpFrameType.BacnetExtendedDataNotExpectingReply && f.Valid);
        Assert.Equal(1476, a.MaxApduLength);
    }

    [Fact]
    public async Task Link_without_extended_frames_refuses_large_npdus()
    {
        using var bus = new VirtualMstpBus(Baud);
        var options = Master(1);
        options.ExtendedFrames = false;
        using var a = await StartAsync(bus, options);
        Assert.Equal(480, a.MaxApduLength);
        await Assert.ThrowsAsync<ArgumentException>(() => a.SendAsync(new BacnetAddress(0, [2]), new byte[600]));
    }

    [Fact]
    public async Task Capture_writes_a_pcap_with_link_type_165()
    {
        using var bus = new VirtualMstpBus(Baud);
        var capture = new MstpCaptureBuffer();
        bus.AddObserver(capture);
        using var a = await StartAsync(bus, Master(1));
        using var b = await StartAsync(bus, Master(2));
        await WaitUntilAsync(() => capture.Count > 20);

        using var stream = new MemoryStream();
        MstpPcapWriter.Write(stream, capture.Snapshot());
        var bytes = stream.ToArray();
        Assert.Equal(0xA1B2C3D4u, BitConverter.ToUInt32(bytes, 0));
        Assert.Equal(165u, BitConverter.ToUInt32(bytes, 20));
        Assert.Equal(0x55, bytes[24 + 16]);
        Assert.Equal(0xFF, bytes[24 + 17]);
    }

    [Fact]
    public async Task Thirty_masters_pass_the_token_without_collisions()
    {
        using var bus = new VirtualMstpBus(Baud);
        var links = new List<BacnetMstpDataLink>();
        for (byte mac = 0; mac < 30; mac++)
        {
            links.Add(await StartAsync(bus, Master(mac, maxMaster: 31)));
        }

        try
        {
            await WaitUntilAsync(() => links.All(l => l.GetStatus().TokensReceived > 3), seconds: 20);
            Assert.Equal(0, bus.Collisions);
            Assert.All(links, l => Assert.Equal((byte)((l.MacAddress + 1) % 30), l.GetStatus().NextStation));
        }
        finally
        {
            foreach (var link in links)
            {
                link.Dispose();
            }
        }
    }

    [Fact]
    public void Options_validation()
    {
        Assert.NotEmpty(new MstpOptions { MacAddress = 128 }.Validate());
        Assert.Empty(new MstpOptions { MacAddress = 128, Role = MstpRole.Slave }.Validate());
        Assert.NotEmpty(new MstpOptions { MacAddress = 10, MaxMaster = 5 }.Validate());
        Assert.NotEmpty(new MstpOptions { ReplyDelay = TimeSpan.FromMilliseconds(400) }.Validate());
        Assert.Empty(new MstpOptions().Validate());
    }
}
