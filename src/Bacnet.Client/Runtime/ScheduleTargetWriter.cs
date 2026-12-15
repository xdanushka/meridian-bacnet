using System;
using System.Linq;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Client.Database;
using Microsoft.Extensions.Logging;

namespace Bacnet.Client.Runtime;

/// <summary>
/// Writes schedule values to local database objects or remote devices via WriteProperty.
/// </summary>
public sealed class ScheduleTargetWriter : IScheduleTargetWriter
{
    private readonly ILogger<ScheduleTargetWriter> _logger;
    private readonly BacnetObjectDatabase _database;
    private readonly BacnetObjectId _localDeviceId;
    private readonly ClientTransactionHandler _transactionHandler;

    public ScheduleTargetWriter(
        ILogger<ScheduleTargetWriter> logger,
        BacnetObjectDatabase database,
        BacnetObjectId localDeviceId,
        ClientTransactionHandler transactionHandler)
    {
        _logger = logger;
        _database = database;
        _localDeviceId = localDeviceId;
        _transactionHandler = transactionHandler;
    }

    public void WriteToTargets(
        BacnetDeviceObjectPropertyReference[] targets,
        BacnetValue value,
        uint priority)
    {
        if (targets == null || targets.Length == 0)
            return;

        foreach (var target in targets)
        {
            if (IsLocalTarget(target))
            {
                WriteLocal(target, value, priority);
            }
            else
            {
                var capturedTarget = target;
                var capturedValue = value;
                _ = Task.Run(() => WriteRemoteAsync(capturedTarget, capturedValue, priority));
            }
        }
    }

    private bool IsLocalTarget(BacnetDeviceObjectPropertyReference target) =>
        !target.DeviceIdentifier.HasValue || target.DeviceIdentifier.Value == _localDeviceId;

    private void WriteLocal(BacnetDeviceObjectPropertyReference target, BacnetValue value, uint priority)
    {
        try
        {
            var targetObj = _database.GetObject(target.ObjectIdentifier);
            if (targetObj == null)
            {
                _logger.LogWarning(
                    "Schedule local target object {Object} not found on device {Device}.",
                    target.ObjectIdentifier,
                    _localDeviceId);
                return;
            }

            if (target.PropertyArrayIndex.HasValue)
            {
                targetObj.WritePropertyAtIndex(
                    target.PropertyIdentifier,
                    target.PropertyArrayIndex.Value,
                    value,
                    priority);
            }
            else
            {
                targetObj.WriteProperty(target.PropertyIdentifier, value, priority);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Schedule failed to write local target {Target} on device {Device}.",
                target,
                _localDeviceId);
        }
    }

    private async Task WriteRemoteAsync(
        BacnetDeviceObjectPropertyReference target,
        BacnetValue value,
        uint priority)
    {
        try
        {
            var remoteDevice = ResolveRemoteDevice(target.DeviceIdentifier!.Value);
            if (remoteDevice == null)
            {
                _logger.LogWarning(
                    "Schedule remote target device {Device} is not bound on device {LocalDevice}.",
                    target.DeviceIdentifier.Value,
                    _localDeviceId);
                return;
            }

            BacnetPriority? bacnetPriority = priority is >= 1 and <= 16
                ? (BacnetPriority)priority
                : null;

            var response = await _transactionHandler.WritePropertyAsync(
                remoteDevice,
                target.ObjectIdentifier,
                target.PropertyIdentifier,
                value,
                target.PropertyArrayIndex,
                bacnetPriority).ConfigureAwait(false);
            if (!response.IsOk)
            {
                _logger.LogWarning(
                    "Schedule failed to write remote target {Target} from device {Device}: {Reason}",
                    target,
                    _localDeviceId,
                    response);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Schedule failed to write remote target {Target} from device {Device}.",
                target,
                _localDeviceId);
        }
    }

    private BacnetDevice? ResolveRemoteDevice(BacnetObjectId deviceId)
    {
        var localDevice = _database.GetObject(_localDeviceId) as DeviceObject;
        if (localDevice == null)
            return null;

        var bindingVal = localDevice.GetPropertyValue(BacnetPropertyIdentifier.DeviceAddressBinding);
        if (bindingVal == null || bindingVal.Value.RawValue is not BacnetAddressBinding[] bindings)
            return null;

        var match = bindings.FirstOrDefault(b => b.DeviceIdentifier == deviceId);
        if (match == default)
            return null;

        return new BacnetDevice(deviceId.Instance, match.DeviceAddress);
    }
}
