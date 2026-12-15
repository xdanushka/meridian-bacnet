using System.Buffers.Binary;
using System.Text;

namespace Bacnet.Net.Mstp.Tests;

public class CrcTests
{
    [Fact]
    public void Data_crc_is_crc16_x25()
    {
        // CRC-16/X-25 (reflected CCITT, init FFFF, xorout FFFF) check value.
        Assert.Equal(0x906E, MstpCrc.ComputeData(Encoding.ASCII.GetBytes("123456789")));
    }

    [Fact]
    public void Header_crc_matches_bitwise_reference_for_all_inputs()
    {
        for (var crc = 0; crc < 256; crc++)
        {
            for (var data = 0; data < 256; data++)
            {
                Assert.Equal(ReferenceHeader((byte)data, (byte)crc), MstpCrc.UpdateHeader((byte)data, (byte)crc));
            }
        }
    }

    [Fact]
    public void Header_crc_of_annex_g_token_example()
    {
        // ASHRAE 135 Annex G.1: Token from 0x05 to 0x10. The CRC register ends at 0x73;
        // its ones complement 0x8C is transmitted.
        Assert.Equal(0x8C, MstpCrc.ComputeHeader([0x00, 0x10, 0x05, 0x00, 0x00]));
    }

    [Fact]
    public void Header_and_data_residues()
    {
        byte[] header = [0x06, 0x07, 0x01, 0x00, 0x03];
        var crc = MstpCrc.HeaderInitial;
        foreach (var b in header.Append(MstpCrc.ComputeHeader(header)))
        {
            crc = MstpCrc.UpdateHeader(b, crc);
        }

        Assert.Equal(MstpConstants.HeaderCrcResidue, crc);

        byte[] data = [0x01, 0x20, 0xFF, 0xFF, 0x00, 0xFF, 0x10, 0x08];
        var dataCrc = MstpCrc.ComputeData(data);
        var residue = MstpCrc.DataInitial;
        foreach (var b in data.Append((byte)(dataCrc & 0xFF)).Append((byte)(dataCrc >> 8)))
        {
            residue = MstpCrc.UpdateData(b, residue);
        }

        Assert.Equal(MstpConstants.DataCrcResidue, residue);
    }

    [Fact]
    public void Crc32k_residue_matches_reference_constant()
    {
        var data = Encoding.ASCII.GetBytes("BACnet MS/TP extended frame");
        var crc = MstpCrc.ComputeCrc32K(data);
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, crc);
        var residue = MstpCrc.Crc32KInitial;
        foreach (var b in data.Concat(bytes))
        {
            residue = MstpCrc.UpdateCrc32K(b, residue);
        }

        Assert.Equal(0x0843323Bu, residue);
    }

    private static byte ReferenceHeader(byte data, byte crc)
    {
        // Reflected CRC-8 with polynomial x^8 + x^7 + 1.
        var value = (byte)(crc ^ data);
        for (var i = 0; i < 8; i++)
        {
            value = (value & 1) != 0 ? (byte)((value >> 1) ^ 0x81) : (byte)(value >> 1);
        }

        return value;
    }
}

public class CobsTests
{
    public static IEnumerable<object[]> Payloads()
    {
        yield return [new byte[] { 0 }];
        yield return [new byte[] { 0, 0, 0 }];
        yield return [new byte[] { 1, 2, 3 }];
        yield return [Enumerable.Range(1, 254).Select(i => (byte)i).ToArray()];
        yield return [Enumerable.Range(1, 255).Select(i => (byte)(i % 255 + 1)).ToArray()];
        yield return [Enumerable.Range(0, 1497).Select(i => (byte)(i * 7)).ToArray()];
        var random = new Random(42);
        for (var n = 0; n < 20; n++)
        {
            var data = new byte[random.Next(1, 1500)];
            random.NextBytes(data);
            yield return [data];
        }
    }

