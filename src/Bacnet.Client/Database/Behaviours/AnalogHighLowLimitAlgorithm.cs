using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.IntrinsicReporting;

namespace Bacnet.Client.Database.Behaviours;

/// <summary>
/// Implements the BACnet High-Low-Limit intrinsic reporting algorithm
/// for Analog Input, Analog Output, and Analog Value objects (ASHRAE 135-2020 §13.3.2).
///
/// Time delays are tracked using a deadline timestamp instead of per-object timers.
/// The ObjectRuntimeScheduler calls Tick() every second to check if a pending transition
/// has exceeded its required delay and should be committed.
///
/// State machine:
///   Normal → HighLimit  : PV > HighLimit, LimitEnable bit 1=true, after TimeDelay seconds
///   Normal → LowLimit   : PV &lt; LowLimit,  LimitEnable bit 0=true, after TimeDelay seconds
///   HighLimit → Normal  : PV &lt;= HighLimit - Deadband, after TimeDelayNormal seconds
///   LowLimit  → Normal  : PV >= LowLimit  + Deadband, after TimeDelayNormal seconds
/// </summary>
public class AnalogHighLowLimitAlgorithm
{
    private BacnetObjectBase? _owner;
    private IntrinsicReportingBehaviour? _reporting;

    // Pending transition: null = no pending transition
    private BacnetEventState? _pendingState;
    private DateTime? _pendingDeadline;

    /// <summary>
    /// Registers the analog-specific limit properties onto the owner object.
    /// Must be called after IntrinsicReportingBehaviour.Register().
    /// </summary>
    public void Register(BacnetObjectBase owner, IntrinsicReportingBehaviour reporting)
    {
        _owner = owner;
        _reporting = reporting;

        float defaultHigh = owner.GetProperty<MaxPresValueProperty>()?.Value ?? float.MaxValue;
        float defaultLow = owner.GetProperty<MinPresValueProperty>()?.Value ?? float.MinValue;

        owner.AddPropertyInternal(new HighLimitProperty(owner, defaultHigh));
        owner.AddPropertyInternal(new LowLimitProperty(owner, defaultLow));
        owner.AddPropertyInternal(new DeadbandProperty(owner, 0.0f));
        owner.AddPropertyInternal(new LimitEnableProperty(owner));
    }

    /// <summary>
    /// Re-evaluates the current Present_Value after limit or reporting configuration changes.
    /// </summary>
    public void EvaluateCurrentPresentValue()
    {
        if (_owner == null) return;

        var pvProp = _owner.GetProperty(BacnetPropertyIdentifier.PresentValue);
        if (pvProp == null) return;

        var raw = pvProp.GetValue().RawValue;
        float pv = raw is float f ? f : Convert.ToSingle(raw);
        EvaluatePresentValue(pv);
    }

    public static bool ShouldReevaluateOnProperty(BacnetPropertyIdentifier propertyId) =>
        propertyId is BacnetPropertyIdentifier.LimitEnable
            or BacnetPropertyIdentifier.HighLimit
            or BacnetPropertyIdentifier.LowLimit
            or BacnetPropertyIdentifier.Deadband
            or BacnetPropertyIdentifier.EventDetectionEnable
            or BacnetPropertyIdentifier.EventAlgorithmInhibit;

    /// <summary>
    /// Called by the ObjectRuntimeScheduler once per second.
    /// Checks if a pending transition has exceeded its required delay.
    /// </summary>
    public void Tick()
    {
        if (_owner == null || _reporting == null) return;
        if (_pendingState == null || _pendingDeadline == null) return;

        if (DateTime.UtcNow >= _pendingDeadline.Value)
        {
            var targetState = _pendingState.Value;
            int slot = targetState == BacnetEventState.Normal ? 2 : 0;
            _reporting.CommitTransition(targetState, slot);
            ClearPending();
        }
    }

    /// <summary>
    /// Evaluates a new Present_Value against configured limits.
    /// Schedules a pending transition if a threshold crossing is detected.
    /// Called from the owner object's OnPropertyChanged when PresentValue changes.
    /// </summary>
    public void EvaluatePresentValue(float pv)
    {
        if (_owner == null || _reporting == null) return;
        if (!_reporting.IsAlgorithmActive()) return;

        var limitEnable = _owner.GetProperty<LimitEnableProperty>();
        var highLimit   = _owner.GetProperty<HighLimitProperty>();
        var lowLimit    = _owner.GetProperty<LowLimitProperty>();
        var deadband    = _owner.GetProperty<DeadbandProperty>();

        var currentState = _reporting.CurrentEventState();

        // --- High Limit crossing (Normal → HighLimit) ---
        if (limitEnable.HighLimitEnabled
            && pv > highLimit.Value
            && currentState == BacnetEventState.Normal)
        {
            SchedulePending(BacnetEventState.HighLimit, _reporting.GetTimeDelay());
            return;
        }

        // --- Low Limit crossing (Normal → LowLimit) ---
        if (limitEnable.LowLimitEnabled
            && pv < lowLimit.Value
            && currentState == BacnetEventState.Normal)
        {
            SchedulePending(BacnetEventState.LowLimit, _reporting.GetTimeDelay());
            return;
        }

        // --- Recovery from HighLimit → Normal ---
        if (currentState == BacnetEventState.HighLimit
            && pv <= highLimit.Value - deadband.Value)
        {
            SchedulePending(BacnetEventState.Normal, _reporting.GetTimeDelayNormal());
            return;
        }

        // --- Recovery from LowLimit → Normal ---
        if (currentState == BacnetEventState.LowLimit
            && pv >= lowLimit.Value + deadband.Value)
        {
            SchedulePending(BacnetEventState.Normal, _reporting.GetTimeDelayNormal());
            return;
        }

        // --- Value returned to safe zone mid-delay: cancel pending transition ---
        // (e.g. high limit spike that recovered before TimeDelay expired)
        if (_pendingState != null)
        {
            bool stillViolating = false;

            if (_pendingState == BacnetEventState.HighLimit && limitEnable.HighLimitEnabled)
                stillViolating = pv > highLimit.Value;
            else if (_pendingState == BacnetEventState.LowLimit && limitEnable.LowLimitEnabled)
                stillViolating = pv < lowLimit.Value;
            else if (_pendingState == BacnetEventState.Normal)
            {
                if (currentState == BacnetEventState.HighLimit)
                    stillViolating = pv <= highLimit.Value - deadband.Value;
                else if (currentState == BacnetEventState.LowLimit)
                    stillViolating = pv >= lowLimit.Value + deadband.Value;
            }

            if (!stillViolating)
            {
                ClearPending();
            }
        }
    }

    private void SchedulePending(BacnetEventState target, uint delaySeconds)
    {
        // If already pending the same target, don't reset the timer
        if (_pendingState == target) return;

        if (delaySeconds == 0)
        {
            int slot = target == BacnetEventState.Normal ? 2 : 0;
            _reporting!.CommitTransition(target, slot);
            ClearPending();
            return;
        }

        _pendingState = target;
        _pendingDeadline = DateTime.UtcNow.AddSeconds(delaySeconds);
    }

    private void ClearPending()
    {
        _pendingState = null;
        _pendingDeadline = null;
    }
}
