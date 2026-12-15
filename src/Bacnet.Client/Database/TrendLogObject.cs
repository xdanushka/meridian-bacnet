using System;
using System.Linq;
using Bacnet.Core;
using Bacnet.Core.Enums;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.EventEnrollment;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Client.Database.Properties.Trend;
using Bacnet.Client.Database.TrendLogging;
using Bacnet.Client.Exceptions;
using Bacnet.Client.Runtime;

namespace Bacnet.Client.Database;

/// <summary>
/// BACnet Trend Log object (ASHRAE 135-2020 Clause 12.25).
/// Orchestrates acquisition, buffer management, and property write semantics.
/// </summary>
public class TrendLogObject : BacnetObjectBase, IPeriodicRuntimeParticipant, IPropertyChangeSubscriber, IDisposable
{
    private readonly BacnetObjectDatabase _database;
    private readonly ITrendLogMonitoredValueReader _valueReader;
    private readonly TrendLogBufferManager _bufferManager = new();
    private readonly object _lock = new();

    private DateTime? _lastPollTime;
    private bool _lastLoggingAllowed;
    private BacnetDeviceObjectPropertyReference? _subscribedReference;
    private bool _pendingBufferReadyNotification;
    private uint _pendingBufferReadyThreshold;
    private uint _pendingBufferReadyPreviousCount;

    public TrendLogObject(BacnetObjectId objectId, BacnetObjectDatabase database)
        : this(objectId, database, new LocalTrendLogMonitoredValueReader(database))
    {
    }

    internal TrendLogObject(
        BacnetObjectId objectId,
        BacnetObjectDatabase database,
        ITrendLogMonitoredValueReader valueReader)
        : base(objectId)
    {
        _database = database;
        _valueReader = valueReader;

        AddProperty(new LogEnableProperty(this, true));
        AddProperty(new TrendLogDateTimeProperty(BacnetPropertyIdentifier.StartTime, this));
        AddProperty(new TrendLogDateTimeProperty(BacnetPropertyIdentifier.StopTime, this));
        AddProperty(new LoggingTypeProperty(this, BacnetLoggingType.Polled));
        AddProperty(new LogIntervalProperty(this, TrendLogConstants.DefaultPolledIntervalHundredths));
        AddProperty(new AlignIntervalsProperty(this));
        AddProperty(new IntervalOffsetProperty(this));
        AddProperty(new TriggerProperty(this));
        AddProperty(new LogBufferProperty(this));
        AddProperty(new LogDeviceObjectPropertyProperty(this, CreateDefaultReference()));
        AddProperty(new SimpleBacnetProperty<uint>(
            BacnetPropertyIdentifier.BufferSize, this, 100,
            BacnetApplicationTags.UnsignedInt, BacnetPropertyAccess.Writable));
        AddProperty(new SimpleBacnetProperty<bool>(
            BacnetPropertyIdentifier.StopWhenFull, this, false,
            BacnetApplicationTags.Boolean, BacnetPropertyAccess.Writable));
        AddProperty(new SimpleBacnetProperty<uint>(
            BacnetPropertyIdentifier.RecordCount, this, 0,
            BacnetApplicationTags.UnsignedInt, BacnetPropertyAccess.Writable));
        AddProperty(new SimpleBacnetProperty<uint>(
            BacnetPropertyIdentifier.TotalRecordCount, this, 0,
            BacnetApplicationTags.UnsignedInt, BacnetPropertyAccess.ReadOnly));
        AddProperty(new SimpleBacnetProperty<uint>(
            BacnetPropertyIdentifier.NotificationThreshold, this, 0,
            BacnetApplicationTags.UnsignedInt, BacnetPropertyAccess.Writable));
        AddProperty(new SimpleBacnetProperty<uint>(
            BacnetPropertyIdentifier.RecordsSinceNotification, this, 0,
            BacnetApplicationTags.UnsignedInt, BacnetPropertyAccess.ReadOnly));
        AddProperty(new SimpleBacnetProperty<uint>(
            BacnetPropertyIdentifier.LastNotifyRecord, this, 0,
            BacnetApplicationTags.UnsignedInt, BacnetPropertyAccess.ReadOnly));
        AddProperty(new EventStateProperty(this));
        AddProperty(new EventDetectionEnableProperty(this, false));
        AddProperty(new NotificationClassRefProperty(this, 1));
        AddProperty(new EventEnableProperty(this));
        AddProperty(new AckedTransitionsProperty(this));
        AddProperty(new NotifyTypeProperty(this, BacnetNotifyType.Event));
        AddProperty(new EventTimeStampsProperty(this));
        AddProperty(new EventMessageTextsProperty(this));
        AddProperty(new EventMessageTextsConfigProperty(this));
        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new ReliabilityProperty(this));
        AddProperty(new OutOfServiceProperty(this));

