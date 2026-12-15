using System;
using System.Buffers.Binary;
using Bacnet.Core;

namespace Bacnet.IO;

/// <summary>
/// Static codec for encoding and decoding BACnet Network Layer headers (NPDU).
/// Operates entirely against Span buffers for zero-allocation performance.
/// </summary>
public static class BacnetNpduCodec
{
    public static bool TryEncode(Span<byte> buffer, BacnetNpdu npdu, out int writtenBytes)
    {
        writtenBytes = 0;
        if (buffer.Length < 2) return false;

        buffer[0] = 0x01; // NPDU Version is always 1

        byte control = 0;
        if (npdu.IsNetworkMessage) control |= 0x80;
        if (npdu.Destination.HasValue) control |= 0x20;
        if (npdu.Source.HasValue) control |= 0x08;
        if (npdu.ExpectingReply) control |= 0x04;
        control |= (byte)(npdu.Priority & 0x03);

        buffer[1] = control;
        int pos = 2;

        if (npdu.Destination.HasValue)
        {
            var dest = npdu.Destination.Value;
            if (buffer.Length < pos + 3 + dest.MacLength) return false;

            BinaryPrimitives.WriteUInt16BigEndian(buffer.Slice(pos, 2), dest.NetworkNumber);
            pos += 2;
            buffer[pos++] = dest.MacLength;

            if (dest.MacLength > 0)
            {
                dest.CopyMacTo(buffer.Slice(pos, dest.MacLength));
                pos += dest.MacLength;
            }
        }

        if (npdu.Source.HasValue)
        {
            var src = npdu.Source.Value;
            if (buffer.Length < pos + 3 + src.MacLength) return false;

            BinaryPrimitives.WriteUInt16BigEndian(buffer.Slice(pos, 2), src.NetworkNumber);
            pos += 2;
            buffer[pos++] = src.MacLength;

            if (src.MacLength > 0)
            {
                src.CopyMacTo(buffer.Slice(pos, src.MacLength));
                pos += src.MacLength;
            }
        }

        if (npdu.Destination.HasValue)
        {
            if (buffer.Length < pos + 1) return false;
            buffer[pos++] = npdu.HopCount ?? 255;
        }

        if (npdu.IsNetworkMessage)
        {
            if (buffer.Length < pos + 1) return false;
            buffer[pos++] = npdu.NetworkMessageType ?? 0;

            if (npdu.NetworkMessageType >= 0x80)
            {
                if (buffer.Length < pos + 2) return false;
                BinaryPrimitives.WriteUInt16BigEndian(buffer.Slice(pos, 2), npdu.VendorId ?? 0);
                pos += 2;
            }
        }

        writtenBytes = pos;
        return true;
    }

    public static bool TryDecode(ReadOnlySpan<byte> buffer, out BacnetNpdu npdu, out int consumedBytes)
    {
        npdu = default;
        consumedBytes = 0;

        if (buffer.Length < 2) return false;

        if (buffer[0] != 0x01) return false; // NPDU Version must be 1

        byte control = buffer[1];
        bool isNetMessage = (control & 0x80) != 0;
        bool hasDestination = (control & 0x20) != 0;
        bool hasSource = (control & 0x08) != 0;
        bool expectingReply = (control & 0x04) != 0;
        byte priority = (byte)(control & 0x03);

        int pos = 2;

        BacnetAddress? destination = null;
        if (hasDestination)
        {
            if (buffer.Length < pos + 3) return false;
            ushort dnet = BinaryPrimitives.ReadUInt16BigEndian(buffer.Slice(pos, 2));
            pos += 2;
            byte dlen = buffer[pos++];

            if (dlen == 0)
            {
                destination = BacnetAddress.CreateBroadcast(dnet);
            }
            else
            {
                if (buffer.Length < pos + dlen) return false;
                destination = new BacnetAddress(dnet, buffer.Slice(pos, dlen));
                pos += dlen;
            }
        }

        BacnetAddress? source = null;
        if (hasSource)
        {
            if (buffer.Length < pos + 3) return false;
            ushort snet = BinaryPrimitives.ReadUInt16BigEndian(buffer.Slice(pos, 2));
            pos += 2;
            byte slen = buffer[pos++];

            if (slen == 0)
            {
                source = new BacnetAddress(snet, ReadOnlySpan<byte>.Empty);
            }
            else
            {
                if (buffer.Length < pos + slen) return false;
                source = new BacnetAddress(snet, buffer.Slice(pos, slen));
                pos += slen;
            }
        }

        byte? hopCount = null;
        if (hasDestination)
        {
            if (buffer.Length < pos + 1) return false;
            hopCount = buffer[pos++];
        }

        byte? msgType = null;
        ushort? vendorId = null;

        if (isNetMessage)
        {
            if (buffer.Length < pos + 1) return false;
            msgType = buffer[pos++];

            if (msgType >= 0x80)
            {
                if (buffer.Length < pos + 2) return false;
                vendorId = BinaryPrimitives.ReadUInt16BigEndian(buffer.Slice(pos, 2));
                pos += 2;
            }
        }

        npdu = new BacnetNpdu(isNetMessage, expectingReply, priority, destination, source, hopCount, msgType, vendorId);
        consumedBytes = pos;
        return true;
    }
}
