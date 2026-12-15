using System;
using System.Linq;
using Bacnet.Core;
using Bacnet.Core.Enums;
using Bacnet.Core.Enums;

namespace Bacnet.Client.Database.EventEnrollment;

public static class EventEnrollmentEventEvaluator
{
    /// <summary>
    /// Returns null when the algorithm does not evaluate events (NONE/EXTENDED).
    /// Otherwise returns whether the monitored condition is currently offnormal.
    /// </summary>
    public static bool? EvaluateOffnormal(
        BacnetEventType eventType,
        BacnetEventParameter parameters,
        EventEnrollmentMonitoredContext context,
        BacnetEventState currentState,
        uint? lastDiscreteValue = null,
        uint? currentDiscreteValue = null)
    {
        if (eventType is BacnetEventType.None or BacnetEventType.Extended or BacnetEventType.ChangeOfReliability)
            return null;

        return eventType switch
        {
            BacnetEventType.OutOfRange or BacnetEventType.DoubleOutOfRange
                or BacnetEventType.SignedOutOfRange or BacnetEventType.UnsignedOutOfRange
                when parameters is BacnetEventParameter.OutOfRange or BacnetEventParameter.DoubleOutOfRange
                    or BacnetEventParameter.SignedOutOfRange or BacnetEventParameter.UnsignedOutOfRange =>
                EvaluateRange(context, GetRange(parameters), useDeadband: true, currentState),

            BacnetEventType.UnsignedRange when parameters is BacnetEventParameter.UnsignedRange ur =>
                EvaluateRange(context, ((float)ur.LowLimit, (float)ur.HighLimit, 0), useDeadband: false, currentState),

            BacnetEventType.ChangeOfState when parameters is BacnetEventParameter.ChangeOfState cos =>
                EvaluateChangeOfState(context, cos),

            BacnetEventType.ChangeOfBitstring when parameters is BacnetEventParameter.ChangeOfBitstring cob =>
                EvaluateChangeOfBitstring(context, cob),

            BacnetEventType.ChangeOfCharacterstring when parameters is BacnetEventParameter.ChangeOfCharacterstring coc =>
                EvaluateChangeOfCharacterstring(context, coc),

            BacnetEventType.ChangeOfDiscreteValue =>
                EvaluateChangeOfDiscreteValue(lastDiscreteValue, currentDiscreteValue),

            BacnetEventType.CommandFailure when parameters is BacnetEventParameter.CommandFailure =>
                EvaluateCommandFailure(context),

            BacnetEventType.FloatingLimit when parameters is BacnetEventParameter.FloatingLimit fl =>
                EvaluateFloatingLimit(context, fl, currentState),

            BacnetEventType.BufferReady when parameters is BacnetEventParameter.BufferReady br =>
                EvaluateBufferReady(context, br),

            BacnetEventType.ChangeOfStatusFlags =>
                EvaluateChangeOfStatusFlags(context),

            BacnetEventType.AccessEvent when parameters is BacnetEventParameter.AccessEvent ae =>
                EvaluateAccessEvent(context, ae),

            _ => null
        };
    }

    private static (float Low, float High, float Deadband) GetRange(BacnetEventParameter parameters) =>
        parameters switch
        {
            BacnetEventParameter.OutOfRange p => (p.LowLimit, p.HighLimit, p.Deadband),
            BacnetEventParameter.DoubleOutOfRange p => ((float)p.LowLimit, (float)p.HighLimit, (float)p.Deadband),
            BacnetEventParameter.SignedOutOfRange p => ((float)p.LowLimit, (float)p.HighLimit, (float)p.Deadband),
            BacnetEventParameter.UnsignedOutOfRange p => ((float)p.LowLimit, (float)p.HighLimit, (float)p.Deadband),
            _ => (0, 0, 0)
        };

    public static bool EvaluateRange(
        EventEnrollmentMonitoredContext context,
        (float Low, float High, float Deadband) limits,
        bool useDeadband,
        BacnetEventState currentState)
    {
        if (!EventEnrollmentMonitoredValueReader.TryToDouble(context.MonitoredValue, out var val))
            return false;

        if (currentState == BacnetEventState.Normal)
            return val > limits.High || val < limits.Low;

        if (!useDeadband)
            return val > limits.High || val < limits.Low;

        return !(val >= limits.Low + limits.Deadband && val <= limits.High - limits.Deadband);
    }

