using System;
using System.Linq;
using Bacnet.Core;
using Bacnet.Core.Enums;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Client.Database.EventEnrollment;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.EventEnrollment;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Client.Exceptions;
using Bacnet.Client.Runtime;

namespace Bacnet.Client.Database;

/// <summary>
/// BACnet Event Enrollment object (ASHRAE 135-2020 Clause 12.12).
/// </summary>
public class EventEnrollmentObject : BacnetObjectBase, IPropertyChangeSubscriber, ITickable, IDisposable
{
    private readonly BacnetObjectDatabase _database;
    private readonly IntrinsicReportingBehaviour _reporting = new();
    private readonly EventEnrollmentMonitoredValueReader _valueReader;
    private readonly EventEnrollmentTransitionScheduler _scheduler = new();
    private readonly object _lock = new();

    private BacnetDeviceObjectPropertyReference? _subscribedReference;
    private uint? _lastDiscreteValue;
    private uint? _stableDiscreteValue;
    private DateTime? _discreteStableSinceUtc;

    public EventEnrollmentObject(BacnetObjectId objectId, BacnetObjectDatabase database)
        : base(objectId)
    {
        _database = database;
        _valueReader = new EventEnrollmentMonitoredValueReader(database);

        var defaultRef = new BacnetDeviceObjectPropertyReference(
            new BacnetObjectId(BacnetObjectType.AnalogInput, 1),
            BacnetPropertyIdentifier.PresentValue);

        AddProperty(new ObjectPropertyReferenceProperty(this, defaultRef));

        var defaultParams = new BacnetEventParameter.OutOfRange(0, 15.0f, 30.0f, 1.0f);
        AddProperty(new EventParametersProperty(this, defaultParams));
        AddProperty(new EventTypeProperty(this, EventEnrollmentTypeMapper.ToEventType(defaultParams)));

        AddProperty(new FaultParametersProperty(this, BacnetFaultParameter.NoneFault.Instance));
        AddProperty(new FaultTypeProperty(this, BacnetFaultType.None));

        AddProperty(new EventStateProperty(this));
        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new ReliabilityProperty(this));
        AddProperty(new OutOfServiceProperty(this));