        _lastLoggingAllowed = IsLoggingWindowOpen(GetDeviceNow());
    }

    BacnetObjectId IPeriodicRuntimeParticipant.ObjectId => ObjectId;

    public bool IsRuntimeActive => IsEnabled() && !IsOutOfService();

    public bool EvaluateEveryTick => true;

    public DateTime? NextDueUtc => null;

    public BacnetDeviceObjectPropertyReference MonitoredReference =>
        GetProperty<LogDeviceObjectPropertyProperty>().Value;

    public void Evaluate(DateTime deviceNow)
    {
        lock (_lock)
        {
            try
            {
                UpdateGatingTransitions(deviceNow);

                if (!IsRuntimeActive)
                    return;

                var loggingType = GetLoggingType();
                var logInterval = GetLogInterval();

                if (!TrendLogLoggingTypeCoordinator.UsesPolling(loggingType, logInterval))
                    return;

                if (!IsLoggingWindowOpen(deviceNow))
                    return;

                bool alignIntervals = GetAlignIntervals();
                if (!TrendLogPollingCalculator.ShouldPoll(
                        deviceNow,
                        _lastPollTime,
                        logInterval,
                        alignIntervals,
                        GetIntervalOffset()))
                {
                    // Unaligned polling measures the interval from the first evaluation, so it needs
                    // a baseline. Aligned polling must not get one: a baseline taken between
                    // boundaries makes the next boundary fail the half-interval guard in ShouldPoll
                    // whenever the gap comes out a few microseconds short.
                    if (_lastPollTime == null && !alignIntervals)
                        _lastPollTime = deviceNow;
                    return;
                }

                AcquireAndLog(deviceNow, loggingType, notificationTimestamp: null);
                _lastPollTime = deviceNow;
            }
            catch
            {
                // Suppress background exceptions
            }
        }
    }

    public void OnPropertyChanged(BacnetValue value)
    {
        lock (_lock)
        {
            try
            {
                if (!IsRuntimeActive)
                    return;

                var loggingType = GetLoggingType();
                var logInterval = GetLogInterval();
                if (!TrendLogLoggingTypeCoordinator.UsesCov(loggingType, logInterval))
                    return;

                if (!IsLoggingWindowOpen(GetDeviceNow()))
                    return;

                AcquireAndLog(GetDeviceNow(), loggingType, notificationTimestamp: null);
            }
            catch
            {
            }
        }
    }

    /// <summary>Manual/test hook for direct acquisition.</summary>
    public void PerformLogRecord() => AcquireAndLog(GetDeviceNow(), GetLoggingType(), null);

    /// <summary>Records LOG_INTERRUPTED after restart or reconfiguration (TC5.10).</summary>
    public void NotifyLoggingInterrupted() =>
        AppendLogStatusRecord(includeLogInterrupted: true);

    /// <summary>Programmatic FALSE→TRUE trigger for triggered logging (TC6.5).</summary>
    public void FireTrigger()
    {
        WriteProperty(BacnetPropertyIdentifier.Trigger, BacnetValue.FromBoolean(true));
    }

    public void NotifyCovChange(BacnetValue value, DateTime? notificationTimestamp)
    {
        lock (_lock)
        {
            if (!IsRuntimeActive)
                return;

            var loggingType = GetLoggingType();
            if (!TrendLogLoggingTypeCoordinator.UsesCov(loggingType, GetLogInterval()))
                return;

            if (!IsLoggingWindowOpen(GetDeviceNow()))
                return;

            var timestamp = TrendLogRecordFactory.ResolveTimestamp(
                loggingType, GetDeviceNow(), notificationTimestamp);
            var statusFlags = new BacnetBitString();
            AppendRecord(TrendLogRecordFactory.CreateValueRecord(timestamp, value, statusFlags), unconditional: false);
        }
    }

    public override void WriteProperty(BacnetPropertyIdentifier propertyId, BacnetValue value, uint? priority = null)
    {
        if (propertyId == BacnetPropertyIdentifier.RecordCount)
        {
            ValidateRecordCountWrite(value);
            PurgeBuffer(includeLogInterrupted: false);
            return;
        }

        try
        {
            ValidatePropertyWrite(propertyId, value);
        }
        catch (TrendLogPropertyWriteHandledException)
        {
            return;
        }

        base.WriteProperty(propertyId, value, priority);
    }

    protected override void OnPropertyChanged(
        BacnetPropertyIdentifier propertyId,
        BacnetValue? oldValue,
        BacnetValue newValue)
    {
        if (propertyId == BacnetPropertyIdentifier.LogDeviceObjectProperty)
        {
            if (oldValue is { RawValue: BacnetDeviceObjectPropertyReference oldRef } &&
                newValue.RawValue is BacnetDeviceObjectPropertyReference newRef &&
                oldRef == newRef)
            {
                return;
            }

            ResubscribeMonitoredProperty(oldValue);
            PurgeBuffer(includeLogInterrupted: true);
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.StopWhenFull)
        {
            if (newValue.RawValue is bool stopWhenFull && stopWhenFull)
                HandleStopWhenFullWrite();
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.LoggingType ||
            propertyId == BacnetPropertyIdentifier.LogInterval)
        {
            _lastPollTime = null;
            ResubscribeMonitoredProperty(null);
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.Enable)
        {
            lock (_lock)
            {
                UpdateGatingTransitions(GetDeviceNow());
            }
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.EventDetectionEnable &&
            newValue.RawValue is false)
        {
            ResetEventReportingState();
        }
    }

    internal bool TryTakePendingBufferReadyNotification(out uint threshold, out uint previousNotificationCount)
    {
        if (!_pendingBufferReadyNotification)
        {
            threshold = 0;
            previousNotificationCount = 0;
            return false;
        }

        _pendingBufferReadyNotification = false;
        threshold = _pendingBufferReadyThreshold;
        previousNotificationCount = _pendingBufferReadyPreviousCount;
        return true;
    }

    private void ResetEventReportingState()
    {
        SetProperty(BacnetPropertyIdentifier.EventState, BacnetValue.FromEnumerated((uint)BacnetEventState.Normal));
        GetProperty<StatusFlagsProperty>().SetInAlarmBit(false);

        var ack = GetProperty<AckedTransitionsProperty>();
        ack.SetValue(new BacnetValue(BacnetApplicationTags.BitString,
            BacnetBitString.FromBits(new[] { true, true, true })));
        SetProperty(BacnetPropertyIdentifier.AckedTransitions, ack.GetValue());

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
    }

    public void Dispose()
    {
        _database.RuntimeScheduler?.Unregister(ObjectId);
        UnsubscribeCurrentReference();
        GC.SuppressFinalize(this);
    }

    internal TrendLogBufferManager BufferManager => _bufferManager;

    /// <summary>Test hook for Total_Record_Count wraparound (TC4.10).</summary>
    public void SetTotalRecordCountForTesting(uint totalRecordCount)
    {
        _bufferManager.RestoreCounters(totalRecordCount, _bufferManager.RecordsSinceNotification);
        SyncCounters();
    }

    private void ValidatePropertyWrite(BacnetPropertyIdentifier propertyId, BacnetValue value)
    {
        switch (propertyId)
        {
            case BacnetPropertyIdentifier.Enable:
                ValidateEnableWrite(value);
                break;
            case BacnetPropertyIdentifier.LogInterval:
                ValidateLogIntervalWrite(value);
                break;
            case BacnetPropertyIdentifier.LoggingType:
                ValidateLoggingTypeWrite(value);
                break;
            case BacnetPropertyIdentifier.RecordCount:
                ValidateRecordCountWrite(value);
                break;
            case BacnetPropertyIdentifier.BufferSize:
                ValidateBufferSizeWrite(value);
                break;
            case BacnetPropertyIdentifier.LogDeviceObjectProperty:
                ValidateMonitoredReferenceWrite(value);
                break;
            case BacnetPropertyIdentifier.Trigger:
                ValidateAndApplyTriggerWrite(value);
                break;
        }
    }

    private void ValidateEnableWrite(BacnetValue value)
    {
        if (value.RawValue is not bool enable || !enable)
            return;

        var buffer = GetProperty<LogBufferProperty>();
        var bufferSize = GetBufferSize();
        var stopWhenFull = GetStopWhenFull();

        if (stopWhenFull && _bufferManager.IsBufferFull(buffer.Records.Count, bufferSize))
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Object,
                BacnetErrorCode.LogBufferFull,
                "Cannot enable Trend Log while buffer is full and Stop_When_Full is TRUE.");
        }
    }

    private void ValidateLogIntervalWrite(BacnetValue value)
    {
        if (!TrendLogLoggingTypeCoordinator.IsLogIntervalWritable(GetLoggingType()))
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.WriteAccessDenied,
                "Log_Interval is read-only when Logging_Type is TRIGGERED.");
        }

        var newInterval = Convert.ToUInt32(value.RawValue);
        var (newType, adjustedInterval) =
            TrendLogLoggingTypeCoordinator.ApplyLogIntervalWrite(GetLoggingType(), newInterval);

        if (newType != GetLoggingType())
            SetProperty(BacnetPropertyIdentifier.LoggingType, BacnetValue.FromEnumerated((uint)newType));

        SetProperty(BacnetPropertyIdentifier.LogInterval, BacnetValue.FromUnsigned(adjustedInterval));
        throw new TrendLogPropertyWriteHandledException();
    }

    private void ValidateLoggingTypeWrite(BacnetValue value)
    {
        var newType = (BacnetLoggingType)Convert.ToUInt32(value.RawValue);
        if (!TrendLogLoggingTypeCoordinator.IsSupportedLoggingType(newType))
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.OptionalFunctionalityNotSupported,
                $"Logging_Type {newType} is not supported.");
        }

        var adjustedInterval = TrendLogLoggingTypeCoordinator.ApplyLoggingTypeWrite(newType, GetLogInterval());
        SetProperty(BacnetPropertyIdentifier.LoggingType, BacnetValue.FromEnumerated((uint)newType));
        SetProperty(BacnetPropertyIdentifier.LogInterval, BacnetValue.FromUnsigned(adjustedInterval));
        throw new TrendLogPropertyWriteHandledException();
    }

    private static void ValidateRecordCountWrite(BacnetValue value)
    {
        if (Convert.ToUInt32(value.RawValue) != 0)
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.WriteAccessDenied,
                "Only zero may be written to Record_Count.");
        }
    }

    private void ValidateBufferSizeWrite(BacnetValue value)
    {
        if (IsEnabled())
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.WriteAccessDenied,
                "Buffer_Size cannot be written while Enable is TRUE.");
        }

        var newSize = Convert.ToUInt32(value.RawValue);
        var buffer = GetProperty<LogBufferProperty>();
        _bufferManager.TruncateToBufferSize(buffer.Records, newSize);
        SyncRecordCount();
    }

    private void ValidateMonitoredReferenceWrite(BacnetValue value)
    {
        if (value.RawValue is not BacnetDeviceObjectPropertyReference reference)
            return;

        if (!_database.TrendLogReferencesLocalOnly)
            return;

        var localDevice = _database.GetAllObjects().OfType<DeviceObject>().FirstOrDefault()?.ObjectId;
        if (reference.DeviceIdentifier.HasValue &&
            localDevice.HasValue &&
            reference.DeviceIdentifier.Value != localDevice.Value)
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.OptionalFunctionalityNotSupported,
                "Remote device references are not supported in local-only mode.");
        }
    }

    private void ValidateAndApplyTriggerWrite(BacnetValue value)
    {
        if (value.RawValue is not bool triggerValue || !triggerValue)
            return;

        if (GetLoggingType() != BacnetLoggingType.Triggered)
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.NotConfiguredForTriggeredLogging,
                "Trigger writes require Logging_Type TRIGGERED.");
        }

        if (GetProperty<TriggerProperty>().Value)
            throw new TrendLogPropertyWriteHandledException();

        SetProperty(BacnetPropertyIdentifier.Trigger, BacnetValue.FromBoolean(true));
        try
        {
            if (IsLoggingWindowOpen(GetDeviceNow()))
                AcquireAndLog(GetDeviceNow(), BacnetLoggingType.Triggered, null);
        }
        finally
        {
            SetProperty(BacnetPropertyIdentifier.Trigger, BacnetValue.FromBoolean(false));
        }

        throw new TrendLogPropertyWriteHandledException();
    }

    private void AcquireAndLog(DateTime deviceNow, BacnetLoggingType loggingType, DateTime? notificationTimestamp)
    {
        var reference = MonitoredReference;
        TryAcquireAccumulatorLoggingRecord(reference);
        var result = _valueReader.Read(reference);
        var timestamp = TrendLogRecordFactory.ResolveTimestamp(loggingType, deviceNow, notificationTimestamp);

        if (!result.Success)
        {
            AppendRecord(
                TrendLogRecordFactory.CreateFailureRecord(
                    timestamp, result.Error!.Value, new BacnetBitString()),
                unconditional: false);
            SetReliability(BacnetReliability.CommunicationFailure);
            return;
        }

        SetReliability(BacnetReliability.NoFaultDetected);
        AppendRecord(
            TrendLogRecordFactory.CreateValueRecord(timestamp, result.Value!.Value, result.StatusFlags),
            unconditional: false);
    }

    private void TryAcquireAccumulatorLoggingRecord(BacnetDeviceObjectPropertyReference reference)
    {
        if (reference.PropertyIdentifier != BacnetPropertyIdentifier.LoggingRecord)
            return;

        if (_database.GetObject(reference.ObjectIdentifier) is not AccumulatorObject accumulator)
            return;

        if (!accumulator.LoggingObjectId.Equals(ObjectId))
            return;

        accumulator.AcquireLoggingRecord();
    }

    private void AppendRecord(BacnetLogRecord record, bool unconditional)
    {
        if (!unconditional && !IsLoggingWindowOpen(GetDeviceNow()))
            return;

        var buffer = GetProperty<LogBufferProperty>();
        var result = _bufferManager.TryAddRecord(
            buffer.Records,
            GetBufferSize(),
            GetStopWhenFull(),
            record);

        if (result.DisableLogging)
        {
            AppendLogStatusRecord(loggingCeasedBecauseBufferFull: true);
            SetProperty(BacnetPropertyIdentifier.Enable, BacnetValue.FromBoolean(false));
            SyncCounters();
            return;
        }

        if (!result.RecordAdded)
            return;

        SyncCounters();
        EvaluateBufferReadyNotification();
    }

    private void AppendLogStatusRecord(
        bool includeBufferPurged = false,
        bool includeLogInterrupted = false,
        bool loggingCeasedBecauseBufferFull = false)
    {
        var now = GetDeviceNow();
        var flags = TrendLogStatusComposer.Compose(
            now,
            IsEnabled(),
            GetStartTime(),
            GetStopTime(),
            includeBufferPurged,
            includeLogInterrupted,
            loggingCeasedBecauseBufferFull);

        if (flags == 0)
            return;

        AppendStatusRecord(flags, unconditional: true);
    }

    private void AppendStatusRecord(BacnetLogStatus status, bool unconditional)
    {
        var buffer = GetProperty<LogBufferProperty>();
        var record = TrendLogRecordFactory.CreateStatusRecord(
            GetDeviceNow(), status, new BacnetBitString());

        if (unconditional)
        {
            if (_bufferManager.IsBufferFull(buffer.Records.Count, GetBufferSize()) && !GetStopWhenFull())
                buffer.Records.RemoveAt(0);

            buffer.Records.Add(record);
            _bufferManager.AdvanceCounters();
            SyncCounters();
            return;
        }

        AppendRecord(record, unconditional: false);
    }

    private void PurgeBuffer(bool includeLogInterrupted)
    {
        var buffer = GetProperty<LogBufferProperty>();
        buffer.Records.Clear();
        AppendLogStatusRecord(includeBufferPurged: true, includeLogInterrupted: includeLogInterrupted);
        _bufferManager.ResetNotificationCounter();
        SyncCounters();
    }

    private void HandleStopWhenFullWrite()
    {
        var result = _bufferManager.ApplyStopWhenFullWrite(
            GetProperty<LogBufferProperty>().Records,
            GetBufferSize(),
            stopWhenFull: true);

        if (result.DisableLogging)
        {
            AppendLogStatusRecord(loggingCeasedBecauseBufferFull: true);
            SetProperty(BacnetPropertyIdentifier.Enable, BacnetValue.FromBoolean(false));
            SyncCounters();
        }
        else
        {
            SyncRecordCount();
        }
    }

    private void UpdateGatingTransitions(DateTime deviceNow)
    {
        var allowed = IsLoggingWindowOpen(deviceNow);
        if (allowed == _lastLoggingAllowed)
            return;

        _lastLoggingAllowed = allowed;
        if (!allowed)
            AppendLogStatusRecord();
    }

    private void EvaluateBufferReadyNotification()
    {
        if (GetPropertyValue(BacnetPropertyIdentifier.EventDetectionEnable)?.RawValue is not true)
            return;

        var threshold = GetPropertyValue(BacnetPropertyIdentifier.NotificationThreshold)?.RawValue is uint t ? t : 0u;
        if (threshold == 0)
            return;

        if (_bufferManager.RecordsSinceNotification < threshold)
            return;

        var previousNotificationCount = GetPropertyValue(BacnetPropertyIdentifier.LastNotifyRecord)?.RawValue is uint prev
            ? prev
            : 0u;

        _pendingBufferReadyThreshold = threshold;
        _pendingBufferReadyPreviousCount = previousNotificationCount;
        _pendingBufferReadyNotification = true;

        SetProperty(BacnetPropertyIdentifier.LastNotifyRecord,
            BacnetValue.FromUnsigned(_bufferManager.TotalRecordCount));
        _bufferManager.ResetNotificationCounter();
        SetProperty(BacnetPropertyIdentifier.RecordsSinceNotification, BacnetValue.FromUnsigned(0));
    }

    private void SyncCounters()
    {
        SyncRecordCount();
        SetProperty(BacnetPropertyIdentifier.TotalRecordCount,
            BacnetValue.FromUnsigned(_bufferManager.TotalRecordCount));
        SetProperty(BacnetPropertyIdentifier.RecordsSinceNotification,
            BacnetValue.FromUnsigned(_bufferManager.RecordsSinceNotification));
    }

    private void SyncRecordCount()
    {
        SetProperty(BacnetPropertyIdentifier.RecordCount,
            BacnetValue.FromUnsigned((uint)GetProperty<LogBufferProperty>().Records.Count));
    }

    private void SetReliability(BacnetReliability reliability)
    {
        SetProperty(BacnetPropertyIdentifier.Reliability, BacnetValue.FromEnumerated((uint)reliability));
        GetProperty<StatusFlagsProperty>().SetFaultBit(reliability != BacnetReliability.NoFaultDetected);
    }

    private bool IsLoggingWindowOpen(DateTime deviceNow) =>
        TrendLogGatingEvaluator.IsLoggingWindowOpen(
            IsEnabled(),
            GetStartTime(),
            GetStopTime(),
            deviceNow);

    private void ResubscribeMonitoredProperty(BacnetValue? oldValue)
    {
        UnsubscribeCurrentReference();
        var reference = MonitoredReference;
        _database.Subscriptions.Subscribe(reference.ObjectIdentifier, reference.PropertyIdentifier, this);
        _subscribedReference = reference;
    }

    private void UnsubscribeCurrentReference()
    {
        if (_subscribedReference == null)
            return;

        _database.Subscriptions.Unsubscribe(
            _subscribedReference.Value.ObjectIdentifier,
            _subscribedReference.Value.PropertyIdentifier,
            this);
        _subscribedReference = null;
    }

    private BacnetLoggingType GetLoggingType() => GetProperty<LoggingTypeProperty>().Value;
    private uint GetLogInterval() => GetProperty<LogIntervalProperty>().Value;
    private bool GetAlignIntervals() => GetProperty<AlignIntervalsProperty>().Value;
    private uint GetIntervalOffset() => GetProperty<IntervalOffsetProperty>().Value;
    private uint GetBufferSize() =>
        GetPropertyValue(BacnetPropertyIdentifier.BufferSize)?.RawValue is uint u ? u : 100u;
    private bool GetStopWhenFull() =>
        GetPropertyValue(BacnetPropertyIdentifier.StopWhenFull)?.RawValue is bool b && b;
    private BacnetDateTime GetStartTime() =>
        GetProperty(BacnetPropertyIdentifier.StartTime)?.GetValue().RawValue is BacnetDateTime dt
            ? dt
            : default;

    private BacnetDateTime GetStopTime() =>
        GetProperty(BacnetPropertyIdentifier.StopTime)?.GetValue().RawValue is BacnetDateTime dt
            ? dt
            : default;

    private bool IsEnabled() => GetProperty<LogEnableProperty>().Value;

    private new bool IsOutOfService() =>
        GetPropertyValue(BacnetPropertyIdentifier.OutOfService)?.RawValue is bool b && b;

    private DateTime GetDeviceNow()
    {
        var devObj = _database.GetAllObjects().OfType<DeviceObject>().FirstOrDefault();
        return devObj?.GetCurrentDeviceDateTime() ?? DateTime.Now;
    }

    private static BacnetDeviceObjectPropertyReference CreateDefaultReference() =>
        new(new BacnetObjectId(BacnetObjectType.AnalogInput, 1), BacnetPropertyIdentifier.PresentValue);
}

/// <summary>
/// Signals that TrendLogObject handled a coupled property write internally.
/// </summary>
internal sealed class TrendLogPropertyWriteHandledException : Exception;