    [Theory]
    [MemberData(nameof(Payloads))]
    public void Encode_decode_round_trip_without_zero_octets(byte[] data)
    {
        var encoded = new byte[MstpCobs.MaxEncodedLength(data.Length) + 1];
        var length = MstpCobs.Encode(data, encoded, mask: 0);
        Assert.DoesNotContain((byte)0, encoded.AsSpan(0, length).ToArray());

        var decoded = new byte[data.Length + 10];
        var decodedLength = MstpCobs.Decode(encoded.AsSpan(0, length), decoded, mask: 0);
        Assert.Equal(data, decoded.AsSpan(0, decodedLength).ToArray());
    }

    [Theory]
    [MemberData(nameof(Payloads))]
    public void Frame_data_round_trip_and_crc_check(byte[] data)
    {
        var encoded = MstpCobs.EncodeFrameData(data);
        Assert.Equal(data, MstpCobs.DecodeFrameData(encoded));

        encoded[encoded.Length / 2] ^= 0x01;
        Assert.Null(MstpCobs.DecodeFrameData(encoded));
    }
}

public class FrameTests
{
    [Fact]
    public void Token_frame_layout()
    {
        var bytes = MstpFrameCodec.Encode(MstpFrameType.Token, 0x10, 0x05, default);
        Assert.Equal(new byte[] { 0x55, 0xFF, 0x00, 0x10, 0x05, 0x00, 0x00, MstpCrc.ComputeHeader([0x00, 0x10, 0x05, 0x00, 0x00]) }, bytes);
    }

    [Fact]
    public void Data_frame_round_trip()
    {
        byte[] npdu = [0x01, 0x04, 0x00, 0x05, 0x01, 0x0C, 0x0C, 0x02, 0x00, 0x00, 0x01, 0x19, 0x4D];
        var bytes = MstpFrameCodec.Encode(MstpFrameType.BacnetDataExpectingReply, 3, 1, npdu);
        Assert.Equal(npdu.Length, BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(5)));
        Assert.True(MstpFrameCodec.TryDecode(bytes, out var frame));
        Assert.Equal(MstpFrameType.BacnetDataExpectingReply, frame.FrameType);
        Assert.Equal(3, frame.Destination);
        Assert.Equal(1, frame.Source);
        Assert.Equal(npdu, frame.Data.ToArray());
    }

    [Fact]
    public void Extended_frame_length_field_is_encoded_length_minus_two()
    {
        var npdu = Enumerable.Range(0, 1200).Select(i => (byte)i).ToArray();
        var bytes = MstpFrameCodec.Encode(MstpFrameType.BacnetExtendedDataNotExpectingReply, 9, 4, npdu);
        var lengthField = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(5));
        Assert.Equal(bytes.Length - 8 - 2, lengthField);
        Assert.True(MstpFrameCodec.TryDecode(bytes, out var frame));
        Assert.Equal(npdu, frame.Data.ToArray());
    }

    [Fact]
    public void Plain_data_frame_rejects_more_than_501_octets()
    {
        Assert.Throws<ArgumentException>(() => MstpFrameCodec.Encode(MstpFrameType.BacnetDataNotExpectingReply, 1, 2, new byte[502]));
    }
}

public class ReceiverTests
{
    private static readonly TimeSpan T0 = TimeSpan.FromSeconds(1);

    [Fact]
    public void Finds_frames_in_noise_and_split_input()
    {
        var receiver = new MstpReceiver();
        var frames = new List<MstpFrame>();
        receiver.FrameReceived += frames.Add;

        var a = MstpFrameCodec.Encode(MstpFrameType.Token, 2, 1, default);
        var b = MstpFrameCodec.Encode(MstpFrameType.BacnetDataNotExpectingReply, 255, 2, [0x01, 0x00, 0x10, 0x08]);
        byte[] stream = [0x00, 0x55, 0x12, 0xFF, 0x55, .. a, 0x77, 0x55, 0x55, .. b];

        foreach (var octet in stream)
        {
            receiver.Receive(octet, T0);
        }

        Assert.Equal(2, frames.Count);
        Assert.Equal(MstpFrameType.Token, frames[0].FrameType);
        Assert.True(frames[1].IsBroadcast);
    }

