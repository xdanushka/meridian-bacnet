using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetConfirmedServiceRequest
{
    // ==========================================================================
    // CHOICE [6] atomic-read-file
    // ==========================================================================

    public sealed class AtomicReadFile : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.AtomicReadFile;

        public enum AccessMethodChoice : byte
        {
            StreamAccess = 0,
            RecordAccess = 1
        }

        public BacnetObjectId FileIdentifier { get; }
        public AccessMethodChoice AccessMethod { get; }
        
        // Stream Access
        public int? FileStartPosition { get; }
        public uint? RequestedOctetCount { get; }

        // Record Access
        public int? FileStartRecord { get; }
        public uint? RequestedRecordCount { get; }

        private AtomicReadFile(
            BacnetObjectId fileIdentifier, 
            AccessMethodChoice accessMethod, 
            int? fileStartPosition, 
            uint? requestedOctetCount, 
            int? fileStartRecord, 
            uint? requestedRecordCount)
        {
            FileIdentifier = fileIdentifier;
            AccessMethod = accessMethod;
            FileStartPosition = fileStartPosition;
            RequestedOctetCount = requestedOctetCount;
            FileStartRecord = fileStartRecord;
            RequestedRecordCount = requestedRecordCount;
        }

        public static AtomicReadFile CreateStreamAccess(BacnetObjectId fileIdentifier, int fileStartPosition, uint requestedOctetCount) =>
            new(fileIdentifier, AccessMethodChoice.StreamAccess, fileStartPosition, requestedOctetCount, null, null);

        public static AtomicReadFile CreateRecordAccess(BacnetObjectId fileIdentifier, int fileStartRecord, uint requestedRecordCount) =>
            new(fileIdentifier, AccessMethodChoice.RecordAccess, null, null, fileStartRecord, requestedRecordCount);
    }

    // ==========================================================================
    // CHOICE [7] atomic-write-file
    // ==========================================================================

    public sealed class AtomicWriteFile : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.AtomicWriteFile;

        public enum AccessMethodChoice : byte
        {
            StreamAccess = 0,
            RecordAccess = 1
        }

        public BacnetObjectId FileIdentifier { get; }
        public AccessMethodChoice AccessMethod { get; }
        
        // Stream Access
        public int? FileStartPosition { get; }
        public ReadOnlyMemory<byte> FileData { get; }

        // Record Access
        public int? FileStartRecord { get; }
        public uint? RecordCount { get; }
        public ReadOnlyMemory<ReadOnlyMemory<byte>> FileRecordData { get; }

        private AtomicWriteFile(
            BacnetObjectId fileIdentifier, 
            AccessMethodChoice accessMethod, 
            int? fileStartPosition, 
            ReadOnlyMemory<byte> fileData, 
            int? fileStartRecord, 
            uint? recordCount, 
            ReadOnlyMemory<ReadOnlyMemory<byte>> fileRecordData)
        {
            FileIdentifier = fileIdentifier;
            AccessMethod = accessMethod;
            FileStartPosition = fileStartPosition;
            FileData = fileData;
            FileStartRecord = fileStartRecord;
            RecordCount = recordCount;
            FileRecordData = fileRecordData;
        }

        public static AtomicWriteFile CreateStreamAccess(BacnetObjectId fileIdentifier, int fileStartPosition, ReadOnlyMemory<byte> fileData) =>
            new(fileIdentifier, AccessMethodChoice.StreamAccess, fileStartPosition, fileData, null, null, default);

        public static AtomicWriteFile CreateRecordAccess(BacnetObjectId fileIdentifier, int fileStartRecord, uint recordCount, ReadOnlyMemory<ReadOnlyMemory<byte>> fileRecordData) =>
            new(fileIdentifier, AccessMethodChoice.RecordAccess, null, default, fileStartRecord, recordCount, fileRecordData);
    }
}
