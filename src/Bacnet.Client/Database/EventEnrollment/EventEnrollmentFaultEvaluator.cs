using System;
using System.Linq;
using Bacnet.Core;
using Bacnet.Core.Enums;

namespace Bacnet.Client.Database.EventEnrollment;

public static class EventEnrollmentFaultEvaluator
{
    public static BacnetReliability? EvaluateFault(
        BacnetFaultParameter parameters,
        EventEnrollmentMonitoredContext context)
    {
        return parameters switch
        {
            BacnetFaultParameter.NoneFault => null,
            BacnetFaultParameter.FaultOutOfRange foor => EvaluateOutOfRange(context, foor),
            BacnetFaultParameter.FaultCharacterstring fcs => EvaluateCharacterstring(context, fcs),
            BacnetFaultParameter.FaultState fs => EvaluateState(context, fs),
            BacnetFaultParameter.FaultListed listed => EvaluateListed(context, listed),
            BacnetFaultParameter.FaultLifeSafety fls => EvaluateLifeSafety(context, fls),
            BacnetFaultParameter.FaultStatusFlags => EvaluateStatusFlags(context),
            BacnetFaultParameter.FaultExtended => BacnetReliability.UnreliableOther,
            _ => null
        };
    }

    private static BacnetReliability EvaluateOutOfRange(
        EventEnrollmentMonitoredContext context,
        BacnetFaultParameter.FaultOutOfRange parameters)
    {
        if (!EventEnrollmentMonitoredValueReader.TryToDouble(context.MonitoredValue, out var val))
            return BacnetReliability.ConfigurationError;

        var min = Convert.ToDouble(parameters.MinNormalValue.Value);
        var max = Convert.ToDouble(parameters.MaxNormalValue.Value);
        return val < min || val > max
            ? BacnetReliability.OverRange
            : BacnetReliability.NoFaultDetected;
    }

    private static BacnetReliability EvaluateCharacterstring(
        EventEnrollmentMonitoredContext context,
        BacnetFaultParameter.FaultCharacterstring parameters)
    {
        var raw = context.MonitoredValue.RawValue as string ?? string.Empty;
        foreach (var v in parameters.ListOfFaultValues.Span)
        {
            if (string.Equals(v, raw, StringComparison.Ordinal))
                return BacnetReliability.UnreliableOther;
        }

        return BacnetReliability.NoFaultDetected;
    }

    private static BacnetReliability EvaluateState(
        EventEnrollmentMonitoredContext context,
        BacnetFaultParameter.FaultState parameters)
    {
        var raw = context.MonitoredValue.RawValue?.ToString() ?? string.Empty;
        foreach (var v in parameters.ListOfFaultValues.Span)
        {
            if (string.Equals(v.RawUintValue.ToString(), raw, StringComparison.OrdinalIgnoreCase))
                return BacnetReliability.MultiStateFault;
        }

        return BacnetReliability.NoFaultDetected;
    }

    private static BacnetReliability EvaluateListed(
        EventEnrollmentMonitoredContext context,
        BacnetFaultParameter.FaultListed _)
    {
        if (context.MonitoredList is not BacnetObjectId[] list)
            return BacnetReliability.ConfigurationError;

        if (context.MonitoredValue.RawValue is not BacnetObjectId monitoredId)
            return BacnetReliability.NoFaultDetected;

        return list.Contains(monitoredId)
            ? BacnetReliability.NoFaultDetected
            : BacnetReliability.FaultsListed;
    }

    private static BacnetReliability EvaluateLifeSafety(
        EventEnrollmentMonitoredContext context,
        BacnetFaultParameter.FaultLifeSafety parameters)
    {
        if (context.MonitoredValue.RawValue is uint state)
        {
            foreach (var faultState in parameters.ListOfFaultValues.Span)
            {
                if ((uint)faultState == state)
                    return BacnetReliability.UnreliableOther;
            }
        }

        return BacnetReliability.NoFaultDetected;
    }

    private static BacnetReliability EvaluateStatusFlags(EventEnrollmentMonitoredContext context)
    {
        if (context.StatusFlags == null)
            return BacnetReliability.ConfigurationError;

        return context.StatusFlags.Value.HasFlag(BacnetStatusFlags.Fault)
            ? BacnetReliability.UnreliableOther
            : BacnetReliability.NoFaultDetected;
    }
}
