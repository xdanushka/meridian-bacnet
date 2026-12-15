using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.File;
using Bacnet.Client.Database.Properties.Backup;
using Bacnet.Client.Database.Behaviours;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class BackupRestoreTests
{
    [Fact]
    public void ReinitializeDeviceCodec_EncodeDecode_ShouldWork()
    {
        var request = new BacnetConfirmedServiceRequest.ReinitializeDevice(
            BacnetReinitializedState.StartBackup,
            "secretPass123");

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(ReinitializeDeviceCodec.TryEncode(ref writer, request));
        int encodedLength = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, encodedLength));
        Assert.True(ReinitializeDeviceCodec.TryDecode(ref reader, out var decodedRequest));
        Assert.NotNull(decodedRequest);
        Assert.Equal(BacnetReinitializedState.StartBackup, decodedRequest.ReinitializedStateOfDevice);
        Assert.Equal("secretPass123", decodedRequest.Password);
    }

    [Fact]
    public void AtomicReadFileCodec_RequestEncodeDecode_ShouldWork()
    {
        var fileId = new BacnetObjectId(BacnetObjectType.File, 1);
        var request = BacnetConfirmedServiceRequest.AtomicReadFile.CreateStreamAccess(fileId, 100, 50);

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(AtomicReadFileCodec.TryEncodeRequest(ref writer, request));
        int len = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, len));
        Assert.True(AtomicReadFileCodec.TryDecodeRequest(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(fileId, decoded.FileIdentifier);
        Assert.Equal(BacnetConfirmedServiceRequest.AtomicReadFile.AccessMethodChoice.StreamAccess, decoded.AccessMethod);
        Assert.Equal(100, decoded.FileStartPosition);
        Assert.Equal(50u, decoded.RequestedOctetCount);
    }

    [Fact]
    public void AtomicReadFileCodec_AckEncodeDecode_ShouldWork()
    {
        var fileData = new byte[] { 1, 2, 3, 4, 5 };
        var ack = BacnetConfirmedServiceAck.AtomicReadFile.CreateStreamAccess(true, 200, fileData);

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(AtomicReadFileCodec.TryEncodeAck(ref writer, ack));
        int len = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, len));
        Assert.True(AtomicReadFileCodec.TryDecodeAck(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.True(decoded.EndOfFile);
        Assert.Equal(BacnetConfirmedServiceAck.AtomicReadFile.AccessMethodChoice.StreamAccess, decoded.AccessMethod);
        Assert.Equal(200, decoded.FileStartPosition);
        Assert.True(fileData.SequenceEqual(decoded.FileData.ToArray()));
    }

    [Fact]
    public void AtomicWriteFileCodec_RequestEncodeDecode_ShouldWork()
    {
        var fileId = new BacnetObjectId(BacnetObjectType.File, 2);
        var fileData = new byte[] { 10, 20, 30 };
        var request = BacnetConfirmedServiceRequest.AtomicWriteFile.CreateStreamAccess(fileId, 300, fileData);

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(AtomicWriteFileCodec.TryEncodeRequest(ref writer, request));
        int len = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, len));
        Assert.True(AtomicWriteFileCodec.TryDecodeRequest(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(fileId, decoded.FileIdentifier);
        Assert.Equal(BacnetConfirmedServiceRequest.AtomicWriteFile.AccessMethodChoice.StreamAccess, decoded.AccessMethod);
        Assert.Equal(300, decoded.FileStartPosition);
        Assert.True(fileData.SequenceEqual(decoded.FileData.ToArray()));
    }

    [Fact]
    public void AtomicWriteFileCodec_AckEncodeDecode_ShouldWork()
    {
        var ack = BacnetConfirmedServiceAck.AtomicWriteFile.CreateFileStartPosition(400);

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(AtomicWriteFileCodec.TryEncodeAck(ref writer, ack));
        int len = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, len));
        Assert.True(AtomicWriteFileCodec.TryDecodeAck(ref reader, out var decoded));
        Assert.NotNull(decoded);
        Assert.Equal(400, decoded.Value);
        Assert.Equal(BacnetConfirmedServiceAck.AtomicWriteFile.AccessMethodChoice.FileStartPosition, decoded.AccessMethod);
    }

    [Fact]
    public void FileObject_ReadAndWrite_ShouldWork()
    {
        var fileId = new BacnetObjectId(BacnetObjectType.File, 1);
        var fileObj = new FileObject(fileId, "TestConfig");

        var initialContent = new byte[] { 1, 2, 3, 4, 5 };
        fileObj.SetContent(initialContent);

        // Verify size
        var sizeProp = fileObj.GetProperty<FileSizeProperty>();
        Assert.NotNull(sizeProp);
        Assert.Equal(5u, sizeProp.Value);

        // Read stream
        var readData = fileObj.ReadStream(2, 2);
        Assert.Equal(new byte[] { 3, 4 }, readData);

        // Write stream extending file
        fileObj.WriteStream(4, new byte[] { 9, 8, 7 });
        Assert.Equal(7u, sizeProp.Value);
        Assert.Equal(new byte[] { 1, 2, 3, 4, 9, 8, 7 }, fileObj.GetContent());
    }

    [Fact]
    public void DeviceObject_BackupRestoreStateTransitions_ShouldWork()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        db.AddOrUpdateObject(deviceId, "TestDevice");
        var devObj = db.GetObject(deviceId) as DeviceObject;
        Assert.NotNull(devObj);

        // Verify initial state is Idle
        Assert.Equal(BacnetBackupState.Idle, devObj.BackupState);

        // Transition to backup
        devObj.StartBackup();
        Assert.Equal(BacnetBackupState.PreparingForBackup, devObj.BackupState);

        devObj.TouchBackupActivity();
        Assert.Equal(BacnetBackupState.PerformingABackup, devObj.BackupState);

        devObj.EndBackup();
        Assert.Equal(BacnetBackupState.Idle, devObj.BackupState);

        // Transition to restore
        devObj.StartRestore();
        Assert.Equal(BacnetBackupState.PreparingForRestore, devObj.BackupState);

        devObj.TouchBackupActivity();
        Assert.Equal(BacnetBackupState.PerformingARestore, devObj.BackupState);

        var now = DateTime.Now;
        var bDate = BacnetDate.FromDateTime(now);
        var bTime = new BacnetTime((byte)now.Hour, (byte)now.Minute, (byte)now.Second, 0);
        devObj.EndRestore(new BacnetDateTime(bDate, bTime));

        Assert.Equal(BacnetBackupState.Idle, devObj.BackupState);
    }

    [Fact]
    public void DeviceObject_RestartProperties_ShouldWork()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 200);
        db.AddOrUpdateObject(deviceId, "RestartDevice");
        var devObj = db.GetObject(deviceId) as DeviceObject;
        Assert.NotNull(devObj);

        // Verify initial restart reason is Unknown
        var reasonProp = devObj.GetProperty<LastRestartReasonProperty>();
        Assert.NotNull(reasonProp);
        Assert.Equal(BacnetRestartReason.Unknown, reasonProp.Value);

        // Verify initial time of restart is set
        var timeProp = devObj.GetProperty<TimeOfDeviceRestartProperty>();
        Assert.NotNull(timeProp);

        // Record a Coldstart
        devObj.RecordRestart(BacnetRestartReason.Coldstart);
        Assert.Equal(BacnetRestartReason.Coldstart, reasonProp.Value);
    }

    [Fact]
    public async Task DeviceDatabaseHandler_ShouldRecordRestartReason_OnReinitializeRequest()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 300);
        db.AddOrUpdateObject(deviceId, "RestartDevice");
        var devObj = db.GetObject(deviceId) as DeviceObject;
        Assert.NotNull(devObj);

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, db, deviceId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        var request = new BacnetConfirmedServiceRequest.ReinitializeDevice(
            BacnetReinitializedState.Coldstart,
            DeviceCommunicationControlBehaviour.RequiredPassword);
        var remoteAddr = new BacnetAddress(0, new byte[] { 10, 0, 0, 20 });

        // Simulate reinitialize device coldstart request using synchronous helper to avoid ref struct in async method
        var apdu = EncodeReinitRequest(request);

        var handled = await handler.HandleIncomingMessageAsync(mockSender, remoteAddr, BacnetPduType.ConfirmedRequest, apdu);
        Assert.True(handled);

        // Verify restart reason was recorded on local device
        var reasonProp = devObj.GetProperty<LastRestartReasonProperty>();
        Assert.NotNull(reasonProp);
        Assert.Equal(BacnetRestartReason.Coldstart, reasonProp.Value);

        handler.Cleanup();
        devObj.Cleanup();
    }

    [Fact]
    public async Task DeviceDatabaseHandler_WrongOrMissingPassword_ReturnsPasswordFailure()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 301);
        db.AddOrUpdateObject(deviceId, "RestartDevice");
        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, db, deviceId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);
        var remoteAddr = new BacnetAddress(0, new byte[] { 10, 0, 0, 20 });

        var missing = EncodeReinitRequest(
            new BacnetConfirmedServiceRequest.ReinitializeDevice(BacnetReinitializedState.Coldstart));
        Assert.True(await handler.HandleIncomingMessageAsync(mockSender, remoteAddr, BacnetPduType.ConfirmedRequest, missing));
        Assert.Equal(BacnetErrorCode.PasswordFailure, GetErrorCode(mockSender.LastSentPayload!));

        mockSender.Reset();
        var wrong = EncodeReinitRequest(
            new BacnetConfirmedServiceRequest.ReinitializeDevice(BacnetReinitializedState.Warmstart, "wrong"));
        Assert.True(await handler.HandleIncomingMessageAsync(mockSender, remoteAddr, BacnetPduType.ConfirmedRequest, wrong));
        Assert.Equal(BacnetErrorCode.PasswordFailure, GetErrorCode(mockSender.LastSentPayload!));

        handler.Cleanup();
    }

    private static BacnetErrorCode GetErrorCode(byte[] payload)
    {
        Assert.True(BacnetNpduCodec.TryDecode(payload.AsSpan(), out _, out int npduLen));
        var apdu = payload.AsSpan(npduLen);
        Assert.True(BacnetApduCodec.TryDecodeErrorPdu(apdu, out _, out _, out int consumed));
        var reader = new BacnetReader(apdu.Slice(consumed));
        Assert.True(BacnetErrorCodec.TryDecode(ref reader, out var error));
        return error.ErrorCode;
    }

    private byte[] EncodeReinitRequest(BacnetConfirmedServiceRequest.ReinitializeDevice request)
    {
        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        // Prepend confirmed request APDU header
        Assert.True(BacnetApduCodec.TryEncodeConfirmedRequest(ref writer, false, false, false, 0, 5, 1));
        // Prepend Service Choice
        Assert.True(writer.TryWriteByte((byte)BacnetConfirmedServiceChoice.ReinitializeDevice));
        // Encode service request payload
        Assert.True(ReinitializeDeviceCodec.TryEncode(ref writer, request));
        return buffer.AsSpan(0, writer.WrittenBytes).ToArray();
    }
}
