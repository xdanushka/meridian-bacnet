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
    private void HandleUnconfirmedRequest(IBacnetSender sender, BacnetAddress source, ReadOnlyMemory<byte> apdu)
    {
        if (BacnetMessageBuilder.TryDecodeWhoIs(apdu, out var request) && request != null)
        {
            bool match = !request.LowLimit.HasValue || 
                         (request.LowLimit.Value <= _deviceId.Instance && _deviceId.Instance <= request.HighLimit.Value);

            if (match)
            {
                var dcc = GetDccBehaviour();
                if (dcc != null && !dcc.CanReplyIAm)
                    return;

                _logger.LogInformation("Who-Is request received matching Device Instance: {Id}. Replying with I-Am...", _deviceId.Instance);
                _ = SendIAmAsync(sender, source);
            }
        }
        else if (BacnetMessageBuilder.TryDecodeWhoHas(apdu, out var whoHas) && whoHas != null)
        {
            var dcc = GetDccBehaviour();
            if (dcc != null && !dcc.CanReplyIHave)
                return;

            HandleWhoHas(sender, source, whoHas);
        }
        else if (BacnetMessageBuilder.TryDecodeTimeSynchronization(apdu, out var timeSyncReq) && timeSyncReq != null)
        {
            var dcc = GetDccBehaviour();
            if (dcc != null && !dcc.CanRespondToUnconfirmed)
                return;
            _logger.LogInformation("Received TimeSynchronization request. Syncing device clock to: {Time}", timeSyncReq.Time);
            var deviceObj = _database.GetObject(_deviceId) as DeviceObject;
            if (deviceObj != null)
            {
                var date = timeSyncReq.Time.Date;
                var time = timeSyncReq.Time.Time;
                try
                {
                    int year = date.Year + 1900;
                    var dt = new DateTime(year, date.Month, date.Day, time.Hour, time.Minute, time.Second, time.Hundredths * 10);
                    deviceObj.SynchronizeTime(dt, isUtc: false);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to apply TimeSynchronization");
                }
            }
        }
        else if (BacnetMessageBuilder.TryDecodeUtcTimeSynchronization(apdu, out var utcTimeSyncReq) && utcTimeSyncReq != null)
        {
            var dcc = GetDccBehaviour();
            if (dcc != null && !dcc.CanRespondToUnconfirmed)
                return;
            _logger.LogInformation("Received UTCTimeSynchronization request. Syncing device clock to UTC: {Time}", utcTimeSyncReq.Time);
            var deviceObj = _database.GetObject(_deviceId) as DeviceObject;
            if (deviceObj != null)
            {
                var date = utcTimeSyncReq.Time.Date;
                var time = utcTimeSyncReq.Time.Time;
                try
                {
                    int year = date.Year + 1900;
                    var dt = new DateTime(year, date.Month, date.Day, time.Hour, time.Minute, time.Second, time.Hundredths * 10, DateTimeKind.Utc);
                    deviceObj.SynchronizeTime(dt, isUtc: true);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to apply UTCTimeSynchronization");
                }
            }
        }
        else if (BacnetMessageBuilder.TryDecodeIAm(apdu, out var iAmReq) && iAmReq != null)
        {
            var dcc = GetDccBehaviour();
            if (dcc != null && !dcc.CanRespondToUnconfirmed)
                return;
            _logger.LogInformation("Received I-Am from Device: {DeviceId} at address: {Address}", iAmReq.IAmDeviceIdentifier, source);
            var deviceObj = _database.GetObject(_deviceId) as DeviceObject;
            if (deviceObj != null)
            {
                deviceObj.AddOrUpdateAddressBinding(iAmReq.IAmDeviceIdentifier, source);
            }
        }
        else if (BacnetMessageBuilder.TryDecodeUnconfirmedTextMessage(apdu, out var textMessage) && textMessage != null)
        {
            var dcc = GetDccBehaviour();
            if (dcc != null && !dcc.CanRespondToUnconfirmed)
                return;

            HandleUnconfirmedTextMessage(textMessage);
        }
        else if (BacnetMessageBuilder.TryDecodeWhoAmI(apdu, out var whoAmI) && whoAmI != null)
        {
            var dcc = GetDccBehaviour();
            if (dcc != null && !dcc.CanRespondToUnconfirmed)
                return;

            HandleWhoAmI(sender, source, whoAmI);
        }
        else if (BacnetMessageBuilder.TryDecodeYouAre(apdu, out var youAre) && youAre != null)
        {
            var dcc = GetDccBehaviour();
            if (dcc != null && !dcc.CanRespondToUnconfirmed)
                return;

            HandleYouAre(youAre);
        }
    }
    private async Task SendIAmAsync(IBacnetSender sender, BacnetAddress destination)
    {
        var (maxApdu, segmentationSupported, _) = GetDeviceCapabilities();
        var payload = BacnetMessageBuilder.BuildIAmPayload(_deviceId, (int)maxApdu, segmentationSupported);
        if (payload != null)
        {
            await sender.SendAsync(destination, payload);
        }
    }

    private async Task SendYouAreAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        BacnetUnconfirmedServiceRequest.WhoAmI whoAmI,
        uint assignedInstance)
    {
        byte[]? mac = destination.MacLength > 0 ? destination.GetMacBytes() : null;
        var payload = BacnetMessageBuilder.BuildYouArePayload(
            new BacnetUnconfirmedServiceRequest.YouAre(
                whoAmI.VendorId,
                whoAmI.ModelName,
                whoAmI.SerialNumber,
                new BacnetObjectId(BacnetObjectType.Device, assignedInstance),
                mac));
        if (payload != null)
        {
            await sender.SendAsync(destination, payload);
        }
    }

    private void HandleWhoHas(IBacnetSender sender, BacnetAddress source, BacnetUnconfirmedServiceRequest.WhoHas request)
    {
        if (request.DeviceInstanceRangeLimits.HasValue)
        {
            var limits = request.DeviceInstanceRangeLimits.Value;
            if (_deviceId.Instance < limits.Low || _deviceId.Instance > limits.High)
            {
                return;
            }
        }

        foreach (var obj in _database.GetAllObjects())
        {
            bool match = request.Object.IsIdentifier
                ? obj.ObjectId.Equals(request.Object.Identifier)
                : string.Equals(
                    obj.GetPropertyValue(BacnetPropertyIdentifier.ObjectName)?.RawValue as string,
                    request.Object.Name,
                    StringComparison.Ordinal);

            if (!match)
            {
                continue;
            }

            var objectName = obj.GetPropertyValue(BacnetPropertyIdentifier.ObjectName)?.RawValue as string ?? string.Empty;
            _logger.LogInformation(
                "Who-Has matched {Obj} '{Name}' on Device {Device}. Replying with I-Have...",
                obj.ObjectId,
                objectName,
                _deviceId.Instance);
            _ = SendIHaveAsync(sender, source, obj.ObjectId, objectName);
        }
    }

    private async Task SendIHaveAsync(IBacnetSender sender, BacnetAddress destination, BacnetObjectId objectId, string objectName)
    {
        var payload = BacnetMessageBuilder.BuildIHavePayload(_deviceId, objectId, objectName);
        if (payload != null)
        {
            await sender.SendAsync(destination, payload);
        }
    }
    private void HandleUnconfirmedTextMessage(BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage request)
    {
        if (GetTextMessageBehaviour() == null)
            return;

        RecordTextMessageFromUnconfirmed(request);
        _logger.LogInformation(
            "Received UnconfirmedTextMessage from {Source}: {Message}",
            request.TextMessageSourceDevice,
            request.Message);
    }

    private WhoAmIBehaviour? GetWhoAmIBehaviour()
    {
        return (_database.GetObject(_deviceId) as DeviceObject)
            ?.GetCapability<WhoAmIBehaviour>();
    }

    private void HandleWhoAmI(
        IBacnetSender sender,
        BacnetAddress source,
        BacnetUnconfirmedServiceRequest.WhoAmI request)
    {
        var behaviour = GetWhoAmIBehaviour();
        if (behaviour == null)
            return;

        behaviour.RecordWhoAmI(request);
        var assignedInstance = behaviour.AssignOrLookup(request, _deviceId.Instance);
        _logger.LogInformation(
            "Received Who-Am-I: Vendor={VendorId}, Model={Model}, Serial={Serial}, Assigned={Assigned}",
            request.VendorId,
            request.ModelName,
            request.SerialNumber,
            assignedInstance);
        _ = SendYouAreAsync(sender, source, request, assignedInstance);
    }

    private void HandleYouAre(BacnetUnconfirmedServiceRequest.YouAre request)
    {
        var behaviour = GetWhoAmIBehaviour();
        if (behaviour == null)
            return;

        behaviour.RecordYouAre(request);
        if (_database.GetObject(_deviceId) is DeviceObject device
            && behaviour.TryApplyYouAre(device, request)
            && behaviour.AppliedDeviceIdentifier is { } assigned
            && _database.TryReplaceObjectId(_deviceId, assigned))
        {
            _logger.LogInformation(
                "You-Are applied: Device instance {Old} -> {New}",
                _deviceId.Instance,
                assigned.Instance);
            _deviceId = assigned;
        }

        _logger.LogInformation(
            "Received You-Are: Vendor={VendorId}, Model={Model}, Serial={Serial}, Device={Device}, MacLength={MacLength}",
            request.VendorId,
            request.ModelName,
            request.SerialNumber,
            request.DeviceIdentifier,
            request.DeviceMacAddress?.Length ?? 0);
    }
}
