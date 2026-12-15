using System;
using System.Linq;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Client.Database.Scheduling;
using Bacnet.Client.Exceptions;
using Bacnet.Client.Runtime;
using Bacnet.Core;
using Bacnet.Core.Enums;

namespace Bacnet.Client.Database;

/// <summary>
/// Implements the standard BACnet Schedule Object (Clause 12.24).
/// </summary>
public class ScheduleObject : BacnetObjectBase, IPeriodicRuntimeParticipant
{
    private readonly BacnetObjectDatabase _database;
    private readonly object _lock = new();
    private DateTime? _nextDueUtc;

    public ScheduleObject(BacnetObjectId objectId, BacnetObjectDatabase database)
        : base(objectId)
    {
        _database = database;

        AddProperty(new SchedulePresentValueProperty(this, new BacnetValue(BacnetApplicationTags.Null, null)));
        AddProperty(new EffectivePeriodProperty(this));
        AddProperty(new WeeklyScheduleProperty(this));
        AddProperty(new ExceptionScheduleProperty(this));
        AddProperty(new ScheduleDefaultProperty(this));
        AddProperty(new ListOfObjectPropertyReferencesProperty(this));
        AddProperty(new PriorityForWritingProperty(this));
        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new ReliabilityProperty(this));
        AddProperty(new OutOfServiceProperty(this));
        AddProperty(new ReliabilityEvaluationInhibitProperty(this, false));

