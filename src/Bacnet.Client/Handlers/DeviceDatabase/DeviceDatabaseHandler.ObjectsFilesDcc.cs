using Bacnet.Client.Database;
using Bacnet.Client.Database.Alarm;
using Bacnet.Client.Database.Cov;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Client.Database.NotificationClass;
using Bacnet.Client.Database.ReadRange;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Debug;
using Bacnet.Client.Exceptions;
using Bacnet.Client.Runtime;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;


namespace Bacnet.Client;

public partial class DeviceDatabaseHandler
{
    private async Task HandleReinitializeDeviceAsync(
        IBacnetSender sender, 
        BacnetAddress destination, 
        byte invokeId, 
        BacnetConfirmedServiceRequest.ReinitializeDevice request)
    {
        var deviceObj = _database.GetObject(_deviceId) as DeviceObject;
        if (deviceObj == null)
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.ReinitializeDevice, BacnetErrorClass.Device, BacnetErrorCode.InternalError);
            return;
        }

        if (!string.Equals(request.Password, DeviceCommunicationControlBehaviour.RequiredPassword, StringComparison.Ordinal))
        {
            await SendErrorAsync(
                sender,
                destination,
                invokeId,
                BacnetConfirmedServiceChoice.ReinitializeDevice,
                BacnetErrorClass.Security,
                BacnetErrorCode.PasswordFailure);
            return;
        }

        _logger.LogInformation("Processing ReinitializeDevice: State={State}", request.ReinitializedStateOfDevice);

        switch (request.ReinitializedStateOfDevice)
        {
            case BacnetReinitializedState.Coldstart:
                deviceObj.RecordRestart(BacnetRestartReason.Coldstart);
                break;
            case BacnetReinitializedState.Warmstart:
                deviceObj.RecordRestart(BacnetRestartReason.Warmstart);
                break;
            case BacnetReinitializedState.StartBackup:
                deviceObj.StartBackup();
                break;
            case BacnetReinitializedState.EndBackup:
                deviceObj.EndBackup();
                break;
            case BacnetReinitializedState.StartRestore:
                deviceObj.StartRestore();
                break;
            case BacnetReinitializedState.EndRestore:
                // Find configuration file
                var fileObj = _database.GetAllObjects()
                    .OfType<FileObject>()
                    .FirstOrDefault();

                byte[]? configBytes = fileObj?.GetContent();

                // Get current date/time to record in LastRestoreTime
                var now = DateTime.Now;
                var bDate = BacnetDate.FromDateTime(now);
                var bTime = new BacnetTime((byte)now.Hour, (byte)now.Minute, (byte)now.Second, 0);
                deviceObj.EndRestore(new BacnetDateTime(bDate, bTime));

                // Send Simple ACK first to acknowledge request
                await SendSimpleAckAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.ReinitializeDevice);

                // Trigger configuration restored callback
                if (configBytes != null)
                {
                    ConfigurationRestored?.Invoke(configBytes);
                }
                return;

            case BacnetReinitializedState.AbortRestore:
                deviceObj.CancelBackupRestore(isBackup: false);
                break;
            default:
                await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.ReinitializeDevice, BacnetErrorClass.Services, BacnetErrorCode.ServiceRequestDenied);
                return;
        }

        await SendSimpleAckAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.ReinitializeDevice);
    }

    private async Task HandleAtomicReadFileAsync(
        IBacnetSender sender, 
        BacnetAddress destination, 
        byte invokeId, 
        BacnetConfirmedServiceRequest.AtomicReadFile request)
    {
        var fileObj = _database.GetObject(request.FileIdentifier) as FileObject;
        if (fileObj == null)
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.AtomicReadFile, BacnetErrorClass.Object, BacnetErrorCode.UnknownObject);
            return;
        }

        var deviceObj = _database.GetObject(_deviceId) as DeviceObject;
        deviceObj?.TouchBackupActivity();

        if (request.AccessMethod == BacnetConfirmedServiceRequest.AtomicReadFile.AccessMethodChoice.StreamAccess)
        {
            int startPos = request.FileStartPosition ?? 0;
            uint count = request.RequestedOctetCount ?? 0;

            byte[] data = fileObj.ReadStream(startPos, count);
            bool endOfFile = (startPos + data.Length) >= fileObj.GetContent().Length;

            var ack = BacnetConfirmedServiceAck.AtomicReadFile.CreateStreamAccess(endOfFile, startPos, data);
            var payload = BacnetMessageBuilder.BuildAtomicReadFileAckPayload(invokeId, ack);
            if (payload != null)
            {
                await sender.SendAsync(destination, payload);
            }
            else
            {
                await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.AtomicReadFile, BacnetErrorClass.Device, BacnetErrorCode.InternalError);
            }
        }
        else
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.AtomicReadFile, BacnetErrorClass.Services, BacnetErrorCode.ServiceRequestDenied);
        }
    }

    private async Task HandleAtomicWriteFileAsync(
        IBacnetSender sender, 
        BacnetAddress destination, 
        byte invokeId, 
        BacnetConfirmedServiceRequest.AtomicWriteFile request)
    {
        var fileObj = _database.GetObject(request.FileIdentifier) as FileObject;
        if (fileObj == null)
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.AtomicWriteFile, BacnetErrorClass.Object, BacnetErrorCode.UnknownObject);
            return;
        }

        var deviceObj = _database.GetObject(_deviceId) as DeviceObject;
        if (deviceObj != null && deviceObj.BackupState != BacnetBackupState.PreparingForRestore && deviceObj.BackupState != BacnetBackupState.PerformingARestore)
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.AtomicWriteFile, BacnetErrorClass.Device, BacnetErrorCode.WriteAccessDenied);
            return;
        }
        deviceObj?.TouchBackupActivity();

        if (request.AccessMethod == BacnetConfirmedServiceRequest.AtomicWriteFile.AccessMethodChoice.StreamAccess)
        {
            int startPos = request.FileStartPosition ?? 0;
            byte[] data = request.FileData.ToArray();

            fileObj.WriteStream(startPos, data);

            var ack = BacnetConfirmedServiceAck.AtomicWriteFile.CreateFileStartPosition(startPos);
            var payload = BacnetMessageBuilder.BuildAtomicWriteFileAckPayload(invokeId, ack);
            if (payload != null)
            {
                await sender.SendAsync(destination, payload);
            }
            else
            {
                await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.AtomicWriteFile, BacnetErrorClass.Device, BacnetErrorCode.InternalError);
            }
        }
        else
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.AtomicWriteFile, BacnetErrorClass.Services, BacnetErrorCode.ServiceRequestDenied);
        }
    }

    private async Task SendSimpleAckAsync(IBacnetSender sender, BacnetAddress destination, byte invokeId, BacnetConfirmedServiceChoice serviceChoice)
    {
        var payload = BacnetMessageBuilder.BuildWritePropertyAckPayload(invokeId, serviceChoice);
        if (payload != null)
        {
            await sender.SendAsync(destination, payload);
        }
    }
    private async Task HandleConfirmedTextMessageAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.ConfirmedTextMessage request)
    {
        if (GetTextMessageBehaviour() == null)
        {
            await SendRejectAsync(sender, destination, invokeId, BacnetRejectReason.UnrecognizedService);
            return;
        }

        try
        {
            RecordTextMessageFromConfirmed(request);
            _logger.LogInformation(
                "ConfirmedTextMessage recorded: Source={Source}, Priority={Priority}, Message={Message}",
                request.TextMessageSourceDevice,
                request.MessagePriority,
                request.Message);
            await SendSimpleAckAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.ConfirmedTextMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process ConfirmedTextMessage");
            await SendErrorAsync(
                sender,
                destination,
                invokeId,
                BacnetConfirmedServiceChoice.ConfirmedTextMessage,
                BacnetErrorClass.Device,
                BacnetErrorCode.Other);
        }
    }

    private void RecordTextMessageFromConfirmed(BacnetConfirmedServiceRequest.ConfirmedTextMessage request)
    {
        bool? classIsNumeric = null;
        uint? classNumeric = null;
        string? classCharacter = null;
        if (request.MessageClass.HasValue)
        {
            classIsNumeric = request.MessageClass.Value.IsNumeric;
            if (request.MessageClass.Value.IsNumeric)
                classNumeric = request.MessageClass.Value.Numeric;
            else
                classCharacter = request.MessageClass.Value.Character;
        }

        GetTextMessageBehaviour()?.Record(
            request.TextMessageSourceDevice,
            request.MessagePriority,
            request.Message,
            confirmed: true,
            classIsNumeric,
            classNumeric,
            classCharacter);
    }

    private void RecordTextMessageFromUnconfirmed(BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage request)
    {
        bool? classIsNumeric = null;
        uint? classNumeric = null;
        string? classCharacter = null;
        if (request.MessageClass.HasValue)
        {
            classIsNumeric = request.MessageClass.Value.IsNumeric;
            if (request.MessageClass.Value.IsNumeric)
                classNumeric = request.MessageClass.Value.Numeric;
            else
                classCharacter = request.MessageClass.Value.Character;
        }

        GetTextMessageBehaviour()?.Record(
            request.TextMessageSourceDevice,
            request.MessagePriority,
            request.Message,
            confirmed: false,
            classIsNumeric,
            classNumeric,
            classCharacter);
    }

    private async Task HandleDeviceCommunicationControlAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.DeviceCommunicationControl request)
    {
        var dcc = GetDccBehaviour();
        if (dcc == null)
        {
            await SendRejectAsync(sender, destination, invokeId, BacnetRejectReason.UnrecognizedService);
            return;
        }

        try
        {
            if (!dcc.TryApply(request.Password, request.EnableDisable, request.TimeDuration, out var error))
            {
                var bacnetError = error ?? new BacnetError(BacnetErrorClass.Security, BacnetErrorCode.PasswordFailure);
                await SendErrorAsync(
                    sender,
                    destination,
                    invokeId,
                    BacnetConfirmedServiceChoice.DeviceCommunicationControl,
                    bacnetError.ErrorClass,
                    bacnetError.ErrorCode);
                return;
            }

            _logger.LogInformation(
                "DeviceCommunicationControl applied: State={State}, DurationMinutes={Duration}",
                request.EnableDisable,
                request.TimeDuration);
            await SendSimpleAckAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.DeviceCommunicationControl);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process DeviceCommunicationControl");
            await SendErrorAsync(
                sender,
                destination,
                invokeId,
                BacnetConfirmedServiceChoice.DeviceCommunicationControl,
                BacnetErrorClass.Device,
                BacnetErrorCode.Other);
        }
    }

    private async Task HandleCreateObjectAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.CreateObject request,
        uint clientMaxApdu,
        uint clientMaxSegments,
        bool clientSegmentedResponseAccepted)
    {
        if (!HasObjectManagementCapability())
        {
            await SendRejectAsync(sender, destination, invokeId, BacnetRejectReason.UnrecognizedService);
            return;
        }

        try
        {
            if (!ObjectLifecycleService.TryCreate(
                    _database,
                    request.Specifier,
                    request.ListOfInitialValues,
                    LifecycleObserver,
                    out var createdId,
                    out var error))
            {
                var bacnetError = error ?? new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.Other);
                await SendErrorAsync(
                    sender,
                    destination,
                    invokeId,
                    BacnetConfirmedServiceChoice.CreateObject,
                    bacnetError.ErrorClass,
                    bacnetError.ErrorCode);
                return;
            }

            var body = BacnetMessageBuilder.BuildCreateObjectAckBody(new BacnetConfirmedServiceAck.CreateObject(createdId));
            if (body != null)
            {
                await SendConfirmedResponseAsync(
                    sender,
                    destination,
                    invokeId,
                    BacnetConfirmedServiceChoice.CreateObject,
                    body,
                    clientMaxApdu,
                    clientMaxSegments,
                    clientSegmentedResponseAccepted);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process CreateObject");
            await SendErrorAsync(
                sender,
                destination,
                invokeId,
                BacnetConfirmedServiceChoice.CreateObject,
                BacnetErrorClass.Device,
                BacnetErrorCode.Other);
        }
    }

    private async Task HandleDeleteObjectAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.DeleteObject request)
    {
        if (!HasObjectManagementCapability())
        {
            await SendRejectAsync(sender, destination, invokeId, BacnetRejectReason.UnrecognizedService);
            return;
        }

        try
        {
            if (!ObjectLifecycleService.TryDelete(_database, request.ObjectIdentifier, LifecycleObserver, out var error))
            {
                var bacnetError = error ?? new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.Other);
                await SendErrorAsync(
                    sender,
                    destination,
                    invokeId,
                    BacnetConfirmedServiceChoice.DeleteObject,
                    bacnetError.ErrorClass,
                    bacnetError.ErrorCode);
                return;
            }

            await SendSimpleAckAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.DeleteObject);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process DeleteObject");
            await SendErrorAsync(
                sender,
                destination,
                invokeId,
                BacnetConfirmedServiceChoice.DeleteObject,
                BacnetErrorClass.Device,
                BacnetErrorCode.Other);
        }
    }
    private async Task HandleReadRangeAsync(
        IBacnetSender sender, 
        BacnetAddress destination, 
        byte invokeId, 
        BacnetConfirmedServiceRequest.ReadRange request,
        uint clientMaxApdu,
        uint clientMaxSegments,
        bool clientSegmentedResponseAccepted)
    {
        try
        {
            var body = EncodeReadRangeAckBody(request);
            if (body != null)
            {
                await SendConfirmedResponseAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.ReadRange, body, clientMaxApdu, clientMaxSegments, clientSegmentedResponseAccepted);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send ReadRange ACK");
        }
    }

    private byte[]? EncodeReadRangeAckBody(BacnetConfirmedServiceRequest.ReadRange request)
    {
        var obj = _database.GetObject(request.ObjectIdentifier);
        if (obj == null)
        {
            _logger.LogWarning("ReadRange error: Object {Obj} not found.", request.ObjectIdentifier);
            return BacnetMessageBuilder.BuildErrorPayload(0, BacnetConfirmedServiceChoice.ReadRange, BacnetErrorClass.Object, BacnetErrorCode.UnknownObject);
        }

        var prop = obj.GetProperty(request.PropertyIdentifier);
        if (prop == null)
        {
            _logger.LogWarning("ReadRange error: Property {Prop} not found on object {Obj}.", request.PropertyIdentifier, request.ObjectIdentifier);
            return BacnetMessageBuilder.BuildErrorPayload(0, BacnetConfirmedServiceChoice.ReadRange, BacnetErrorClass.Property, BacnetErrorCode.UnknownProperty);
        }

        var val = prop.GetValue();
        if (request.PropertyArrayIndex.HasValue)
        {
            var resVal = ResolveValueWithArrayIndex(val, request.PropertyArrayIndex.Value, out var idxError);
            if (idxError.HasValue)
            {
                return BacnetMessageBuilder.BuildErrorPayload(0, BacnetConfirmedServiceChoice.ReadRange, BacnetErrorClass.Property, (BacnetErrorCode)idxError.Value.ErrorCode);
            }
            val = resVal!.Value;
        }

        if (val.Tag != BacnetApplicationTags.ContextSpecificEncoded || !(val.RawValue is BacnetValue[] || val.RawValue is Array))
        {
            return BacnetMessageBuilder.BuildErrorPayload(0, BacnetConfirmedServiceChoice.ReadRange, BacnetErrorClass.Property, BacnetErrorCode.PropertyIsNotAList);
        }

        BacnetValue[] allItems;
        if (val.RawValue is BacnetValue[] bVals)
        {
            allItems = bVals;
        }
        else
        {
            var arr = (Array)val.RawValue;
            allItems = new BacnetValue[arr.Length];
            for (int i = 0; i < arr.Length; i++)
            {
                // In Log_Buffer, it's actually an array of BacnetLogRecord.
                // Wait, BacnetLogRecord isn't a BacnetValue natively, unless GetValue returns BacnetValue[] ?
                // Let's check LogBufferProperty.GetValue():
                // It returns new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _records.ToArray());
                // So RawValue is BacnetLogRecord[]. We need to convert it to BacnetValue.
                if (arr.GetValue(i) is BacnetLogRecord record)
                {
                    // Convert BacnetLogRecord to BacnetValue. Wait! 
                    // Does BacnetValue support BacnetLogRecord? Yes, if it's encoded.
                    allItems[i] = new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, record);
                }
                else if (arr.GetValue(i) is BacnetValue bv)
                {
                    allItems[i] = bv;
                }
            }
        }

        int totalItems = allItems.Length;
        uint totalRecordCount = 0;
        if (request.PropertyIdentifier == BacnetPropertyIdentifier.LogBuffer)
        {
            var trcProp = obj.GetProperty(BacnetPropertyIdentifier.TotalRecordCount);
            if (trcProp != null && trcProp.GetValue().RawValue is uint trc)
                totalRecordCount = trc;
        }

        if (request.RangeType == BacnetConfirmedServiceRequest.ReadRange.RangeChoice.ByPosition &&
            request.ReferenceUnsigned == 0)
        {
            return BacnetMessageBuilder.BuildErrorPayload(0, BacnetConfirmedServiceChoice.ReadRange, BacnetErrorClass.Services, BacnetErrorCode.InvalidParameterDataType);
        }

        var selection = ReadRangeResolver.Select(
            request,
            allItems,
            totalRecordCount,
            request.PropertyIdentifier == BacnetPropertyIdentifier.LogBuffer);

        var resultItems = new BacnetValue[selection.Count];
        if (selection.Count > 0)
            Array.Copy(allItems, selection.StartIndex, resultItems, 0, selection.Count);

        var ack = new BacnetConfirmedServiceAck.ReadRange(
            request.ObjectIdentifier,
            request.PropertyIdentifier,
            selection.ResultFlags,
            (uint)selection.Count,
            resultItems,
            request.PropertyArrayIndex,
            selection.FirstSequenceNumber);

        return BacnetMessageBuilder.BuildReadRangeAckBody(ack);
    }
}
