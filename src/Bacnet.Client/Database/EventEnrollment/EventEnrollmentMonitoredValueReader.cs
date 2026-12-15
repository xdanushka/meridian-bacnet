using System;
using System.Linq;
using Bacnet.Core;
using Bacnet.Core.Enums;

namespace Bacnet.Client.Database.EventEnrollment;

public sealed class EventEnrollmentMonitoredValueReader
{
    private readonly BacnetObjectDatabase _database;

    public EventEnrollmentMonitoredValueReader(BacnetObjectDatabase database) => _database = database;

    public bool TryRead(
        BacnetDeviceObjectPropertyReference monitoredReference,
        BacnetEventType eventType,
        BacnetEventParameter eventParameters,
        BacnetFaultParameter? faultParameters,
        bool localOnly,
        out EventEnrollmentMonitoredContext context,
        out BacnetReliability? configurationError)
    {
        context = new EventEnrollmentMonitoredContext();
        configurationError = null;

        if (localOnly && IsRemoteReference(monitoredReference))
        {
            configurationError = BacnetReliability.ConfigurationError;
            return false;
        }

        var monitoredObject = _database.GetObject(monitoredReference.ObjectIdentifier);
        if (monitoredObject == null)
        {
            configurationError = BacnetReliability.CommunicationFailure;
            return false;
        }

        var monitoredProp = monitoredObject.GetProperty(monitoredReference.PropertyIdentifier);
        if (monitoredProp == null)
        {
            configurationError = BacnetReliability.ConfigurationError;
            return false;
        }

        context = context with
        {
            MonitoredValue = monitoredProp.GetValue(),
            MonitoredReliability = ReadReliability(monitoredObject)
        };

        if (TryReadStatusFlags(monitoredObject, out var statusFlags))
            context = context with { StatusFlags = statusFlags };

        if (RequiresPresentValue(eventType))
        {
            var pv = monitoredObject.GetPropertyValue(BacnetPropertyIdentifier.PresentValue);
            if (pv == null)
            {
                configurationError = BacnetReliability.ConfigurationError;
                return false;
            }

            context = context with { PresentValue = pv.Value };
        }

        if (eventParameters is BacnetEventParameter.CommandFailure cf)
            context = context with { FeedbackValue = ReadReferencedValue(cf.FeedbackPropertyReference) };

        if (eventParameters is BacnetEventParameter.FloatingLimit fl)
            context = context with { SetpointValue = ReadNumericReference(fl.SetpointReference) };

        if (eventType == BacnetEventType.BufferReady)
        {
            var total = monitoredObject.GetPropertyValue(BacnetPropertyIdentifier.TotalRecordCount)?.RawValue;
            if (total is uint trc)
                context = context with { TotalRecordCount = trc };
        }

        if (eventParameters is BacnetEventParameter.ChangeOfLifeSafety cls)
            context = context with { ModeValue = ReadReferencedValue(cls.ModePropertyReference) };

        if (faultParameters is BacnetFaultParameter.FaultLifeSafety fls)
            context = context with { ModeValue = ReadReferencedValue(fls.ModePropertyReference) };

        if (faultParameters is BacnetFaultParameter.FaultListed listed)
            context = context with { MonitoredList = ReadReferencedRaw(listed.FaultListReference) };

        if (faultParameters is BacnetFaultParameter.FaultStatusFlags fsf)
        {
            var sfValue = ReadReferencedValue(fsf.StatusFlagsReference);
            if (sfValue?.RawValue is BacnetBitString bs)
                context = context with { StatusFlags = bs.ToFlags<BacnetStatusFlags>() };
        }

        if (RequiresStatusFlags(eventType) && context.StatusFlags == null)
            configurationError = BacnetReliability.ConfigurationError;

        return true;
    }

    private bool IsRemoteReference(BacnetDeviceObjectPropertyReference reference)
    {
        if (!reference.DeviceIdentifier.HasValue)
            return false;

        var localDevice = _database.GetAllObjects().OfType<DeviceObject>().FirstOrDefault()?.ObjectId;
        return localDevice.HasValue && reference.DeviceIdentifier.Value != localDevice.Value;
    }

    private static bool RequiresStatusFlags(BacnetEventType eventType) =>
        eventType is BacnetEventType.ChangeOfBitstring
            or BacnetEventType.ChangeOfCharacterstring
            or BacnetEventType.ChangeOfDiscreteValue
            or BacnetEventType.ChangeOfState
            or BacnetEventType.ChangeOfValue
            or BacnetEventType.CommandFailure
            or BacnetEventType.DoubleOutOfRange
            or BacnetEventType.FloatingLimit
            or BacnetEventType.OutOfRange
            or BacnetEventType.SignedOutOfRange
            or BacnetEventType.UnsignedOutOfRange
            or BacnetEventType.UnsignedRange
            or BacnetEventType.ChangeOfLifeSafety
            or BacnetEventType.ChangeOfTimer;

    private static bool RequiresPresentValue(BacnetEventType eventType) =>
        eventType == BacnetEventType.ChangeOfStatusFlags;

    private static BacnetReliability? ReadReliability(BacnetObjectBase obj)
    {
        var raw = obj.GetPropertyValue(BacnetPropertyIdentifier.Reliability)?.RawValue;
        return raw is uint u ? (BacnetReliability)u : null;
    }

    private static bool TryReadStatusFlags(BacnetObjectBase obj, out BacnetStatusFlags flags)
    {
        flags = default;
        var raw = obj.GetPropertyValue(BacnetPropertyIdentifier.StatusFlags)?.RawValue;
        if (raw is not BacnetBitString bs)
            return false;

        flags = bs.ToFlags<BacnetStatusFlags>();
        return true;
    }

    private BacnetValue? ReadReferencedValue(BacnetDeviceObjectPropertyReference reference)
    {
        var obj = _database.GetObject(reference.ObjectIdentifier);
        return obj?.GetPropertyValue(reference.PropertyIdentifier);
    }

    private double? ReadNumericReference(BacnetDeviceObjectPropertyReference reference)
    {
        var value = ReadReferencedValue(reference);
        if (value == null || !TryToDouble(value.Value, out var d))
            return null;

        return d;
    }

    private object? ReadReferencedRaw(BacnetDeviceObjectPropertyReference reference) =>
        ReadReferencedValue(reference)?.RawValue;

    public static bool TryToDouble(BacnetValue value, out double result)
    {
        result = 0;
        if (value.RawValue == null)
            return false;

        try
        {
            result = Convert.ToDouble(value.RawValue);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
