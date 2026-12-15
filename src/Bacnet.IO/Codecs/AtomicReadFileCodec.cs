using System;
using System.Collections.Generic;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

public static class AtomicReadFileCodec
{
    public static bool TryEncodeRequest(ref BacnetWriter writer, BacnetConfirmedServiceRequest.AtomicReadFile request)
    {
        // [0] fileIdentifier
        if (!writer.TryWriteContextObjectId(0, request.FileIdentifier)) return false;

        if (request.AccessMethod == BacnetConfirmedServiceRequest.AtomicReadFile.AccessMethodChoice.StreamAccess)
        {
            // [1] streamAccess (Opening Tag)
            if (!writer.TryWriteOpeningTag(1)) return false;
            // fileStartPosition (Application-tagged SignedInt)
            if (!writer.TryWriteSigned(request.FileStartPosition ?? 0)) return false;
            // requestedOctetCount (Application-tagged UnsignedInt)
            if (!writer.TryWriteUnsigned(request.RequestedOctetCount ?? 0)) return false;
            // streamAccess (Closing Tag)
            if (!writer.TryWriteClosingTag(1)) return false;
        }
        else
        {
            // [2] recordAccess (Opening Tag)
            if (!writer.TryWriteOpeningTag(2)) return false;
            // fileStartRecord (Application-tagged SignedInt)
            if (!writer.TryWriteSigned(request.FileStartRecord ?? 0)) return false;
            // requestedRecordCount (Application-tagged UnsignedInt)
            if (!writer.TryWriteUnsigned(request.RequestedRecordCount ?? 0)) return false;
            // recordAccess (Closing Tag)
            if (!writer.TryWriteClosingTag(2)) return false;
        }

        return true;
    }

