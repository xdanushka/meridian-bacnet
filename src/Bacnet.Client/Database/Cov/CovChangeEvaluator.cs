using Bacnet.Core;

namespace Bacnet.Client.Database.Cov;

/// <summary>
/// Determines whether a property change satisfies COV reporting criteria for a subscription.
/// </summary>
public sealed class CovChangeEvaluator
{
    public bool ShouldNotify(
        CovSubscriptionState state,
        BacnetObjectBase obj,
        BacnetPropertyIdentifier changedProperty,
        BacnetValue newValue)
    {
        if (changedProperty == BacnetPropertyIdentifier.StatusFlags)
            return HasStatusFlagsChanged(state, newValue);

        if (MatchesMonitoredProperty(state, changedProperty))
            return HasMonitoredValueChanged(state, obj, newValue);

        return false;
    }

    public void RecordNotificationSent(CovSubscriptionState state, BacnetObjectBase obj)
    {
        var monitored = state.MonitoredProperty;
        var value = obj.GetPropertyValue(monitored);
        if (value.HasValue)
            RecordMonitoredValue(state, obj, value.Value);

        var statusFlags = obj.GetPropertyValue(BacnetPropertyIdentifier.StatusFlags);
        if (statusFlags.HasValue && statusFlags.Value.RawValue is BacnetBitString bs)
            state.LastReportedStatusFlags = bs;
    }

    private static bool MatchesMonitoredProperty(
        CovSubscriptionState state,
        BacnetPropertyIdentifier changedProperty) =>
        changedProperty == state.MonitoredProperty;

    private static bool HasStatusFlagsChanged(CovSubscriptionState state, BacnetValue newValue)
    {
        if (newValue.RawValue is not BacnetBitString currentFlags)
            return true;

        return state.LastReportedStatusFlags == null ||
               state.LastReportedStatusFlags.Value != currentFlags;
    }

    private static bool HasMonitoredValueChanged(
        CovSubscriptionState state,
        BacnetObjectBase obj,
        BacnetValue newValue)
    {
        var criterion = CovReportingRules.GetCriterion(obj, state.MonitoredProperty);

        if (criterion == CovReportingCriterion.AnyChange)
            return !ValuesEqual(state.LastReportedDiscreteValue, newValue.RawValue);

        if (TryReadNumeric(newValue, out float currentVal))
        {
            if (state.LastReportedNumericValue == null)
                return true;

            float increment = CovReportingRules.ResolveIncrement(
                state.Subscription,
                obj,
                state.MonitoredProperty);

            return Math.Abs(currentVal - state.LastReportedNumericValue.Value) >= increment;
        }

        return !ValuesEqual(state.LastReportedDiscreteValue, newValue.RawValue);
    }

    private static void RecordMonitoredValue(
        CovSubscriptionState state,
        BacnetObjectBase obj,
        BacnetValue value)
    {
        if (TryReadNumeric(value, out float numeric))
        {
            state.LastReportedNumericValue = numeric;
            state.LastReportedDiscreteValue = null;
            return;
        }

        state.LastReportedNumericValue = null;
        state.LastReportedDiscreteValue = value.RawValue;
    }

    private static bool TryReadNumeric(BacnetValue value, out float numeric)
    {
        numeric = 0f;
        try
        {
            numeric = Convert.ToSingle(value.RawValue);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool ValuesEqual(object? previous, object? current) =>
        previous == null ? current == null : previous.Equals(current);
}
