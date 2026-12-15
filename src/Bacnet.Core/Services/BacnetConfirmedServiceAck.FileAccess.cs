using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetConfirmedServiceAck
{
    // ==========================================================================
    // CHOICE [6] atomic-read-file
    // ==========================================================================

    public sealed class AtomicReadFile : BacnetConfirmedServiceAck
    {
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.AtomicReadFile;

        public enum AccessMethodChoice : byte
        {
            StreamAccess = 0,
            RecordAccess = 1
        }

        public bool EndOfFile { get; }
        public AccessMethodChoice AccessMethod { get; }
        
        // Stream Access
        public int? FileStartPosition { get; }
        public ReadOnlyMemory<byte> FileData { get; }

        // Record Access
        public int? FileStartRecord { get; }
        public uint? ReturnedRecordCount { get; }
        public ReadOnlyMemory<ReadOnlyMemory<byte>> FileRecordData { get; }

        private AtomicReadFile(
            bool endOfFile,
            AccessMethodChoice accessMethod,
            int? fileStartPosition,
            ReadOnlyMemory<byte> fileData,
            int? fileStartRecord,
            uint? returnedRecordCount,
            ReadOnlyMemory<ReadOnlyMemory<byte>> fileRecordData)
        {
            EndOfFile = endOfFile;
            AccessMethod = accessMethod;
            FileStartPosition = fileStartPosition;
            FileData = fileData;
            FileStartRecord = fileStartRecord;
            ReturnedRecordCount = returnedRecordCount;
            FileRecordData = fileRecordData;
        }

        public static AtomicReadFile CreateStreamAccess(bool endOfFile, int fileStartPosition, ReadOnlyMemory<byte> fileData) =>
            new(endOfFile, AccessMethodChoice.StreamAccess, fileStartPosition, fileData, null, null, default);

        public static AtomicReadFile CreateRecordAccess(bool endOfFile, int fileStartRecord, uint returnedRecordCount, ReadOnlyMemory<ReadOnlyMemory<byte>> fileRecordData) =>
            new(endOfFile, AccessMethodChoice.RecordAccess, null, default, fileStartRecord, returnedRecordCount, fileRecordData);
    }

    // ==========================================================================
    // CHOICE [7] atomic-write-file
    // ==========================================================================

    public sealed class AtomicWriteFile : BacnetConfirmedServiceAck
    {
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.AtomicWriteFile;

        public enum AccessMethodChoice : byte
        {
            FileStartPosition = 0,
            FileStartRecord = 1
        }

        public AccessMethodChoice AccessMethod { get; }
        public int Value { get; }

        private AtomicWriteFile(AccessMethodChoice accessMethod, int value)
        {
            AccessMethod = accessMethod;
            Value = value;
        }

        public static AtomicWriteFile CreateFileStartPosition(int fileStartPosition) =>
            new(AccessMethodChoice.FileStartPosition, fileStartPosition);

        public static AtomicWriteFile CreateFileStartRecord(int fileStartRecord) =>
            new(AccessMethodChoice.FileStartRecord, fileStartRecord);
    }
}