        UpdateStatusFlags();
        EvaluateReliability();
    }

    BacnetObjectId IPeriodicRuntimeParticipant.ObjectId => ObjectId;

    public bool IsRuntimeActive => !IsOutOfService();

    public bool EvaluateEveryTick => true;

    public DateTime? NextDueUtc
    {
        get
        {
            lock (_lock)
            {
                return _nextDueUtc;
            }
        }
    }

    public BacnetValue PresentValue
    {
        get => GetPropertyValue(BacnetPropertyIdentifier.PresentValue) ?? new BacnetValue(BacnetApplicationTags.Null, null);
        set => SetProperty(BacnetPropertyIdentifier.PresentValue, value);
    }

    public void Evaluate(DateTime deviceNow)
    {
        lock (_lock)
        {
            try
            {
                if (!IsRuntimeActive)
                {
                    _nextDueUtc = null;
                    return;
                }

                var evaluatedValue = EvaluatePresentValue(deviceNow);
                var currentValue = PresentValue;
                if (!currentValue.Equals(evaluatedValue))
                {
                    PresentValue = evaluatedValue;
                    WriteToTargets(evaluatedValue);
                }

                UpdateNextDueUtc(deviceNow);
            }
            catch (Exception)
            {
                // Suppress evaluation exceptions to prevent crashing the simulator
            }
        }
    }

    public void ForceReevaluate(DateTime deviceNow)
    {
        lock (_lock)
        {
            if (!IsRuntimeActive)
                return;

            var evaluatedValue = EvaluatePresentValue(deviceNow);
            PresentValue = evaluatedValue;
            WriteToTargets(evaluatedValue);
            UpdateNextDueUtc(deviceNow);
        }
    }

    private void UpdateNextDueUtc(DateTime deviceNow)
    {
        var nextLocal = SchedulePresentValueEvaluator.ComputeNextTransitionUtc(
            deviceNow,
            GetProperty<EffectivePeriodProperty>().Value,
            GetProperty<WeeklyScheduleProperty>().Value,
            GetProperty<ExceptionScheduleProperty>().Value,
            ResolveCalendarEntries);

        _nextDueUtc = nextLocal.HasValue
            ? DateTime.SpecifyKind(nextLocal.Value, DateTimeKind.Local).ToUniversalTime()
            : null;
    }

    public override void WriteProperty(BacnetPropertyIdentifier propertyId, BacnetValue value, uint? priority = null)
    {
        ValidateSchedulePropertyWrite(propertyId, value);
        base.WriteProperty(propertyId, value, priority);
    }

    public override void WritePropertyAtIndex(
        BacnetPropertyIdentifier propertyId,
        uint arrayIndex,
        BacnetValue value,
        uint? priority = null)
    {
        if (propertyId == BacnetPropertyIdentifier.WeeklySchedule)
        {
            WriteWeeklyScheduleAtIndex(arrayIndex, value);
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.ExceptionSchedule)
        {
            WriteExceptionScheduleAtIndex(arrayIndex, value);
            return;
        }

        throw new BacnetPropertyWriteException(
            BacnetErrorClass.Property,
            BacnetErrorCode.PropertyIsNotAnArray,
            $"Property {propertyId} does not support indexed writes.");
    }

    protected override void OnPropertyChanged(
        BacnetPropertyIdentifier propertyId,
        BacnetValue? oldValue,
        BacnetValue newValue)
    {
        if (propertyId == BacnetPropertyIdentifier.OutOfService)
        {
            UpdateStatusFlags();
            if (newValue.RawValue is bool oos && !oos)
            {
                var now = GetDeviceNow();
                ForceReevaluate(now);
            }
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.PresentValue && IsOutOfService())
        {
            WriteToTargets(newValue);
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.Reliability ||
            propertyId == BacnetPropertyIdentifier.ReliabilityEvaluationInhibit)
        {
            if (propertyId == BacnetPropertyIdentifier.ReliabilityEvaluationInhibit)
                EvaluateReliability();
            UpdateStatusFlags();
            return;
        }

        if (IsScheduleAffectingProperty(propertyId))
        {
            EvaluateReliability();
            UpdateStatusFlags();

            if (IsRuntimeActive)
            {
                ForceReevaluate(GetDeviceNow());
            }
        }
    }

    public void Cleanup()
    {
    }

    private BacnetValue EvaluatePresentValue(DateTime deviceNow) =>
        SchedulePresentValueEvaluator.Evaluate(
            deviceNow,
            GetProperty<EffectivePeriodProperty>().Value,
            GetProperty<WeeklyScheduleProperty>().Value,
            GetProperty<ExceptionScheduleProperty>().Value,
            GetProperty<ScheduleDefaultProperty>().Value,
            ResolveCalendarEntries);

    private BacnetCalendarEntry[]? ResolveCalendarEntries(BacnetObjectId calendarId)
    {
        var calObj = _database.GetObject(calendarId);
        if (calObj == null)
            return null;

        var dateListVal = calObj.GetPropertyValue(BacnetPropertyIdentifier.DateList);
        if (dateListVal.HasValue && dateListVal.Value.RawValue is BacnetCalendarEntry[] dateList)
            return dateList;

        return null;
    }

    private void ValidateSchedulePropertyWrite(BacnetPropertyIdentifier propertyId, BacnetValue value)
    {
        if (propertyId == BacnetPropertyIdentifier.WeeklySchedule &&
            value.RawValue is BacnetDailySchedule[] weekly)
        {
            ScheduleValidation.ValidateWeeklySchedule(weekly);
            ValidateScheduleDatatypes(weekly, null, null);
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.ExceptionSchedule &&
            value.RawValue is BacnetSpecialEvent[] events)
        {
            ScheduleValidation.ValidateExceptionSchedule(events);
            ValidateScheduleDatatypes(null, events, null);
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.ScheduleDefault)
        {
            ValidateScheduleDatatypes(null, null, value);
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.ListOfObjectPropertyReferences &&
            value.RawValue is BacnetDeviceObjectPropertyReference[] refs)
        {
            ValidateListOfObjectPropertyReferences(refs);
        }
    }

    private void ValidateListOfObjectPropertyReferences(BacnetDeviceObjectPropertyReference[] refs)
    {
        if (!_database.ScheduleReferencesLocalOnly)
            return;

        var localDevice = _database.GetAllObjects().OfType<DeviceObject>().FirstOrDefault()?.ObjectId;
        foreach (var reference in refs)
        {
            if (!reference.DeviceIdentifier.HasValue)
                continue;

            if (!localDevice.HasValue || reference.DeviceIdentifier.Value != localDevice.Value)
            {
                throw new BacnetPropertyWriteException(
                    BacnetErrorClass.Property,
                    BacnetErrorCode.OptionalFunctionalityNotSupported,
                    "Remote device references are not supported in local-only mode.");
            }
        }
    }

    private void ValidateScheduleDatatypes(
        BacnetDailySchedule[]? weekly,
        BacnetSpecialEvent[]? exceptions,
        BacnetValue? scheduleDefault)
    {
        var weeklyData = weekly ?? GetProperty<WeeklyScheduleProperty>().Value;
        var exceptionData = exceptions ?? GetProperty<ExceptionScheduleProperty>().Value;
        var defaultValue = scheduleDefault ?? GetProperty<ScheduleDefaultProperty>().Value;

        var referenceTag = ScheduleValidation.InferScheduleValueTag(weeklyData, exceptionData, defaultValue);
        if (!referenceTag.HasValue)
            return;

        if (weekly != null)
        {
            foreach (var day in weekly)
            {
                foreach (var tv in day.DaySchedule)
                    ScheduleValidation.ValidateScheduleValueTag(referenceTag.Value, tv.Value);
            }
        }

        if (exceptions != null)
        {
            foreach (var ev in exceptions)
            {
                foreach (var tv in ev.TimeValues)
                    ScheduleValidation.ValidateScheduleValueTag(referenceTag.Value, tv.Value);
            }
        }

        if (scheduleDefault.HasValue)
            ScheduleValidation.ValidateScheduleValueTag(referenceTag.Value, scheduleDefault.Value);
    }

    private void WriteWeeklyScheduleAtIndex(uint arrayIndex, BacnetValue value)
    {
        if (arrayIndex == 0)
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.WriteAccessDenied,
                "Weekly_Schedule array size is fixed at 7.");

        if (arrayIndex < 1 || arrayIndex > 7)
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.InvalidArrayIndex,
                "Weekly_Schedule index must be 1..7.");

        if (value.RawValue is not BacnetDailySchedule daily)
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.InvalidDataType,
                "Weekly_Schedule element must be a DailySchedule.");

        ScheduleValidation.ValidateTimeValueList(daily.DaySchedule);
        ValidateScheduleDatatypes(new[] { daily }, null, null);

        var weekly = GetProperty<WeeklyScheduleProperty>().Value.ToArray();
        weekly[(int)arrayIndex - 1] = daily;
        SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));
    }

    private void WriteExceptionScheduleAtIndex(uint arrayIndex, BacnetValue value)
    {
        var events = GetProperty<ExceptionScheduleProperty>().Value.ToArray();

        if (arrayIndex == 0)
        {
            if (value.Tag != BacnetApplicationTags.UnsignedInt || value.RawValue is not uint newSize)
                throw new BacnetPropertyWriteException(
                    BacnetErrorClass.Property,
                    BacnetErrorCode.InvalidDataType,
                    "Exception_Schedule[0] must be an Unsigned integer.");

            if (newSize < events.Length)
                throw new BacnetPropertyWriteException(
                    BacnetErrorClass.Property,
                    BacnetErrorCode.ValueOutOfRange,
                    "Exception_Schedule array cannot be shrunk via index 0.");

            if (newSize == events.Length)
                return;

            var resized = new BacnetSpecialEvent[newSize];
            Array.Copy(events, resized, events.Length);
            for (int i = events.Length; i < newSize; i++)
            {
                resized[i] = new BacnetSpecialEvent(null, null, Array.Empty<BacnetTimeValue>(), 16);
            }

            SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, resized));
            return;
        }

        if (value.RawValue is not BacnetSpecialEvent specialEvent)
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.InvalidDataType,
                "Exception_Schedule element must be a BACnetSpecialEvent.");

        ScheduleValidation.ValidateTimeValueList(specialEvent.TimeValues);
        ValidateScheduleDatatypes(null, new[] { specialEvent }, null);

        if (arrayIndex > events.Length)
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.InvalidArrayIndex,
                "Exception_Schedule index exceeds array length.");

        events[(int)arrayIndex - 1] = specialEvent;
        SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, events));
    }

    private void EvaluateReliability()
    {
        if (IsReliabilityEvaluationInhibited())
        {
            SetProperty(BacnetPropertyIdentifier.Reliability,
                BacnetValue.FromEnumerated((uint)BacnetReliability.NoFaultDetected));
            return;
        }

        var weekly = GetProperty<WeeklyScheduleProperty>().Value;
        var exceptions = GetProperty<ExceptionScheduleProperty>().Value;
        var defaultValue = GetProperty<ScheduleDefaultProperty>().Value;

        if (!ScheduleValidation.HasAnyScheduleConfigured(weekly, exceptions))
        {
            SetProperty(BacnetPropertyIdentifier.Reliability,
                BacnetValue.FromEnumerated((uint)BacnetReliability.ConfigurationError));
            return;
        }

        var referenceTag = ScheduleValidation.InferScheduleValueTag(weekly, exceptions, defaultValue);
        if (!referenceTag.HasValue)
        {
            SetProperty(BacnetPropertyIdentifier.Reliability,
                BacnetValue.FromEnumerated((uint)BacnetReliability.NoFaultDetected));
            return;
        }

        if (!ScheduleValidation.AreValueTagsCompatible(referenceTag.Value, defaultValue.Tag))
        {
            SetProperty(BacnetPropertyIdentifier.Reliability,
                BacnetValue.FromEnumerated((uint)BacnetReliability.ConfigurationError));
            return;
        }

        if (!AreTargetReferencesCompatible(referenceTag.Value))
        {
            SetProperty(BacnetPropertyIdentifier.Reliability,
                BacnetValue.FromEnumerated((uint)BacnetReliability.ConfigurationError));
            return;
        }

        SetProperty(BacnetPropertyIdentifier.Reliability,
            BacnetValue.FromEnumerated((uint)BacnetReliability.NoFaultDetected));
    }

    private bool AreTargetReferencesCompatible(BacnetApplicationTags scheduleTag)
    {
        var targets = GetProperty<ListOfObjectPropertyReferencesProperty>().Value;
        foreach (var target in targets)
        {
            var targetObj = _database.GetObject(target.ObjectIdentifier);
            if (targetObj == null)
                continue;

            var targetVal = targetObj.GetPropertyValue(target.PropertyIdentifier);
            if (targetVal.HasValue &&
                targetVal.Value.Tag != BacnetApplicationTags.Null &&
                !ScheduleValidation.AreValueTagsCompatible(scheduleTag, targetVal.Value.Tag))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsReliabilityEvaluationInhibited()
    {
        var inhibit = GetProperty(BacnetPropertyIdentifier.ReliabilityEvaluationInhibit);
        return inhibit?.GetValue().RawValue is bool b && b;
    }

    private void UpdateStatusFlags()
    {
        var statusFlags = GetProperty<StatusFlagsProperty>();
        statusFlags.SetOutOfServiceBit(IsOutOfService());
        statusFlags.SetFaultBit(GetProperty<ReliabilityProperty>().HasFault);
    }

    private static bool IsScheduleAffectingProperty(BacnetPropertyIdentifier propertyId) =>
        propertyId is BacnetPropertyIdentifier.WeeklySchedule
            or BacnetPropertyIdentifier.ExceptionSchedule
            or BacnetPropertyIdentifier.ScheduleDefault
            or BacnetPropertyIdentifier.EffectivePeriod
            or BacnetPropertyIdentifier.ListOfObjectPropertyReferences;

    private DateTime GetDeviceNow()
    {
        var devObj = _database.GetAllObjects().OfType<DeviceObject>().FirstOrDefault();
        return devObj?.GetCurrentDeviceDateTime() ?? DateTime.Now;
    }

    private void WriteToTargets(BacnetValue value)
    {
        var targets = GetProperty<ListOfObjectPropertyReferencesProperty>().Value;
        var priority = GetProperty<PriorityForWritingProperty>().Value;

        if (targets == null || targets.Length == 0)
            return;

        if (_database.ScheduleTargetWriter != null)
        {
            _database.ScheduleTargetWriter.WriteToTargets(targets, value, priority);
            return;
        }

        foreach (var target in targets)
        {
            try
            {
                if (!IsLocalTarget(target))
                    continue;

                var targetObj = _database.GetObject(target.ObjectIdentifier);
                if (targetObj == null)
                    continue;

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
            catch (Exception)
            {
                // Continue writing remaining targets
            }
        }
    }

    private bool IsLocalTarget(BacnetDeviceObjectPropertyReference target)
    {
        var localDevice = _database.GetAllObjects().OfType<DeviceObject>().FirstOrDefault()?.ObjectId;
        return !target.DeviceIdentifier.HasValue ||
               (localDevice.HasValue && target.DeviceIdentifier.Value == localDevice.Value);
    }
}