    public static bool TryDecodeRequest(ref BacnetReader reader, out BacnetConfirmedServiceRequest.AtomicReadFile? request)
    {
        request = null;
        BacnetObjectId fileId = default;
        bool hasFileId = false;

        // [0] fileIdentifier
        if (!reader.TryReadTag(out var tag0) || tag0.TagNumber != 0 || !tag0.IsContextSpecific) return false;
        if (!reader.TryReadObjectId(out fileId)) return false;
        hasFileId = true;

        if (!reader.TryReadTag(out var choiceTag)) return false;
        if (!choiceTag.IsOpeningTag) return false;

        if (choiceTag.TagNumber == 1) // streamAccess
        {
            if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var startPosVal) || startPosVal.Tag != BacnetApplicationTags.SignedInt) return false;
            if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var countVal) || countVal.Tag != BacnetApplicationTags.UnsignedInt) return false;
            if (!reader.TryReadTag(out var closingTag) || !closingTag.IsClosingTagOf(1)) return false;

            request = BacnetConfirmedServiceRequest.AtomicReadFile.CreateStreamAccess(
                fileId,
                (int)Convert.ToInt64(startPosVal.RawValue),
                Convert.ToUInt32(countVal.RawValue));
            return true;
        }
        else if (choiceTag.TagNumber == 2) // recordAccess
        {
            if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var startRecVal) || startRecVal.Tag != BacnetApplicationTags.SignedInt) return false;
            if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var countVal) || countVal.Tag != BacnetApplicationTags.UnsignedInt) return false;
            if (!reader.TryReadTag(out var closingTag) || !closingTag.IsClosingTagOf(2)) return false;

            request = BacnetConfirmedServiceRequest.AtomicReadFile.CreateRecordAccess(
                fileId,
                (int)Convert.ToInt64(startRecVal.RawValue),
                Convert.ToUInt32(countVal.RawValue));
            return true;
        }

        return false;
    }

    public static bool TryEncodeAck(ref BacnetWriter writer, BacnetConfirmedServiceAck.AtomicReadFile ack)
    {
        // [0] endOfFile (Context-tagged Boolean)
        if (!writer.TryWriteBooleanContext(0, ack.EndOfFile)) return false;

        if (ack.AccessMethod == BacnetConfirmedServiceAck.AtomicReadFile.AccessMethodChoice.StreamAccess)
        {
            // [1] streamAccess (Opening Tag)
            if (!writer.TryWriteOpeningTag(1)) return false;
            // fileStartPosition (Application-tagged SignedInt)
            if (!writer.TryWriteSigned(ack.FileStartPosition ?? 0)) return false;
            // fileData (Application-tagged OctetString)
            if (!writer.TryWriteOctetString(ack.FileData.ToArray())) return false;
            // streamAccess (Closing Tag)
            if (!writer.TryWriteClosingTag(1)) return false;
        }
        else
        {
            // [2] recordAccess (Opening Tag)
            if (!writer.TryWriteOpeningTag(2)) return false;
            // fileStartRecord (Application-tagged SignedInt)
            if (!writer.TryWriteSigned(ack.FileStartRecord ?? 0)) return false;
            // returnedRecordCount (Application-tagged UnsignedInt)
            if (!writer.TryWriteUnsigned(ack.ReturnedRecordCount ?? 0)) return false;
            // fileRecordData [3] SEQUENCE OF OCTET STRING
            if (!writer.TryWriteOpeningTag(3)) return false;
            var records = ack.FileRecordData;
            for (int i = 0; i < records.Length; i++)
            {
                if (!writer.TryWriteOctetString(records.Span[i].ToArray())) return false;
            }
            if (!writer.TryWriteClosingTag(3)) return false;
            // recordAccess (Closing Tag)
            if (!writer.TryWriteClosingTag(2)) return false;
        }

        return true;
    }

    public static bool TryDecodeAck(ref BacnetReader reader, out BacnetConfirmedServiceAck.AtomicReadFile? ack)
    {
        ack = null;
        bool endOfFile = false;

        // [0] endOfFile
        if (!reader.TryReadContextBoolean(0, out endOfFile)) return false;

        if (!reader.TryReadTag(out var choiceTag)) return false;
        if (!choiceTag.IsOpeningTag) return false;

        if (choiceTag.TagNumber == 1) // streamAccess
        {
            if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var startPosVal) || startPosVal.Tag != BacnetApplicationTags.SignedInt) return false;
            if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var dataVal) || dataVal.Tag != BacnetApplicationTags.OctetString) return false;
            if (!reader.TryReadTag(out var closingTag) || !closingTag.IsClosingTagOf(1)) return false;

            ack = BacnetConfirmedServiceAck.AtomicReadFile.CreateStreamAccess(
                endOfFile,
                (int)Convert.ToInt64(startPosVal.RawValue),
                (byte[])dataVal.RawValue!);
            return true;
        }
        else if (choiceTag.TagNumber == 2) // recordAccess
        {
            if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var startRecVal) || startRecVal.Tag != BacnetApplicationTags.SignedInt) return false;
            if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var countVal) || countVal.Tag != BacnetApplicationTags.UnsignedInt) return false;

            // [3] fileRecordData (Opening Tag)
            if (!reader.TryReadTag(out var recordsOpeningTag) || !recordsOpeningTag.IsOpeningTag || recordsOpeningTag.TagNumber != 3) return false;
            
            var recordsList = new List<ReadOnlyMemory<byte>>();
            while (reader.RemainingBytes > 0)
            {
                var backup = reader;
                if (!reader.TryReadTag(out var tag) || tag.IsClosingTagOf(3))
                {
                    if (tag.IsClosingTagOf(3)) break;
                    reader = backup;
                    break;
                }
                
                reader = backup; // rollback to read as application value
                if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var recVal) || recVal.Tag != BacnetApplicationTags.OctetString) return false;
                recordsList.Add((byte[])recVal.RawValue!);
            }

            if (!reader.TryReadTag(out var closingTag2) || !closingTag2.IsClosingTagOf(2)) return false;

            ack = BacnetConfirmedServiceAck.AtomicReadFile.CreateRecordAccess(
                endOfFile,
                (int)Convert.ToInt64(startRecVal.RawValue),
                Convert.ToUInt32(countVal.RawValue),
                recordsList.ToArray());
            return true;
        }

        return false;
    }
}
