using System;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO.Codecs;

namespace Bacnet.IO;

public static class BacnetMessageBuilder
{
    public static byte[]? BuildIAmPayload(BacnetObjectId deviceId, int maxApduLengthAccepted = 1476, BacnetSegmentation segmentationSupported = BacnetSegmentation.NoSegmentation, ushort vendorId = 999)
    {
        byte[] buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);

        if (!BacnetApduCodec.TryEncodeUnconfirmedRequest(ref writer, BacnetUnconfirmedServiceChoice.IAm)) return null;

        var iAm = new BacnetUnconfirmedServiceRequest.IAm(
            deviceId, 
            (uint)maxApduLengthAccepted, 
            segmentationSupported, 
            vendorId);

        if (!IAm.TryEncode(ref writer, iAm)) return null;

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] finalBuffer = new byte[1024];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildWhoIsPayload(uint? lowLimit = null, uint? highLimit = null)
    {
        byte[] buffer = new byte[64];
        var writer = new BacnetWriter(buffer);

        if (!BacnetApduCodec.TryEncodeUnconfirmedRequest(ref writer, BacnetUnconfirmedServiceChoice.WhoIs))
        {
            return null;
        }

        var whoIs = lowLimit.HasValue || highLimit.HasValue
            ? new BacnetUnconfirmedServiceRequest.WhoIs(lowLimit, highLimit)
            : new BacnetUnconfirmedServiceRequest.WhoIs();

        if (!WhoIs.TryEncode(ref writer, whoIs))
        {
            return null;
        }

        int apduLength = writer.WrittenBytes;
        var npdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] frame = new byte[64];
        if (!BacnetNpduCodec.TryEncode(frame, npdu, out int npduLength))
        {
            return null;
        }

        Array.Copy(buffer, 0, frame, npduLength, apduLength);
        int totalLength = npduLength + apduLength;
        var result = new byte[totalLength];
        Array.Copy(frame, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildWhoHasPayload(BacnetUnconfirmedServiceRequest.WhoHas request)
    {
        byte[] buffer = new byte[256];
        var writer = new BacnetWriter(buffer);

        if (!BacnetApduCodec.TryEncodeUnconfirmedRequest(ref writer, BacnetUnconfirmedServiceChoice.WhoHas))
            return null;

        if (!WhoHas.TryEncode(ref writer, request))
            return null;

        int apduLength = writer.WrittenBytes;
        var npdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] frame = new byte[256];
        if (!BacnetNpduCodec.TryEncode(frame, npdu, out int npduLength))
            return null;

        Array.Copy(buffer, 0, frame, npduLength, apduLength);
        int totalLength = npduLength + apduLength;
        var result = new byte[totalLength];
        Array.Copy(frame, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildWhoAmIPayload(BacnetUnconfirmedServiceRequest.WhoAmI request)
    {
        byte[] buffer = new byte[512];
        var writer = new BacnetWriter(buffer);

        if (!BacnetApduCodec.TryEncodeUnconfirmedRequest(ref writer, BacnetUnconfirmedServiceChoice.WhoAmI))
            return null;

        if (!WhoAmI.TryEncode(ref writer, request))
            return null;

        int apduLength = writer.WrittenBytes;
        var npdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] frame = new byte[512];
        if (!BacnetNpduCodec.TryEncode(frame, npdu, out int npduLength))
            return null;

        Array.Copy(buffer, 0, frame, npduLength, apduLength);
        int totalLength = npduLength + apduLength;
        var result = new byte[totalLength];
        Array.Copy(frame, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildYouArePayload(BacnetUnconfirmedServiceRequest.YouAre request)
    {
        byte[] buffer = new byte[512];
        var writer = new BacnetWriter(buffer);

        if (!BacnetApduCodec.TryEncodeUnconfirmedRequest(ref writer, BacnetUnconfirmedServiceChoice.YouAre))
            return null;

        if (!YouAre.TryEncode(ref writer, request))
            return null;

        int apduLength = writer.WrittenBytes;
        var npdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] frame = new byte[512];
        if (!BacnetNpduCodec.TryEncode(frame, npdu, out int npduLength))
            return null;

        Array.Copy(buffer, 0, frame, npduLength, apduLength);
        int totalLength = npduLength + apduLength;
        var result = new byte[totalLength];
        Array.Copy(frame, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildUnconfirmedTextMessagePayload(BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage request)
    {
        byte[] buffer = new byte[2048];
        var writer = new BacnetWriter(buffer);

        if (!BacnetApduCodec.TryEncodeUnconfirmedRequest(ref writer, BacnetUnconfirmedServiceChoice.UnconfirmedTextMessage))
            return null;

        if (!TextMessageCodec.TryEncode(ref writer, request))
            return null;

        int apduLength = writer.WrittenBytes;
        var npdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] frame = new byte[2048];
        if (!BacnetNpduCodec.TryEncode(frame, npdu, out int npduLength))
            return null;

        Array.Copy(buffer, 0, frame, npduLength, apduLength);
        int totalLength = npduLength + apduLength;
        var result = new byte[totalLength];
        Array.Copy(frame, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildTimeSynchronizationPayload(BacnetDateTime time) =>
        BuildTimeSynchronizationPayload(new BacnetUnconfirmedServiceRequest.TimeSynchronization(time));

    public static byte[]? BuildTimeSynchronizationPayload(DateTime localTime) =>
        BuildTimeSynchronizationPayload(BacnetDateTime.FromDateTime(localTime));

    public static byte[]? BuildTimeSynchronizationPayload(BacnetUnconfirmedServiceRequest.TimeSynchronization request) =>
        BuildUnconfirmedServicePayload(
            BacnetUnconfirmedServiceChoice.TimeSynchronization,
            (ref BacnetWriter w) => TimeSynchronization.TryEncode(ref w, request));

    public static byte[]? BuildUtcTimeSynchronizationPayload(BacnetDateTime time) =>
        BuildUtcTimeSynchronizationPayload(new BacnetUnconfirmedServiceRequest.UtcTimeSynchronization(time));

    public static byte[]? BuildUtcTimeSynchronizationPayload(DateTime utcTime) =>
        BuildUtcTimeSynchronizationPayload(BacnetDateTime.FromDateTime(
            utcTime.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(utcTime, DateTimeKind.Utc)
                : utcTime.ToUniversalTime()));

    public static byte[]? BuildUtcTimeSynchronizationPayload(BacnetUnconfirmedServiceRequest.UtcTimeSynchronization request) =>
        BuildUnconfirmedServicePayload(
            BacnetUnconfirmedServiceChoice.UtcTimeSynchronization,
            (ref BacnetWriter w) => UtcTimeSynchronization.TryEncode(ref w, request));

    private static byte[]? BuildUnconfirmedServicePayload(
        BacnetUnconfirmedServiceChoice serviceChoice,
        TryEncodeUnconfirmedService encodeService)
    {
        byte[] buffer = new byte[64];
        var writer = new BacnetWriter(buffer);

        if (!BacnetApduCodec.TryEncodeUnconfirmedRequest(ref writer, serviceChoice))
            return null;

        if (!encodeService(ref writer))
            return null;

        int apduLength = writer.WrittenBytes;
        var npdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] frame = new byte[64];
        if (!BacnetNpduCodec.TryEncode(frame, npdu, out int npduLength))
            return null;

        Array.Copy(buffer, 0, frame, npduLength, apduLength);
        int totalLength = npduLength + apduLength;
        var result = new byte[totalLength];
        Array.Copy(frame, 0, result, 0, totalLength);
        return result;
    }

    private delegate bool TryEncodeUnconfirmedService(ref BacnetWriter writer);

    public static byte[]? BuildIHavePayload(BacnetObjectId deviceId, BacnetObjectId objectId, string objectName)
    {
        byte[] buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);

        if (!BacnetApduCodec.TryEncodeUnconfirmedRequest(ref writer, BacnetUnconfirmedServiceChoice.IHave))
            return null;

        var iHave = new BacnetUnconfirmedServiceRequest.IHave(deviceId, objectId, objectName);
        if (!IHave.TryEncode(ref writer, iHave))
            return null;

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] finalBuffer = new byte[1024];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength))
            return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildErrorPayload(byte invokeId, BacnetConfirmedServiceChoice serviceChoice, BacnetErrorClass errorClass, BacnetErrorCode errorCode)
    {
        byte[] buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);

        byte b0 = (byte)((byte)BacnetPduType.Error << 4);
        if (!writer.TryWriteByte(b0)) return null;
        if (!writer.TryWriteByte(invokeId)) return null;
        if (!writer.TryWriteByte((byte)serviceChoice)) return null;

        var error = new BacnetError((ushort)errorClass, (ushort)errorCode);
        if (!BacnetErrorCodec.TryEncode(ref writer, error)) return null;

        int apduLength = writer.WrittenBytes;

        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] finalBuffer = new byte[1024];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildWritePropertyMultipleErrorPayload(
        byte invokeId,
        BacnetError error,
        BacnetObjectPropertyReference firstFailedWriteAttempt)
    {
        byte[] buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);

        byte b0 = (byte)((byte)BacnetPduType.Error << 4);
        if (!writer.TryWriteByte(b0)) return null;
        if (!writer.TryWriteByte(invokeId)) return null;
        if (!writer.TryWriteByte((byte)BacnetConfirmedServiceChoice.WritePropertyMultiple)) return null;

        var wpmError = new WritePropertyMultipleError(error, firstFailedWriteAttempt);
        if (!WritePropertyMultipleErrorCodec.TryEncode(ref writer, wpmError)) return null;

        int apduLength = writer.WrittenBytes;

        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] finalBuffer = new byte[1024];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    /// <summary>
    /// Builds an Error-PDU for CreateObject, AddListElement or RemoveListElement, which carry
    /// error-type [0] plus first-failed-element-number [1] instead of a plain Error.
    /// Returns null when <paramref name="serviceChoice"/> does not use this body.
    /// </summary>
    public static byte[]? BuildElementErrorPayload(
        byte invokeId,
        BacnetConfirmedServiceChoice serviceChoice,
        BacnetElementError error)
    {
        if (!BacnetElementError.AppliesTo(serviceChoice)) return null;

        byte[] buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);

        byte b0 = (byte)((byte)BacnetPduType.Error << 4);
        if (!writer.TryWriteByte(b0)) return null;
        if (!writer.TryWriteByte(invokeId)) return null;
        if (!writer.TryWriteByte((byte)serviceChoice)) return null;
        if (!BacnetElementErrorCodec.TryEncode(ref writer, error)) return null;

        int apduLength = writer.WrittenBytes;

        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] finalBuffer = new byte[1024];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildSegmentPacket(byte invokeId, bool moreFollows, byte seqNum, byte[] chunkData)
    {
        byte[] apduBuffer = new byte[2048];
        var writer = new BacnetWriter(apduBuffer);
        
        if (!BacnetApduCodec.TryEncodeComplexAck(
            ref writer, 
            isSegmented: true, 
            moreFollows: moreFollows, 
            invokeId: invokeId, 
            sequenceNumber: seqNum, 
            proposedWindowSize: 1))
        {
            return null;
        }

        if (!writer.TryWriteBytes(chunkData))
        {
            return null;
        }

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: moreFollows, priority: 0);
        byte[] finalBuffer = new byte[2048];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength))
        {
            return null;
        }

        Array.Copy(apduBuffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var payload = new byte[totalLength];
        Array.Copy(finalBuffer, 0, payload, 0, totalLength);
        return payload;
    }

    public static byte[]? BuildUnsegmentedComplexAck(byte invokeId, BacnetConfirmedServiceChoice serviceChoice, byte[] serviceAckBody)
    {
        byte[] buffer = new byte[2048 + serviceAckBody.Length];
        var writer = new BacnetWriter(buffer);
        if (!BacnetApduCodec.TryEncodeComplexAck(ref writer, isSegmented: false, moreFollows: false, invokeId: invokeId)) return null;
        if (!writer.TryWriteByte((byte)serviceChoice)) return null;
        if (!writer.TryWriteBytes(serviceAckBody)) return null;

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] finalBuffer = new byte[2048 + serviceAckBody.Length];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildWritePropertyAckPayload(byte invokeId, BacnetConfirmedServiceChoice serviceChoice)
    {
        byte[] buffer = new byte[512];
        var writer = new BacnetWriter(buffer);

        if (!BacnetApduCodec.TryEncodeSimpleAck(ref writer, invokeId, serviceChoice)) return null;

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] finalBuffer = new byte[512];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildReadPropertyAckBody(BacnetConfirmedServiceAck.ReadProperty ack)
    {
        byte[] buffer = new byte[65536];
        var writer = new BacnetWriter(buffer);
        if (!ReadPropertyAck.TryEncode(ref writer, ack)) return null;

        var body = new byte[writer.WrittenBytes];
        Array.Copy(buffer, 0, body, 0, body.Length);
        return body;
    }
    public static byte[]? BuildReadPropertyMultipleAckBody(BacnetConfirmedServiceAck.ReadPropertyMultiple ack)
    {
        byte[] buffer = new byte[65536];
        var writer = new BacnetWriter(buffer);
        if (!ReadPropertyMultipleAck.TryEncode(ref writer, ack)) return null;

        var body = new byte[writer.WrittenBytes];
        Array.Copy(buffer, 0, body, 0, body.Length);
        return body;
    }

    public static byte[]? BuildReadRangeAckBody(BacnetConfirmedServiceAck.ReadRange ack)
    {
        byte[] buffer = new byte[65536];
        var writer = new BacnetWriter(buffer);
        if (!ReadRangeAck.TryEncode(ref writer, ack)) return null;

        var body = new byte[writer.WrittenBytes];
        Array.Copy(buffer, 0, body, 0, body.Length);
        return body;
    }

    public static bool TryDecodeWhoIs(ReadOnlyMemory<byte> apdu, out BacnetUnconfirmedServiceRequest.WhoIs? request)
    {
        request = null;
        if (apdu.Length < 2) return false;
        var choice = (BacnetUnconfirmedServiceChoice)apdu.Span[1];
        if (choice != BacnetUnconfirmedServiceChoice.WhoIs) return false;

        var reader = new BacnetReader(apdu.Span.Slice(2));
        return WhoIs.TryDecode(ref reader, out request);
    }

    public static bool TryDecodeWhoHas(ReadOnlyMemory<byte> apdu, out BacnetUnconfirmedServiceRequest.WhoHas? request)
    {
        request = null;
        if (apdu.Length < 2) return false;
        var choice = (BacnetUnconfirmedServiceChoice)apdu.Span[1];
        if (choice != BacnetUnconfirmedServiceChoice.WhoHas) return false;

        var reader = new BacnetReader(apdu.Span.Slice(2));
        return WhoHas.TryDecode(ref reader, out request);
    }

    public static bool TryDecodeIHave(ReadOnlyMemory<byte> apdu, out BacnetUnconfirmedServiceRequest.IHave? request)
    {
        request = null;
        if (apdu.Length < 2) return false;
        var choice = (BacnetUnconfirmedServiceChoice)apdu.Span[1];
        if (choice != BacnetUnconfirmedServiceChoice.IHave) return false;

        var reader = new BacnetReader(apdu.Span.Slice(2));
        return IHave.TryDecode(ref reader, out request);
    }

    public static bool TryDecodeIAm(ReadOnlyMemory<byte> apdu, out BacnetUnconfirmedServiceRequest.IAm? request)
    {
        request = null;
        if (apdu.Length < 2) return false;
        var choice = (BacnetUnconfirmedServiceChoice)apdu.Span[1];
        if (choice != BacnetUnconfirmedServiceChoice.IAm) return false;

        var reader = new BacnetReader(apdu.Span.Slice(2));
        return Codecs.IAm.TryDecode(ref reader, out request);
    }


    public static bool TryDecodeTimeSynchronization(ReadOnlyMemory<byte> apdu, out BacnetUnconfirmedServiceRequest.TimeSynchronization? request)
    {
        request = null;
        if (apdu.Length < 2) return false;
        var choice = (BacnetUnconfirmedServiceChoice)apdu.Span[1];
        if (choice != BacnetUnconfirmedServiceChoice.TimeSynchronization) return false;

        var reader = new BacnetReader(apdu.Span.Slice(2));
        return Codecs.TimeSynchronization.TryDecode(ref reader, out request);
    }

    public static bool TryDecodeUtcTimeSynchronization(ReadOnlyMemory<byte> apdu, out BacnetUnconfirmedServiceRequest.UtcTimeSynchronization? request)
    {
        request = null;
        if (apdu.Length < 2) return false;
        var choice = (BacnetUnconfirmedServiceChoice)apdu.Span[1];
        if (choice != BacnetUnconfirmedServiceChoice.UtcTimeSynchronization) return false;

        var reader = new BacnetReader(apdu.Span.Slice(2));
        return Codecs.UtcTimeSynchronization.TryDecode(ref reader, out request);
    }

    public static bool TryDecodeUnconfirmedTextMessage(ReadOnlyMemory<byte> apdu, out BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage? request)
    {
        request = null;
        if (apdu.Length < 2) return false;
        var choice = (BacnetUnconfirmedServiceChoice)apdu.Span[1];
        if (choice != BacnetUnconfirmedServiceChoice.UnconfirmedTextMessage) return false;

        var reader = new BacnetReader(apdu.Span.Slice(2));
        return TextMessageCodec.TryDecodeUnconfirmed(ref reader, out request);
    }

    public static bool TryDecodeWhoAmI(ReadOnlyMemory<byte> apdu, out BacnetUnconfirmedServiceRequest.WhoAmI? request)
    {
        request = null;
        if (apdu.Length < 2) return false;
        var choice = (BacnetUnconfirmedServiceChoice)apdu.Span[1];
        if (choice != BacnetUnconfirmedServiceChoice.WhoAmI) return false;

        var reader = new BacnetReader(apdu.Span.Slice(2));
        return WhoAmI.TryDecode(ref reader, out request);
    }

    public static bool TryDecodeYouAre(ReadOnlyMemory<byte> apdu, out BacnetUnconfirmedServiceRequest.YouAre? request)
    {
        request = null;
        if (apdu.Length < 2) return false;
        var choice = (BacnetUnconfirmedServiceChoice)apdu.Span[1];
        if (choice != BacnetUnconfirmedServiceChoice.YouAre) return false;

        var reader = new BacnetReader(apdu.Span.Slice(2));
        return YouAre.TryDecode(ref reader, out request);
    }

    public static bool TryDecodeConfirmedRequest(
        ReadOnlyMemory<byte> apdu,
        out byte invokeId,
        out BacnetConfirmedServiceChoice serviceChoice,
        out bool headerParsed,
        out BacnetConfirmedServiceRequest.ReadProperty? readProp,
        out BacnetConfirmedServiceRequest.ReadPropertyMultiple? readPropMult,
        out BacnetConfirmedServiceRequest.WriteProperty? writeProp,
        out BacnetConfirmedServiceRequest.ReinitializeDevice? reinitDevice,
        out BacnetConfirmedServiceRequest.AtomicReadFile? readFile,
        out BacnetConfirmedServiceRequest.AtomicWriteFile? writeFile,
        out BacnetConfirmedServiceRequest.SubscribeCov? subscribeCov,
        out BacnetConfirmedServiceRequest.SubscribeCovProperty? subscribeCovProperty,
        out BacnetConfirmedServiceRequest.ReadRange? readRange,
        out BacnetConfirmedServiceRequest.AcknowledgeAlarm? acknowledgeAlarm,
        out BacnetConfirmedServiceRequest.GetAlarmSummary? getAlarmSummary,
        out BacnetConfirmedServiceRequest.GetEnrollmentSummary? getEnrollmentSummary,
        out BacnetConfirmedServiceRequest.GetEventInformation? getEventInformation,
        out BacnetConfirmedServiceRequest.CreateObject? createObject,
        out BacnetConfirmedServiceRequest.DeleteObject? deleteObject,
        out BacnetConfirmedServiceRequest.WritePropertyMultiple? writePropMult,
        out BacnetConfirmedServiceRequest.AddListElement? addListElement,
        out BacnetConfirmedServiceRequest.RemoveListElement? removeListElement,
        out BacnetConfirmedServiceRequest.DeviceCommunicationControl? dcc,
        out BacnetConfirmedServiceRequest.ConfirmedTextMessage? textMessage,
        out bool segmentedResponseAccepted,
        out byte maxSegmentsCode,
        out byte maxApduCode)
    {
        invokeId = 0;
        serviceChoice = default;
        headerParsed = false;
        readProp = null;
        readPropMult = null;
        writeProp = null;
        reinitDevice = null;
        readFile = null;
        writeFile = null;
        subscribeCov = null;
        subscribeCovProperty = null;
        readRange = null;
        acknowledgeAlarm = null;
        getAlarmSummary = null;
        getEnrollmentSummary = null;
        getEventInformation = null;
        createObject = null;
        deleteObject = null;
        writePropMult = null;
        addListElement = null;
        removeListElement = null;
        dcc = null;
        textMessage = null;
        segmentedResponseAccepted = false;
        maxSegmentsCode = 0;
        maxApduCode = 0;

        if (!BacnetApduCodec.TryDecodeConfirmedRequestHeader(apdu.Span, out invokeId, out _, out _, out serviceChoice, out int consumed, out segmentedResponseAccepted, out maxSegmentsCode, out maxApduCode))
        {
            return false;
        }

        headerParsed = true;

        var reader = new BacnetReader(apdu.Span.Slice(consumed));

        if (serviceChoice == BacnetConfirmedServiceChoice.ReadProperty)
        {
            if (ReadProperty.TryDecode(ref reader, out var request))
            {
                readProp = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.ReadPropertyMultiple)
        {
            if (ReadPropertyMultiple.TryDecode(ref reader, out var request))
            {
                readPropMult = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.WriteProperty)
        {
            if (WriteProperty.TryDecode(ref reader, out var request))
            {
                writeProp = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.ReinitializeDevice)
        {
            if (ReinitializeDeviceCodec.TryDecode(ref reader, out var request))
            {
                reinitDevice = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.AtomicReadFile)
        {
            if (AtomicReadFileCodec.TryDecodeRequest(ref reader, out var request))
            {
                readFile = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.AtomicWriteFile)
        {
            if (AtomicWriteFileCodec.TryDecodeRequest(ref reader, out var request))
            {
                writeFile = request;
                return true;
            }
        }
                else if (serviceChoice == BacnetConfirmedServiceChoice.ReadRange)
        {
            if (ReadRange.TryDecode(ref reader, out var request))
            {
                readRange = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.SubscribeCov)
        {
            if (SubscribeCovCodec.TryDecode(ref reader, out var request))
            {
                subscribeCov = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.SubscribeCovProperty)
        {
            if (SubscribeCovPropertyCodec.TryDecode(ref reader, out var request))
            {
                subscribeCovProperty = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.AcknowledgeAlarm)
        {
            if (AlarmAndEventCodec.TryDecodeAcknowledgeAlarm(ref reader, out var request))
            {
                acknowledgeAlarm = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.GetAlarmSummary)
        {
            getAlarmSummary = new BacnetConfirmedServiceRequest.GetAlarmSummary();
            return true;
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.GetEnrollmentSummary)
        {
            if (AlarmAndEventCodec.TryDecodeGetEnrollmentSummary(ref reader, out var request))
            {
                getEnrollmentSummary = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.GetEventInformation)
        {
            if (AlarmAndEventCodec.TryDecodeGetEventInformation(ref reader, out var request))
            {
                getEventInformation = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.CreateObject)
        {
            if (CreateObjectCodec.TryDecode(ref reader, out var request))
            {
                createObject = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.DeleteObject)
        {
            if (DeleteObjectCodec.TryDecode(ref reader, out var request))
            {
                deleteObject = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.WritePropertyMultiple)
        {
            if (WritePropertyMultiple.TryDecode(ref reader, out var request))
            {
                writePropMult = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.AddListElement)
        {
            if (AddListElementCodec.TryDecode(ref reader, out var request))
            {
                addListElement = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.RemoveListElement)
        {
            if (RemoveListElementCodec.TryDecode(ref reader, out var request))
            {
                removeListElement = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.DeviceCommunicationControl)
        {
            if (DeviceCommunicationControlCodec.TryDecode(ref reader, out var request))
            {
                dcc = request;
                return true;
            }
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.ConfirmedTextMessage)
        {
            if (TextMessageCodec.TryDecodeConfirmed(ref reader, out var request))
            {
                textMessage = request;
                return true;
            }
        }

        return false;
    }

    public static byte[]? BuildCreateObjectAckBody(BacnetConfirmedServiceAck.CreateObject ack)
    {
        byte[] buffer = new byte[64];
        var writer = new BacnetWriter(buffer);
        if (!CreateObjectAck.TryEncode(ref writer, ack)) return null;

        var body = new byte[writer.WrittenBytes];
        Array.Copy(buffer, 0, body, 0, body.Length);
        return body;
    }

    public static byte[]? BuildGetAlarmSummaryAckBody(BacnetConfirmedServiceAck.GetAlarmSummary ack)
    {
        byte[] buffer = new byte[65536];
        var writer = new BacnetWriter(buffer);
        if (!AlarmAndEventCodec.TryEncodeGetAlarmSummaryAck(ref writer, ack)) return null;
        var body = new byte[writer.WrittenBytes];
        Array.Copy(buffer, 0, body, 0, body.Length);
        return body;
    }

    public static byte[]? BuildGetEnrollmentSummaryAckBody(BacnetConfirmedServiceAck.GetEnrollmentSummary ack)
    {
        byte[] buffer = new byte[65536];
        var writer = new BacnetWriter(buffer);
        if (!AlarmAndEventCodec.TryEncodeGetEnrollmentSummaryAck(ref writer, ack)) return null;
        var body = new byte[writer.WrittenBytes];
        Array.Copy(buffer, 0, body, 0, body.Length);
        return body;
    }

    public static byte[]? BuildGetEventInformationAckBody(BacnetConfirmedServiceAck.GetEventInformation ack)
    {
        byte[] buffer = new byte[65536];
        var writer = new BacnetWriter(buffer);
        if (!AlarmAndEventCodec.TryEncodeGetEventInformationAck(ref writer, ack)) return null;
        var body = new byte[writer.WrittenBytes];
        Array.Copy(buffer, 0, body, 0, body.Length);
        return body;
    }

    public static byte[]? BuildRejectPayload(byte invokeId, BacnetRejectReason rejectReason)
    {
        byte[] buffer = new byte[16];
        var writer = new BacnetWriter(buffer);

        // Reject-PDU (Clause 20.1.2.11): PDU Type=6, Invoke ID, Reject Reason — 3 bytes, unsegmented, no NPDU expecting-reply
        byte b0 = (byte)((byte)BacnetPduType.Reject << 4);
        if (!writer.TryWriteByte(b0)) return null;
        if (!writer.TryWriteByte(invokeId)) return null;
        if (!writer.TryWriteByte((byte)rejectReason)) return null;

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] finalBuffer = new byte[16];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildAtomicReadFileAckPayload(byte invokeId, BacnetConfirmedServiceAck.AtomicReadFile ack)
    {
        byte[] buffer = new byte[65536];
        var writer = new BacnetWriter(buffer);
        if (!BacnetApduCodec.TryEncodeComplexAck(ref writer, isSegmented: false, moreFollows: false, invokeId: invokeId)) return null;
        if (!writer.TryWriteByte((byte)BacnetConfirmedServiceChoice.AtomicReadFile)) return null;
        if (!AtomicReadFileCodec.TryEncodeAck(ref writer, ack)) return null;

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] finalBuffer = new byte[65536];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildAtomicWriteFileAckPayload(byte invokeId, BacnetConfirmedServiceAck.AtomicWriteFile ack)
    {
        byte[] buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);
        if (!BacnetApduCodec.TryEncodeComplexAck(ref writer, isSegmented: false, moreFollows: false, invokeId: invokeId)) return null;
        if (!writer.TryWriteByte((byte)BacnetConfirmedServiceChoice.AtomicWriteFile)) return null;
        if (!AtomicWriteFileCodec.TryEncodeAck(ref writer, ack)) return null;

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] finalBuffer = new byte[1024];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }


    public static bool TryDecodeSegmentAck(
        ReadOnlyMemory<byte> apdu,
        out bool negativeAck,
        out byte invokeId,
        out byte seqNum,
        out byte actualWindowSize)
    {
        negativeAck = false;
        invokeId = 0;
        seqNum = 0;
        actualWindowSize = 0;

        return BacnetApduCodec.TryDecodeSegmentAck(
            apdu.Span, 
            out negativeAck, 
            out _, 
            out invokeId, 
            out seqNum, 
            out actualWindowSize);
    }

    public static byte[]? BuildAbortPayload(byte invokeId, bool server, byte abortReason)
    {
        byte[] buffer = new byte[64];
        var writer = new BacnetWriter(buffer);
        if (!BacnetApduCodec.TryEncodeAbort(ref writer, server, invokeId, abortReason)) return null;

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] finalBuffer = new byte[64];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildUnconfirmedCovNotificationPayload(
        uint subscriberProcessId,
        BacnetObjectId initiatingDeviceId,
        BacnetObjectId monitoredObjectId,
        uint timeRemaining,
        BacnetPropertyValue[] values)
    {
        byte[] buffer = new byte[65536];
        var writer = new BacnetWriter(buffer);
        if (!BacnetApduCodec.TryEncodeUnconfirmedRequest(ref writer, BacnetUnconfirmedServiceChoice.UnconfirmedCovNotification)) return null;
        if (!Codecs.CovNotificationCodec.TryEncodeUnconfirmed(ref writer, subscriberProcessId, initiatingDeviceId, monitoredObjectId, timeRemaining, values)) return null;

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: 0);
        byte[] finalBuffer = new byte[65536];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildConfirmedCovNotificationPayload(
        byte invokeId,
        uint subscriberProcessId,
        BacnetObjectId initiatingDeviceId,
        BacnetObjectId monitoredObjectId,
        uint timeRemaining,
        BacnetPropertyValue[] values,
        byte npduPriority = 0)
    {
        byte[] buffer = new byte[65536];
        var writer = new BacnetWriter(buffer);
        if (!BacnetApduCodec.TryEncodeConfirmedRequest(
                ref writer,
                isSegmented: false,
                moreFollows: false,
                segmentedResponseAccepted: false,
                maxSegments: 0,
                maxApduLength: 5,
                invokeId: invokeId))
        {
            return null;
        }

        if (!writer.TryWriteByte((byte)BacnetConfirmedServiceChoice.ConfirmedCovNotification)) return null;
        if (!Codecs.CovNotificationCodec.TryEncodeConfirmed(
                ref writer,
                subscriberProcessId,
                initiatingDeviceId,
                monitoredObjectId,
                timeRemaining,
                values))
        {
            return null;
        }

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: true, priority: npduPriority);
        byte[] finalBuffer = new byte[65536];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildUnconfirmedEventNotificationPayload(
        BacnetUnconfirmedServiceRequest.UnconfirmedEventNotification request,
        byte npduPriority = 0)
    {
        byte[] buffer = new byte[65536];
        var writer = new BacnetWriter(buffer);
        if (!BacnetApduCodec.TryEncodeUnconfirmedRequest(ref writer, BacnetUnconfirmedServiceChoice.UnconfirmedEventNotification)) return null;
        if (!Codecs.EventNotificationCodec.TryEncodeUnconfirmed(ref writer, request)) return null;

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: false, priority: npduPriority);
        byte[] finalBuffer = new byte[65536];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }

    public static byte[]? BuildConfirmedEventNotificationPayload(
        byte invokeId,
        BacnetConfirmedServiceRequest.ConfirmedEventNotification request,
        byte npduPriority = 0)
    {
        byte[] buffer = new byte[65536];
        var writer = new BacnetWriter(buffer);
        if (!BacnetApduCodec.TryEncodeConfirmedRequest(ref writer, isSegmented: false, moreFollows: false, segmentedResponseAccepted: false, maxSegments: 0, maxApduLength: 5, invokeId: invokeId)) return null;
        if (!writer.TryWriteByte((byte)BacnetConfirmedServiceChoice.ConfirmedEventNotification)) return null;
        if (!Codecs.EventNotificationCodec.TryEncodeConfirmed(ref writer, request)) return null;

        int apduLength = writer.WrittenBytes;
        var respNpdu = new BacnetNpdu(isNetworkMessage: false, expectingReply: true, priority: npduPriority);
        byte[] finalBuffer = new byte[65536];
        if (!BacnetNpduCodec.TryEncode(finalBuffer, respNpdu, out int npduLength)) return null;

        Array.Copy(buffer, 0, finalBuffer, npduLength, apduLength);
        int totalLength = npduLength + apduLength;

        var result = new byte[totalLength];
        Array.Copy(finalBuffer, 0, result, 0, totalLength);
        return result;
    }
}

