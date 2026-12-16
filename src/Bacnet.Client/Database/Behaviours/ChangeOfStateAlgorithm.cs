using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.IntrinsicReporting;

namespace Bacnet.Client.Database.Behaviours;

/// <summary>
/// Implements the BACnet Change-Of-State intrinsic reporting algorithm
/// for Binary and Multi-State objects (ASHRAE 135-2020 §13.3.3).
///
/// Binary  → uses AlarmValueProperty  (single BacnetBinaryPV that means "in alarm")
/// Multi-State → uses AlarmValuesProperty (list of uint state numbers that mean "in alarm")
///
/// The Tick() method is called by the ObjectRuntimeScheduler to handle TimeDelay countdowns.
/// </summary>
public class ChangeOfStateAlgorithm
{
    private BacnetObjectBase? _owner;
    private IntrinsicReportingBehaviour? _reporting;
    private readonly bool _isBinary;

    // Pending transition state
    private BacnetEventState? _pendingState;
    private DateTime? _pendingDeadline;

    /// <param name="isBinary">
    ///   true  → register AlarmValueProperty  (for BI, BO, BV)
    ///   false → register AlarmValuesProperty (for MSI, MSO, MSV)
    /// </param>
    public ChangeOfStateAlgorithm(bool isBinary)
    {
        _isBinary = isBinary;
    }

    /// <summary>
    /// Registers the algorithm-specific properties onto the owner object.
    /// Must be called after IntrinsicReportingBehaviour.Register().
    /// </summary>
    public void Register(BacnetObjectBase owner, IntrinsicReportingBehaviour reporting)
    {
        _owner = owner;
        _reporting = reporting;

        if (_isBinary)
            owner.AddPropertyInternal(new AlarmValueProperty(owner, BacnetBinaryPV.Active));
        else
            owner.AddPropertyInternal(new AlarmValuesProperty(owner));
    }

    /// <summary>
    /// Called by the ObjectRuntimeScheduler once per second.
    /// Commits pending transitions that have exceeded their delay.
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
    /// Evaluates a binary Present_Value (BacnetBinaryPV) for ChangeOfState.
    /// Call from the owner's OnPropertyChanged when PresentValue changes on a binary object.
    /// </summary>
    public void EvaluateBinaryPresentValue(BacnetBinaryPV pv)
    {
        if (_owner == null || _reporting == null) return;
        if (!_reporting.IsAlgorithmActive()) return;
        if (!_isBinary) return;

        var alarmValue = _owner.GetProperty<AlarmValueProperty>();
        var currentState = _reporting.CurrentEventState();

        bool isAlarm = alarmValue.IsInAlarm(pv);

        if (isAlarm && currentState == BacnetEventState.Normal)
        {
            SchedulePending(BacnetEventState.Offnormal, _reporting.GetTimeDelay());
        }
        else if (!isAlarm && currentState == BacnetEventState.Offnormal)
        {
            SchedulePending(BacnetEventState.Normal, _reporting.GetTimeDelayNormal());
        }
        else if (_pendingState != null)
        {
            // Cancel if conditions reversed before delay expired
            bool stillViolating = _pendingState == BacnetEventState.Offnormal ? isAlarm : !isAlarm;
            if (!stillViolating) ClearPending();
        }
    }

    /// <summary>
    /// Evaluates a multi-state Present_Value (1-based uint) for ChangeOfState.
    /// Call from the owner's OnPropertyChanged when PresentValue changes on a multi-state object.
    /// </summary>
    public void EvaluateMultiStatePresentValue(uint stateNumber)
    {
        if (_owner == null || _reporting == null) return;
        if (!_reporting.IsAlgorithmActive()) return;
        if (_isBinary) return;

        var alarmValues = _owner.GetProperty<AlarmValuesProperty>();
        var currentState = _reporting.CurrentEventState();

        bool isAlarm = alarmValues.IsInAlarm(stateNumber);

        if (isAlarm && currentState == BacnetEventState.Normal)
        {
            SchedulePending(BacnetEventState.Offnormal, _reporting.GetTimeDelay());
        }
        else if (!isAlarm && currentState == BacnetEventState.Offnormal)
        {
            SchedulePending(BacnetEventState.Normal, _reporting.GetTimeDelayNormal());
        }
        else if (_pendingState != null)
        {
            bool stillViolating = _pendingState == BacnetEventState.Offnormal ? isAlarm : !isAlarm;
            if (!stillViolating) ClearPending();
        }
    }

    private void SchedulePending(BacnetEventState target, uint delaySeconds)
    {
        if (_pendingState == target) return;
        _pendingState = target;
        _pendingDeadline = DateTime.UtcNow.AddSeconds(delaySeconds);
    }

    private void ClearPending()
    {
        _pendingState = null;
        _pendingDeadline = null;
    }
}