    private static bool EvaluateChangeOfState(
        EventEnrollmentMonitoredContext context,
        BacnetEventParameter.ChangeOfState parameters)
    {
        var raw = context.MonitoredValue.RawValue?.ToString() ?? string.Empty;
        foreach (var state in parameters.ListOfValues.Span)
        {
            if (string.Equals(state.RawUintValue.ToString(), raw, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static bool EvaluateChangeOfBitstring(
        EventEnrollmentMonitoredContext context,
        BacnetEventParameter.ChangeOfBitstring parameters)
    {
        if (context.MonitoredValue.RawValue is not BacnetBitString monitored)
            return false;

        foreach (var alarmPattern in parameters.ListOfBitstringValues.Span)
        {
            if (MaskedEquals(monitored, alarmPattern, parameters.Bitmask))
                return true;
        }

        return false;
    }

    private static bool MaskedEquals(BacnetBitString value, BacnetBitString pattern, BacnetBitString mask)
    {
        int bits = Math.Min(Math.Min(value.BitCount, pattern.BitCount), mask.BitCount);
        for (int i = 0; i < bits; i++)
        {
            if (!mask[i])
                continue;

            if (value[i] != pattern[i])
                return false;
        }

        return true;
    }

    private static bool EvaluateChangeOfCharacterstring(
        EventEnrollmentMonitoredContext context,
        BacnetEventParameter.ChangeOfCharacterstring parameters)
    {
        var raw = context.MonitoredValue.RawValue as string ?? string.Empty;
        foreach (var v in parameters.ListOfAlarmValues.Span)
        {
            if (string.Equals(v, raw, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool? EvaluateChangeOfDiscreteValue(uint? lastValue, uint? currentValue)
    {
        if (!lastValue.HasValue || !currentValue.HasValue)
            return false;

        return lastValue.Value != currentValue.Value;
    }

    private static bool EvaluateCommandFailure(EventEnrollmentMonitoredContext context)
    {
        if (context.FeedbackValue == null)
            return false;

        return !ValuesEqual(context.MonitoredValue, context.FeedbackValue.Value);
    }

    private static bool EvaluateFloatingLimit(
        EventEnrollmentMonitoredContext context,
        BacnetEventParameter.FloatingLimit parameters,
        BacnetEventState currentState)
    {
        if (!context.SetpointValue.HasValue ||
            !EventEnrollmentMonitoredValueReader.TryToDouble(context.MonitoredValue, out var val))
            return false;

        var setpoint = context.SetpointValue.Value;
        var low = setpoint - parameters.LowDiffLimit;
        var high = setpoint + parameters.HighDiffLimit;

        return EvaluateRange(context, ((float)low, (float)high, parameters.Deadband), useDeadband: true, currentState);
    }

    private static bool EvaluateBufferReady(
        EventEnrollmentMonitoredContext context,
        BacnetEventParameter.BufferReady parameters)
    {
        if (!context.TotalRecordCount.HasValue || parameters.NotificationThreshold == 0)
            return false;

        var delta = context.TotalRecordCount.Value >= parameters.PreviousNotificationCount
            ? context.TotalRecordCount.Value - parameters.PreviousNotificationCount
            : 0;

        return delta >= parameters.NotificationThreshold;
    }

    private static bool EvaluateChangeOfStatusFlags(EventEnrollmentMonitoredContext context)
    {
        if (context.PresentValue == null || context.StatusFlags == null)
            return false;

        return context.StatusFlags.Value != BacnetStatusFlags.None;
    }

    private static bool EvaluateAccessEvent(
        EventEnrollmentMonitoredContext context,
        BacnetEventParameter.AccessEvent parameters)
    {
        if (context.MonitoredValue.RawValue is not uint accessEventRaw)
            return false;

        var accessEvent = (BacnetAccessEvent)accessEventRaw;
        foreach (var item in parameters.ListOfAccessEvents.Span)
        {
            if (item == accessEvent)
                return true;
        }

        return false;
    }

    private static bool ValuesEqual(BacnetValue left, BacnetValue right) =>
        left.RawValue?.Equals(right.RawValue) == true ||
        string.Equals(left.RawValue?.ToString(), right.RawValue?.ToString(), StringComparison.Ordinal);
}
