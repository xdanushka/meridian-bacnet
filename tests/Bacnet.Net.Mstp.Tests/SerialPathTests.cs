namespace Bacnet.Net.Mstp.Tests;

/// <summary>Serial receive path (echo handling, chunked input) without a real port.</summary>
public class SerialPathTests
{
    private sealed class NullTransmitter : IMstpTransmitter
    {
        public List<MstpFrame> Sent { get; } = [];

        public TimeSpan Transmit(byte[] encoded, in MstpFrame frame, TimeSpan now)
        {
            Sent.Add(frame);
            return now;
        }
    }

    private static (MstpNode Node, MstpSerialReceivePath Path, List<MstpFrame> Frames, NullTransmitter Tx) Create(bool alwaysEcho = false)
    {
        var tx = new NullTransmitter();
        var node = new MstpNode(new MstpOptions { MacAddress = 5 }, tx);
        node.Start(TimeSpan.Zero);
        var path = new MstpSerialReceivePath(node, TimeSpan.FromMilliseconds(100), alwaysEcho);
        var frames = new List<MstpFrame>();
        path.FrameReceived += frames.Add;
        return (node, path, frames, tx);
    }

    [Fact]
    public void Echo_of_our_own_frame_is_discarded_and_detected()
    {
        var (_, path, frames, _) = Create();
        var token = MstpFrameCodec.Encode(MstpFrameType.Token, 6, 5, default);
        var t = TimeSpan.FromSeconds(1);

        path.Transmitted(token, t, t);
        path.Receive(token, t + TimeSpan.FromMilliseconds(2));

        Assert.Empty(frames);
        Assert.True(path.AdapterEchoes);
        Assert.Equal(1, path.EchoedFrames);
    }

    [Fact]
    public void Successor_frame_starting_with_the_same_preamble_is_not_lost()
    {
        var (_, path, frames, _) = Create();
        var ourToken = MstpFrameCodec.Encode(MstpFrameType.Token, 6, 5, default);
        var successorToken = MstpFrameCodec.Encode(MstpFrameType.Token, 7, 6, default);
        var t = TimeSpan.FromSeconds(1);

        path.Transmitted(ourToken, t, t);
        path.Receive(successorToken, t + TimeSpan.FromMilliseconds(3));

        var frame = Assert.Single(frames);
        Assert.Equal(6, frame.Source);
        Assert.False(path.AdapterEchoes);
    }

    [Fact]
    public void Echo_then_reply_in_one_chunk_yields_only_the_reply()
    {
        var (_, path, frames, _) = Create();
        var pfm = MstpFrameCodec.Encode(MstpFrameType.PollForMaster, 6, 5, default);
        var reply = MstpFrameCodec.Encode(MstpFrameType.ReplyToPollForMaster, 5, 6, default);
        var t = TimeSpan.FromSeconds(1);

        path.Transmitted(pfm, t, t);
        path.Receive([.. pfm, .. reply], t + TimeSpan.FromMilliseconds(4));

        var frame = Assert.Single(frames);
        Assert.Equal(MstpFrameType.ReplyToPollForMaster, frame.FrameType);
    }

    [Fact]
    public void Held_octets_are_released_after_the_echo_window()
    {
        var (_, path, frames, _) = Create();
        var ours = MstpFrameCodec.Encode(MstpFrameType.Token, 6, 5, default);
        var t = TimeSpan.FromSeconds(1);

        path.Transmitted(ours, t, t);
        path.Receive([0x55, 0xFF], t + TimeSpan.FromMilliseconds(1));
        path.Poll(t + TimeSpan.FromMilliseconds(500));
        Assert.True(path.Receiver.InFrame); // released to the receiver as real traffic

        path.Poll(t + TimeSpan.FromMilliseconds(700));
        Assert.Empty(frames);
        Assert.False(path.Receiver.InFrame); // then abandoned by Tframe_abort
    }

    [Fact]
    public void Poll_for_master_addressed_to_us_is_answered()
    {
        var (_, path, _, tx) = Create();
        var pfm = MstpFrameCodec.Encode(MstpFrameType.PollForMaster, 5, 2, default);
        path.Receive(pfm, TimeSpan.FromMilliseconds(10));

        var reply = Assert.Single(tx.Sent);
        Assert.Equal(MstpFrameType.ReplyToPollForMaster, reply.FrameType);
        Assert.Equal(2, reply.Destination);
    }

    [Fact]
    public void Serial_port_listing_does_not_throw()
    {
        var ports = MstpSerialPorts.List();
        Assert.NotNull(ports);
    }
}
