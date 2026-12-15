using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Client.Database.Properties.EventEnrollment;

namespace Bacnet.Client.Database.Behaviours;

/// <summary>
/// Composable behaviour that adds all shared Intrinsic Reporting properties
/// and cascade logic to any BACnet object type.
///
/// Usage pattern (in each object's constructor):
///   _reporting = new IntrinsicReportingBehaviour();
///   _reporting.Register(this);
///
/// Then in OnPropertyChanged:
///   _reporting.OnPropertyChanged(propertyId, oldValue, newValue);
///
/// SOLID rationale:
///   - Single Responsibility: this class owns only reporting logic; object classes own domain properties.
///   - Open/Closed: new object types plug in without modifying this class.
///   - Dependency Inversion: communicates with BacnetObjectBase via its public API only.
/// </summary>
public class IntrinsicReportingBehaviour
{
    private BacnetObjectBase? _owner;

    // Cached property references set during Register()
    private EventStateProperty? _eventState;
    private StatusFlagsProperty? _statusFlags;
    private AckedTransitionsProperty? _ackedTransitions;
    private EventTimeStampsProperty? _eventTimeStamps;
    private EventMessageTextsProperty? _eventMessageTexts;
    private EventMessageTextsConfigProperty? _eventMessageTextsConfig;

    /// <summary>
    /// Registers all shared intrinsic reporting properties onto the owner object.
    /// Must be called once from the owner object's constructor.
    /// </summary>
    public void Register(BacnetObjectBase owner)
    {
        _owner = owner;

        // Shared event properties
        owner.AddPropertyInternal(new EventDetectionEnableProperty(owner, false));
        owner.AddPropertyInternal(new NotificationClassRefProperty(owner, 1));
        owner.AddPropertyInternal(new TimeDelayProperty(owner, 0));
        owner.AddPropertyInternal(new TimeDelayNormalProperty(owner, 0));
        owner.AddPropertyInternal(new EventEnableProperty(owner));
        owner.AddPropertyInternal(new AckedTransitionsProperty(owner));
        owner.AddPropertyInternal(new NotifyTypeProperty(owner, BacnetNotifyType.Alarm));
        owner.AddPropertyInternal(new EventTimeStampsProperty(owner));
        owner.AddPropertyInternal(new EventMessageTextsProperty(owner));
        owner.AddPropertyInternal(new EventMessageTextsConfigProperty(owner));
        owner.AddPropertyInternal(new EventAlgorithmInhibitProperty(owner, false));
        owner.AddPropertyInternal(new EventAlgorithmInhibitRefProperty(owner));
        owner.AddPropertyInternal(new ReliabilityEvaluationInhibitProperty(owner, false));

        // Cache typed references for fast access
        _eventState             = owner.GetProperty<EventStateProperty>();
        _statusFlags            = owner.GetProperty<StatusFlagsProperty>();
        _ackedTransitions       = owner.GetProperty<AckedTransitionsProperty>();
        _eventTimeStamps        = owner.GetProperty<EventTimeStampsProperty>();
        _eventMessageTexts      = owner.GetProperty<EventMessageTextsProperty>();
        _eventMessageTextsConfig = owner.GetProperty<EventMessageTextsConfigProperty>();
    }

    /// <summary>
    /// Called from the owner object's OnPropertyChanged override.
    /// Handles cascade logic for Reliability -> StatusFlags.Fault
    /// and ReliabilityEvaluationInhibit -> forces NoFaultDetected.
    /// </summary>
    public void OnPropertyChanged(
        BacnetPropertyIdentifier propertyId,
        BacnetValue? oldValue,
        BacnetValue newValue)
    {
        if (_owner == null) return;

        if (propertyId == BacnetPropertyIdentifier.ReliabilityEvaluationInhibit)
        {
            // If inhibit is now ON, clear the fault bit — reliability is "forced normal"
            var inhibit = _owner.GetProperty<ReliabilityEvaluationInhibitProperty>();
            if (inhibit.Value)
            {
                _statusFlags?.SetFaultBit(false);
            }
        }
    }

    /// <summary>
    /// Commits an event state transition. Updates EventState, StatusFlags.InAlarm,
    /// EventTimeStamps, EventMessageTexts, and AckedTransitions.
    ///
    /// transitionSlot: 0=OffNormal/HighLimit/LowLimit, 1=Fault, 2=Normal
    /// </summary>
    public void CommitTransition(BacnetEventState targetState, int transitionSlot)
    {
        if (_owner == null || _eventState == null) return;

        var prevState = (BacnetEventState)(_eventState.GetValue().RawValue is uint u ? u : 0);
        if (prevState == targetState) return;

        // Update EventState
        _owner.SetProperty(
            BacnetPropertyIdentifier.EventState,
            BacnetValue.FromEnumerated((uint)targetState));

        // Update StatusFlags.InAlarm
        _statusFlags?.SetInAlarmBit(targetState != BacnetEventState.Normal);

        // Stamp timestamp for this slot
        StampTimestamp(transitionSlot);

        // Write message text from config template
        WriteMessageText(transitionSlot);

        // Mark this transition unacknowledged (operator must ack it)
        _ackedTransitions?.SetUnacknowledged(transitionSlot);
    }

    /// <summary>Returns true if EventDetectionEnable is TRUE and EventAlgorithmInhibit is FALSE.</summary>
    public bool IsAlgorithmActive()
    {
        if (_owner == null) return false;

        var detectionEnable = _owner.GetProperty<EventDetectionEnableProperty>();
        if (!detectionEnable.Value) return false;

        var inhibit = _owner.GetProperty<EventAlgorithmInhibitProperty>();
        if (inhibit.Value) return false;

        return true;
    }

    /// <summary>Gets the current EventState value.</summary>
    public BacnetEventState CurrentEventState()
    {
        if (_eventState == null) return BacnetEventState.Normal;
        var raw = _eventState.GetValue().RawValue;
        return raw is uint u ? (BacnetEventState)u : BacnetEventState.Normal;
    }

    /// <summary>Gets the TimeDelay in seconds (for OffNormal/Fault transitions).</summary>
    public uint GetTimeDelay()
    {
        var prop = _owner?.GetProperty<TimeDelayProperty>();
        return prop?.Seconds ?? 0;
    }

    /// <summary>Gets the TimeDelayNormal in seconds (for Normal transitions).</summary>
    public uint GetTimeDelayNormal()
    {
        var prop = _owner?.GetProperty<TimeDelayNormalProperty>();
        return prop?.Seconds ?? 0;
    }

    private void StampTimestamp(int slot)
    {
        if (_eventTimeStamps == null) return;
        var now = DateTime.Now;
        _eventTimeStamps.Value[slot] = new BacnetDateTime(
            BacnetDate.FromDateTime(now),
            new BacnetTime((byte)now.Hour, (byte)now.Minute, (byte)now.Second, (byte)(now.Millisecond / 10)));
        _owner?.SetProperty(
            BacnetPropertyIdentifier.EventTimeStamps,
            _eventTimeStamps.GetValue());
    }

    private void WriteMessageText(int slot)
    {
        if (_eventMessageTexts == null || _eventMessageTextsConfig == null || _owner == null) return;
        var name = _owner.GetPropertyValue(BacnetPropertyIdentifier.ObjectName)?.RawValue as string ?? string.Empty;
        var text = _eventMessageTextsConfig.FormatMessage(slot, name);
        _eventMessageTexts.SetText(slot, text);
        _owner.SetProperty(
            BacnetPropertyIdentifier.EventMessageTexts,
            _eventMessageTexts.GetValue());
    }
}