    [Fact]
    public void Bad_header_crc_is_reported()
    {
        var receiver = new MstpReceiver();
        var errors = new List<MstpReceiveError>();
        receiver.InvalidFrame += errors.Add;
        var frame = MstpFrameCodec.Encode(MstpFrameType.Token, 2, 1, default);
        frame[^1] ^= 0xFF;
        receiver.Receive(frame, T0);
        Assert.Equal([MstpReceiveError.HeaderCrc], errors);
    }

    [Fact]
    public void Bad_data_crc_is_reported()
    {
        var receiver = new MstpReceiver();
        var errors = new List<MstpReceiveError>();
        receiver.InvalidFrame += errors.Add;
        var frame = MstpFrameCodec.Encode(MstpFrameType.BacnetDataNotExpectingReply, 2, 1, [1, 2, 3]);
        frame[9] ^= 0x01;
        receiver.Receive(frame, T0);
        Assert.Equal([MstpReceiveError.DataCrc], errors);
    }

    [Fact]
    public void Gap_longer_than_frame_abort_abandons_the_frame()
    {
        var receiver = new MstpReceiver(TimeSpan.FromMilliseconds(10));
        var frames = new List<MstpFrame>();
        var errors = new List<MstpReceiveError>();
        receiver.FrameReceived += frames.Add;
        receiver.InvalidFrame += errors.Add;

        var frame = MstpFrameCodec.Encode(MstpFrameType.Token, 2, 1, default);
        receiver.Receive(frame.AsSpan(0, 4), T0);
        receiver.Receive(frame.AsSpan(4), T0 + TimeSpan.FromMilliseconds(50));

        Assert.Empty(frames);
        Assert.Contains(MstpReceiveError.Timeout, errors);

        receiver.Receive(frame, T0 + TimeSpan.FromMilliseconds(100));
        Assert.Single(frames);
    }

    [Fact]
    public void Oversize_length_is_skipped()
    {
        var receiver = new MstpReceiver(maxDataLength: 100);
        var errors = new List<MstpReceiveError>();
        receiver.InvalidFrame += errors.Add;
        var frame = MstpFrameCodec.Encode(MstpFrameType.BacnetDataNotExpectingReply, 2, 1, new byte[300]);
        receiver.Receive(frame, T0);
        Assert.Equal([MstpReceiveError.FrameTooLong], errors);
    }
}

public class ReplyMatcherTests
{
    [Fact]
    public void Complex_ack_with_same_invoke_id_matches()
    {
        byte[] request = [0x01, 0x04, 0x00, 0x05, 0x2A, 0x0C, 0x0C, 0x02, 0x00, 0x00, 0x01, 0x19, 0x4D];
        byte[] ack = [0x01, 0x00, 0x30, 0x2A, 0x0C];
        byte[] other = [0x01, 0x00, 0x30, 0x2B, 0x0C];
        Assert.True(MstpReplyMatcher.IsReply(request, ack));
        Assert.False(MstpReplyMatcher.IsReply(request, other));
    }

    [Fact]
    public void Routed_reply_with_dnet_matches()
    {
        byte[] request = [0x01, 0x0C, 0x00, 0x01, 0x06, 0xC0, 0xA8, 0x01, 0x05, 0xBA, 0xC0, 0x00, 0x05, 0x07, 0x0C];
        byte[] reply = [0x01, 0x20, 0x00, 0x01, 0x06, 0xC0, 0xA8, 0x01, 0x05, 0xBA, 0xC0, 0xFF, 0x20, 0x07, 0x0F];
        Assert.True(MstpReplyMatcher.IsReply(request, reply));
    }

    [Fact]
    public void Expecting_reply_bit()
    {
        Assert.True(MstpReplyMatcher.ExpectsReply([0x01, 0x04]));
        Assert.False(MstpReplyMatcher.ExpectsReply([0x01, 0x00]));
    }
}