        _reporting.Register(this);
        SetProperty(BacnetPropertyIdentifier.EventDetectionEnable, BacnetValue.FromBoolean(true));
    }

    public BacnetDeviceObjectPropertyReference MonitoredReference =>
        GetProperty<ObjectPropertyReferenceProperty>().Value;

    public void Tick()
    {
        lock (_lock)
        {
            try
            {
                if (_scheduler.TryCommitDue(DateTime.UtcNow, out var committedState))
                {
                    int slot = committedState == BacnetEventState.Normal ? 2 : 0;
                    _reporting.CommitTransition(committedState, slot);
                }

                if (!IsOutOfService())
                    UpdateReliability();

                Evaluate(null);
            }
            catch
            {
            }
        }
    }

    public void OnPropertyChanged(BacnetValue value) => Evaluate(value);

    public void Evaluate(BacnetValue? changedValue)
    {
        lock (_lock)
        {
            try
            {
                if (IsOutOfService())
                    return;

                UpdateReliability();

                if (!_reporting.IsAlgorithmActive())
                    return;

                var eventType = GetProperty<EventTypeProperty>().Value;
                if (eventType == BacnetEventType.None)
                    return;

                var parameters = GetProperty<EventParametersProperty>().Value;
                var currentState = _reporting.CurrentEventState();

                if (!_valueReader.TryRead(
                        MonitoredReference,
                        eventType,
                        parameters,
                        GetProperty<FaultParametersProperty>().Value,
                        _database.EventEnrollmentReferencesLocalOnly,
                        out var context,
                        out _))
                {
                    return;
                }

                TrackDiscreteStability(context, parameters, changedValue);

                var offnormal = EventEnrollmentEventEvaluator.EvaluateOffnormal(
                    eventType,
                    parameters,
                    context,
                    currentState,
                    _stableDiscreteValue,
                    _lastDiscreteValue);

                if (!offnormal.HasValue)
                    return;

                var targetState = offnormal.Value ? BacnetEventState.Offnormal : BacnetEventState.Normal;
                if (targetState == currentState)
                {
                    _scheduler.Clear();
                    return;
                }

                var delay = targetState == BacnetEventState.Normal
                    ? GetNormalDelaySeconds(parameters)
                    : GetOffnormalDelaySeconds(parameters);

                if (delay == 0)
                {
                    int slot = targetState == BacnetEventState.Normal ? 2 : 0;
                    _reporting.CommitTransition(targetState, slot);
                    _scheduler.Clear();
                    return;
                }

                _scheduler.Schedule(targetState, delay, DateTime.UtcNow);
            }
            catch
            {
            }
        }
    }

    public override void WriteProperty(BacnetPropertyIdentifier propertyId, BacnetValue value, uint? priority = null)
    {
        if (propertyId == BacnetPropertyIdentifier.EventType)
        {
            if (value.RawValue is uint u && (BacnetEventType)u == BacnetEventType.ChangeOfReliability)
            {
                throw new BacnetPropertyWriteException(
                    BacnetErrorClass.Property,
                    BacnetErrorCode.WriteAccessDenied,
                    "Event_Type CHANGE_OF_RELIABILITY is not allowed on Event Enrollment objects.");
            }

            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.WriteAccessDenied,
                "Event_Type is read-only and derived from Event_Parameters.");
        }

        if (propertyId == BacnetPropertyIdentifier.FaultType)
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.WriteAccessDenied,
                "Fault_Type is read-only and derived from Fault_Parameters.");
        }

        if (propertyId == BacnetPropertyIdentifier.EventEnable &&
            value.RawValue is BacnetBitString enableBits &&
            !enableBits[0] && !enableBits[1] && !enableBits[2])
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.WriteAccessDenied,
                "Event_Enable must support at least one enabled transition.");
        }

        if (propertyId == BacnetPropertyIdentifier.ObjectPropertyReference &&
            value.RawValue is BacnetDeviceObjectPropertyReference reference &&
            _database.EventEnrollmentReferencesLocalOnly &&
            IsRemoteReference(reference))
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.OptionalFunctionalityNotSupported,
                "Object_Property_Reference is restricted to local objects.");
        }

        base.WriteProperty(propertyId, value, priority);
    }

    protected override void OnPropertyChanged(
        BacnetPropertyIdentifier propertyId,
        BacnetValue? oldValue,
        BacnetValue newValue)
    {
        _reporting.OnPropertyChanged(propertyId, oldValue, newValue);

        if (propertyId == BacnetPropertyIdentifier.EventParameters &&
            newValue.RawValue is BacnetEventParameter parameters)
        {
            SyncEventType(parameters);
            _scheduler.Clear();
            if (parameters is BacnetEventParameter.NoneParameter)
                ResetEventReportingState();
            else
                Evaluate(null);
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.FaultParameters &&
            newValue.RawValue is BacnetFaultParameter faultParameters)
        {
            SyncFaultType(faultParameters);
            UpdateReliability();
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.ObjectPropertyReference)
        {
            ResubscribeMonitoredProperty(oldValue);
            _scheduler.Clear();
            Evaluate(null);
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.EventDetectionEnable &&
            newValue.RawValue is false)
        {
            ResetEventReportingState();
            return;
        }

        if (propertyId is BacnetPropertyIdentifier.ReliabilityEvaluationInhibit
            or BacnetPropertyIdentifier.EventAlgorithmInhibit)
        {
            UpdateReliability();
            Evaluate(null);
        }
    }

    public void Dispose()
    {
        UnsubscribeCurrentReference();
        GC.SuppressFinalize(this);
    }

    internal void SyncEventType(BacnetEventParameter parameters)
    {
        var eventType = EventEnrollmentTypeMapper.ToEventType(parameters);
        GetProperty<EventTypeProperty>().Value = eventType;
        SetProperty(BacnetPropertyIdentifier.EventType, BacnetValue.FromEnumerated((uint)eventType));
    }

    internal void SyncFaultType(BacnetFaultParameter parameters)
    {
        var faultType = EventEnrollmentTypeMapper.ToFaultType(parameters);
        GetProperty<FaultTypeProperty>().Value = faultType;
        SetProperty(BacnetPropertyIdentifier.FaultType, BacnetValue.FromEnumerated((uint)faultType));
    }

    internal void ResetEventReportingState()
    {
        SetProperty(BacnetPropertyIdentifier.EventState, BacnetValue.FromEnumerated((uint)BacnetEventState.Normal));
        GetProperty<StatusFlagsProperty>().SetInAlarmBit(false);

        var ack = GetProperty<AckedTransitionsProperty>();
        ack.SetValue(new BacnetValue(BacnetApplicationTags.BitString,
            BacnetBitString.FromBits(new[] { true, true, true })));

        var timestamps = GetProperty<EventTimeStampsProperty>();
        var unspecifiedDate = new BacnetDate(255, 255, 255, 255);
        var unspecifiedTime = new BacnetTime(255, 255, 255, 255);
        for (int i = 0; i < 3; i++)
            timestamps.Value[i] = new BacnetDateTime(unspecifiedDate, unspecifiedTime);
        SetProperty(BacnetPropertyIdentifier.EventTimeStamps,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, timestamps.Value));

        var messages = GetProperty<EventMessageTextsProperty>();
        for (int i = 0; i < 3; i++)
            messages.SetText(i, string.Empty);
        SetProperty(BacnetPropertyIdentifier.EventMessageTexts, messages.GetValue());

        _scheduler.Clear();
    }

    private void UpdateReliability()
    {
        var eventType = GetProperty<EventTypeProperty>().Value;
        var eventParameters = GetProperty<EventParametersProperty>().Value;
        var faultParameters = GetProperty<FaultParametersProperty>().Value;
        var inhibit = GetProperty<ReliabilityEvaluationInhibitProperty>().Value;

        BacnetReliability? configError = null;
        BacnetReliability? monitoredReliability = null;
        BacnetReliability? faultReliability = null;

        if (_valueReader.TryRead(
                MonitoredReference,
                eventType,
                eventParameters,
                faultParameters,
                _database.EventEnrollmentReferencesLocalOnly,
                out var context,
                out var readConfigError))
        {
            monitoredReliability = context.MonitoredReliability;
            faultReliability = EventEnrollmentFaultEvaluator.EvaluateFault(faultParameters, context);
        }
        else
        {
            configError = readConfigError ?? BacnetReliability.ConfigurationError;
        }

        var reliability = EventEnrollmentReliabilityEvaluator.Compose(
            inhibit,
            configError,
            monitoredReliability,
            faultReliability);

        SetProperty(BacnetPropertyIdentifier.Reliability, BacnetValue.FromEnumerated((uint)reliability));
        GetProperty<StatusFlagsProperty>().SetFaultBit(reliability != BacnetReliability.NoFaultDetected);
    }

    private uint GetOffnormalDelaySeconds(BacnetEventParameter parameters) =>
        parameters switch
        {
            BacnetEventParameter.OutOfRange p => p.TimeDelay,
            BacnetEventParameter.DoubleOutOfRange p => p.TimeDelay,
            BacnetEventParameter.SignedOutOfRange p => p.TimeDelay,
            BacnetEventParameter.UnsignedOutOfRange p => p.TimeDelay,
            BacnetEventParameter.UnsignedRange p => p.TimeDelay,
            BacnetEventParameter.ChangeOfState p => p.TimeDelay,
            BacnetEventParameter.ChangeOfBitstring p => p.TimeDelay,
            BacnetEventParameter.ChangeOfCharacterstring p => p.TimeDelay,
            BacnetEventParameter.ChangeOfDiscreteValue p => p.TimeDelay,
            BacnetEventParameter.CommandFailure p => p.TimeDelay,
            BacnetEventParameter.FloatingLimit p => p.TimeDelay,
            BacnetEventParameter.ChangeOfLifeSafety p => p.TimeDelay,
            BacnetEventParameter.ChangeOfTimer p => p.TimeDelay,
            BacnetEventParameter.ChangeOfValue p => p.TimeDelay,
            _ => 0
        };

    private uint GetNormalDelaySeconds(BacnetEventParameter parameters)
    {
        var normal = _reporting.GetTimeDelayNormal();
        return normal > 0 ? normal : GetOffnormalDelaySeconds(parameters);
    }

    private void TrackDiscreteStability(
        EventEnrollmentMonitoredContext context,
        BacnetEventParameter parameters,
        BacnetValue? changedValue)
    {
        if (parameters is not BacnetEventParameter.ChangeOfDiscreteValue)
            return;

        if (!TryGetUnsigned(context.MonitoredValue, out var current))
            return;

        _lastDiscreteValue = current;

        if (_stableDiscreteValue == current)
            return;

        _stableDiscreteValue = current;
        _discreteStableSinceUtc = DateTime.UtcNow;
    }

    private static bool TryGetUnsigned(BacnetValue value, out uint result)
    {
        result = 0;
        if (value.RawValue == null)
            return false;

        try
        {
            result = Convert.ToUInt32(value.RawValue);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void ResubscribeMonitoredProperty(BacnetValue? oldValue)
    {
        if (oldValue?.RawValue is BacnetDeviceObjectPropertyReference oldRef)
            _database.Subscriptions.Unsubscribe(oldRef.ObjectIdentifier, oldRef.PropertyIdentifier, this);

        var newRef = MonitoredReference;
        _database.Subscriptions.Subscribe(newRef.ObjectIdentifier, newRef.PropertyIdentifier, this);
        _subscribedReference = newRef;
    }

    private void UnsubscribeCurrentReference()
    {
        if (_subscribedReference == null)
            return;

        _database.Subscriptions.Unsubscribe(
            _subscribedReference.Value.ObjectIdentifier,
            _subscribedReference.Value.PropertyIdentifier,
            this);
    }

    private bool IsRemoteReference(BacnetDeviceObjectPropertyReference reference)
    {
        if (!reference.DeviceIdentifier.HasValue)
            return false;

        var localDevice = _database.GetAllObjects().OfType<DeviceObject>().FirstOrDefault()?.ObjectId;
        return localDevice.HasValue && reference.DeviceIdentifier.Value != localDevice.Value;
    }
}
