using System;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;

namespace Bacnet.IO;

/// <summary>
/// Handles encoding and decoding of BACnet Application Layer Data Units (APDU).
/// </summary>
public static class BacnetApduCodec
{
    /// <summary>
    /// Encodes a Confirmed-Service-Request-PDU header directly using a BacnetWriter.
    /// Bitmask: Byte 0 [0000 SM SA R], Byte 1 [MaxSegs MaxAPDU], Byte 2 [InvokeID], (Byte 3 [SeqNum] Byte 4 [WndSize])
    /// </summary>
    public static bool TryEncodeConfirmedRequest(
        ref BacnetWriter writer,
        bool isSegmented,
        bool moreFollows,
        bool segmentedResponseAccepted,
        byte maxSegments,
        byte maxApduLength,
        byte invokeId,
        byte? sequenceNumber = null,
        byte? proposedWindowSize = null)
    {
        byte b0 = (byte)((byte)BacnetPduType.ConfirmedRequest << 4);
        if (isSegmented) b0 |= 0x08;
        if (moreFollows) b0 |= 0x04;
        if (segmentedResponseAccepted) b0 |= 0x02;

        if (!writer.TryWriteByte(b0)) return false;

        byte b1 = (byte)((maxSegments << 4) | (maxApduLength & 0x0F));
        if (!writer.TryWriteByte(b1)) return false;

        if (!writer.TryWriteByte(invokeId)) return false;

        if (isSegmented)
        {
            if (!sequenceNumber.HasValue) return false;
            if (!writer.TryWriteByte(sequenceNumber.Value)) return false;
            if (sequenceNumber.Value == 0)
            {
                if (!proposedWindowSize.HasValue) return false;
                if (!writer.TryWriteByte(proposedWindowSize.Value)) return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Encodes a Complex-ACK-PDU header.
    /// Bitmask: Byte 0 [0011 SM RR], Byte 1 [InvokeID], (Byte 2 [SeqNum] Byte 3 [WndSize])
    /// </summary>
    public static bool TryEncodeComplexAck(
        ref BacnetWriter writer,
        bool isSegmented,
        bool moreFollows,
        byte invokeId,
        byte? sequenceNumber = null,
        byte? proposedWindowSize = null)
    {
        byte b0 = (byte)((byte)BacnetPduType.ComplexAck << 4);
        if (isSegmented) b0 |= 0x08;
        if (moreFollows) b0 |= 0x04;

        if (!writer.TryWriteByte(b0)) return false;
        if (!writer.TryWriteByte(invokeId)) return false;

        if (isSegmented)
        {
            if (!sequenceNumber.HasValue) return false;
            if (!writer.TryWriteByte(sequenceNumber.Value)) return false;
            if (sequenceNumber.Value == 0)
            {
                if (!proposedWindowSize.HasValue) return false;
                if (!writer.TryWriteByte(proposedWindowSize.Value)) return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Encodes a Segment-ACK-PDU (Type 4).
    /// </summary>
    public static bool TryEncodeSegmentAck(
        ref BacnetWriter writer,
        bool negativeAck,
        bool server,
        byte invokeId,
        byte sequenceNumber,
        byte actualWindowSize)
    {
        byte b0 = (byte)((byte)BacnetPduType.SegmentAck << 4);
        if (negativeAck) b0 |= 0x02;
        if (server) b0 |= 0x01;

        if (!writer.TryWriteByte(b0)) return false;
        if (!writer.TryWriteByte(invokeId)) return false;
        if (!writer.TryWriteByte(sequenceNumber)) return false;
        if (!writer.TryWriteByte(actualWindowSize)) return false;

        return true;
    }

    /// <summary>
    /// Decodes a Segment-ACK-PDU (Type 4).
    /// </summary>
    public static bool TryDecodeSegmentAck(
        ReadOnlySpan<byte> buffer,
        out bool negativeAck,
        out bool server,
        out byte invokeId,
        out byte sequenceNumber,
        out byte actualWindowSize)
    {
        negativeAck = false;
        server = false;
        invokeId = 0;
        sequenceNumber = 0;
        actualWindowSize = 0;

        if (buffer.Length < 4) return false;

        byte b0 = buffer[0];
        negativeAck = (b0 & 0x02) != 0;
        server = (b0 & 0x01) != 0;
        invokeId = buffer[1];
        sequenceNumber = buffer[2];
        actualWindowSize = buffer[3];

        return true;
    }

    /// <summary>
    /// Encodes an Unconfirmed-Service-Request-PDU header directly using a BacnetWriter.
    /// Format: PDU Type (1 byte) | Service Choice (1 byte).
    /// </summary>
    public static bool TryEncodeUnconfirmedRequest(ref BacnetWriter writer, BacnetUnconfirmedServiceChoice serviceChoice)
    {
        byte pduType = (byte)((byte)BacnetPduType.UnconfirmedRequest << 4);
        
        if (!writer.TryWriteByte(pduType)) return false;
        if (!writer.TryWriteByte((byte)serviceChoice)) return false;
        
        return true;
    }

    /// <summary>
    /// Decodes any APDU header to extract the type and basic flags.
    /// </summary>
    public static bool TryDecodeHeader(ReadOnlySpan<byte> buffer, out BacnetPduType type, out bool isSegmented, out bool moreFollows, out int consumed)
    {
        type = default;
        isSegmented = false;
        moreFollows = false;
        consumed = 0;

        if (buffer.Length < 1) return false;

        byte b0 = buffer[0];
        type = (BacnetPduType)(b0 >> 4);
        isSegmented = (b0 & 0x08) != 0;
        moreFollows = (b0 & 0x04) != 0;
        consumed = 1;
        return true;
    }

    /// <summary>
    /// Decodes the footer of a Confirmed-Request header.
    /// </summary>
    public static bool TryDecodeConfirmedRequestHeader(
        ReadOnlySpan<byte> buffer, 
        out byte invokeId, 
        out byte? sequenceNumber, 
        out byte? proposedWindowSize, 
        out BacnetConfirmedServiceChoice serviceChoice, 
        out int consumed,
        out bool segmentedResponseAccepted,
        out byte maxSegmentsCode,
        out byte maxApduCode)
    {
        invokeId = 0;
        sequenceNumber = null;
        proposedWindowSize = null;
        serviceChoice = default;
        consumed = 0;
        segmentedResponseAccepted = false;
        maxSegmentsCode = 0;
        maxApduCode = 0;

        if (buffer.Length < 3) return false;

        // Byte 0 flags
        bool isSegmented = (buffer[0] & 0x08) != 0;
        segmentedResponseAccepted = (buffer[0] & 0x02) != 0;

        // Byte 1: Max Segs/APDU
        maxSegmentsCode = (byte)((buffer[1] >> 4) & 0x07);
        maxApduCode = (byte)(buffer[1] & 0x0F);
        
        invokeId = buffer[2];
        int pos = 3;

        if (isSegmented)
        {
            if (buffer.Length < 5) return false;
            sequenceNumber = buffer[pos++];
            if (sequenceNumber.Value == 0)
            {
                proposedWindowSize = buffer[pos++];
            }
        }

        if (!isSegmented || (sequenceNumber.HasValue && sequenceNumber.Value == 0))
        {
            if (buffer.Length < pos + 1) return false;
            serviceChoice = (BacnetConfirmedServiceChoice)buffer[pos++];
        }
        
        consumed = pos;
        return true;
    }

    /// <summary>
    /// Decodes the footer of a Complex-ACK header.
    /// </summary>
    public static bool TryDecodeComplexAckHeader(
        ReadOnlySpan<byte> buffer, 
        out byte invokeId, 
        out byte? sequenceNumber, 
        out byte? proposedWindowSize, 
        out BacnetConfirmedServiceChoice serviceChoice, 
        out int consumed)
    {
        invokeId = 0;
        sequenceNumber = null;
        proposedWindowSize = null;
        serviceChoice = default;
        consumed = 0;

        if (buffer.Length < 2) return false;

        bool isSegmented = (buffer[0] & 0x08) != 0;
        invokeId = buffer[1];
        int pos = 2;

        if (isSegmented)
        {
            if (buffer.Length < 4) return false;
            sequenceNumber = buffer[pos++];
            if (sequenceNumber.Value == 0)
            {
                if (buffer.Length < pos + 1) return false;
                proposedWindowSize = buffer[pos++];
            }
        }

        if (!isSegmented || (sequenceNumber.HasValue && sequenceNumber.Value == 0))
        {
            if (buffer.Length < pos + 1) return false;
            serviceChoice = (BacnetConfirmedServiceChoice)buffer[pos++];
        }
        
        consumed = pos;
        return true;
    }

    /// <summary>
    /// Encodes a Simple-ACK-PDU header directly using a BacnetWriter.
    /// Format: PDU Type 2 (1 byte) | Invoke ID (1 byte) | Service Choice (1 byte).
    /// </summary>
    public static bool TryEncodeSimpleAck(ref BacnetWriter writer, byte invokeId, BacnetConfirmedServiceChoice serviceChoice)
    {
        byte pduType = (byte)((byte)BacnetPduType.SimpleAck << 4);
        
        if (!writer.TryWriteByte(pduType)) return false;
        if (!writer.TryWriteByte(invokeId)) return false;
        if (!writer.TryWriteByte((byte)serviceChoice)) return false;
        
        return true;
    }

    /// <summary>
    /// Decodes the footer of a Simple-ACK header.
    /// </summary>
    public static bool TryDecodeSimpleAckHeader(
        ReadOnlySpan<byte> buffer, 
        out byte invokeId, 
        out BacnetConfirmedServiceChoice serviceChoice, 
        out int consumed)
    {
        invokeId = 0;
        serviceChoice = default;
        consumed = 0;

        if (buffer.Length < 3) return false;

        // Byte 0: APDU Type, handled by TryDecodeHeader
        invokeId = buffer[1];
        serviceChoice = (BacnetConfirmedServiceChoice)buffer[2];
        
        consumed = 3;
        return true;
    }

    /// <summary>
    /// Decodes a BACnet Error PDU (Type 5).
    /// Format: PDU Type (1 byte) | Invoke ID (1 byte) | Service Choice (1 byte) | Error Class/Code (Tagged)
    /// </summary>
    public static bool TryDecodeErrorPdu(
        ReadOnlySpan<byte> buffer,
        out byte invokeId,
        out BacnetConfirmedServiceChoice serviceChoice,
        out int consumed)
    {
        invokeId = 0;
        serviceChoice = default;
        consumed = 0;

        if (buffer.Length < 3) return false;
        invokeId = buffer[1];
        serviceChoice = (BacnetConfirmedServiceChoice)buffer[2];
        consumed = 3;
        return true;
    }

    /// <summary>
    /// Decodes a BACnet Reject PDU (Type 6).
    /// Format: PDU Type (1 byte) | Invoke ID (1 byte) | Reject Reason (1 byte)
    /// </summary>
    public static bool TryDecodeRejectPdu(
        ReadOnlySpan<byte> buffer,
        out byte invokeId,
        out byte rejectReason)
    {
        invokeId = 0;
        rejectReason = 0;
        if (buffer.Length < 3) return false;
        invokeId = buffer[1];
        rejectReason = buffer[2];
        return true;
    }

    /// <summary>
    /// Decodes a BACnet Abort PDU (Type 7).
    /// Format: PDU Type (1 byte) | Invoke ID (1 byte) | Abort Reason (1 byte)
    /// </summary>
    public static bool TryDecodeAbortPdu(
        ReadOnlySpan<byte> buffer,
        out byte invokeId,
        out byte abortReason)
    {
        invokeId = 0;
        abortReason = 0;
        if (buffer.Length < 3) return false;
        invokeId = buffer[1];
        abortReason = buffer[2];
        return true;
    }

    /// <summary>
    /// Encodes a BACnet Abort PDU (Type 7).
    /// </summary>
    public static bool TryEncodeAbort(ref BacnetWriter writer, bool server, byte invokeId, byte abortReason)
    {
        byte b0 = (byte)((byte)BacnetPduType.Abort << 4);
        if (server) b0 |= 0x01;
        
        if (!writer.TryWriteByte(b0)) return false;
        if (!writer.TryWriteByte(invokeId)) return false;
        if (!writer.TryWriteByte(abortReason)) return false;
        return true;
    }
}
