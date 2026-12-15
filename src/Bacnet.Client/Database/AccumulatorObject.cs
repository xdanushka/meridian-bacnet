using System;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.Accumulator;

namespace Bacnet.Client.Database;

/// <summary>
/// ASHRAE 135 Accumulator: a non-commandable unsigned pulse register.
/// Present_Value is writable only when Out_Of_Service is TRUE.
/// Value_Set writes Present_Value atomically with Value_Before_Change and Value_Change_Time.
/// </summary>
public class AccumulatorObject : BacnetObjectBase, ITickable
{
    private readonly BacnetObjectDatabase _database;
    private bool _applyingValueSet;
    private ulong _prescaleRemainder;
    private uint _windowPulseCount;
    private uint _windowElapsedSeconds;
    private bool _hasAcquiredLoggingRecord;
    private bool _valueChangedSinceAcquire;
    private uint _lastAcquiredPresentValue;

    public AccumulatorObject(BacnetObjectId objectId, BacnetObjectDatabase database)
        : base(objectId)
    {
        _database = database;

        AddProperty(new UnsignedPresentValueProperty(this));
        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new EventStateProperty(this));
        AddProperty(new OutOfServiceProperty(this));
        AddProperty(new ReliabilityProperty(this));
        AddProperty(new ScaleProperty(this, BacnetScale.FromFloat(1.0f)));
        AddProperty(new UnitsProperty(this, BacnetEngineeringUnits.KilowattHours));
        AddProperty(new PrescaleProperty(this));
        AddProperty(new UnsignedMaxPresValueProperty(this));
        AddProperty(new ValueSetProperty(this));
        AddProperty(new ValueBeforeChangeProperty(this));
        AddProperty(new ValueChangeTimeProperty(this, UnspecifiedDateTime()));
        AddProperty(new PulseRateProperty(this));
        AddProperty(new LimitMonitoringIntervalProperty(this));
        AddProperty(new LoggingRecordProperty(this));
        AddProperty(new LoggingObjectProperty(this));
        AddProperty(new DeviceTypeProperty(this, "Pulse Meter"));

        SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString("Accumulator"));
    }

    public override void WriteProperty(BacnetPropertyIdentifier propertyId, BacnetValue value, uint? priority = null)
    {
        if (propertyId == BacnetPropertyIdentifier.ValueSet)
        {
            var prop = GetProperty(propertyId)
                ?? throw new InvalidOperationException($"Property '{propertyId}' not found.");
            if (!prop.CanWrite())
                throw new InvalidOperationException(prop.WriteRejectedReason);

            ApplyValueSet(value);
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.PresentValue)
            value = AccumulatorCount.WrapValue(value, this);

        base.WriteProperty(propertyId, value, priority);
    }

    public override void SetProperty(BacnetPropertyIdentifier propertyId, BacnetValue value)
    {
        if (propertyId == BacnetPropertyIdentifier.ValueSet && !_applyingValueSet)
        {
            ApplyValueSet(value);
            return;
        }

        if (propertyId == BacnetPropertyIdentifier.PresentValue)
            value = AccumulatorCount.WrapValue(value, this);

        base.SetProperty(propertyId, value);
    }

    /// <summary>
    /// Applies <paramref name="count"/> input pulses through Prescale into Present_Value.
    /// Out_Of_Service / Value_Set / Desktop writes to Present_Value remain direct register stores.
    /// </summary>
    public void ApplyPulses(uint count)
    {
        if (count == 0)
            return;

        var prescale = GetProperty<PrescaleProperty>().Prescale;
        uint modulo = prescale.ModuloDivide == 0 ? 1u : prescale.ModuloDivide;

        _prescaleRemainder += (ulong)count * prescale.Multiplier;
        var increments = (uint)(_prescaleRemainder / modulo);
        _prescaleRemainder %= modulo;
        if (increments == 0)
            return;

        var current = AccumulatorCount.ToUnsigned(
            GetProperty(BacnetPropertyIdentifier.PresentValue)?.GetValue()
            ?? BacnetValue.FromUnsigned(0));
        SetProperty(
            BacnetPropertyIdentifier.PresentValue,
            BacnetValue.FromUnsigned(AccumulatorCount.Wrap((ulong)current + increments, this)));
    }

    public void Tick()
    {
        if (IsOutOfService())
            return;

        _windowElapsedSeconds++;
        uint interval = GetProperty<LimitMonitoringIntervalProperty>().Value;
        if (interval == 0)
            interval = 1;

        if (_windowElapsedSeconds < interval)
            return;

        base.SetProperty(BacnetPropertyIdentifier.PulseRate, BacnetValue.FromUnsigned(_windowPulseCount));
        _windowPulseCount = 0;
        _windowElapsedSeconds = 0;
    }

    /// <summary>
    /// Snapshots Logging_Record from the current register state. Desktop and client reads do not call this.
    /// </summary>
    public BacnetAccumulatorRecord AcquireLoggingRecord()
    {
        var presentValue = AccumulatorCount.ToUnsigned(
            GetProperty(BacnetPropertyIdentifier.PresentValue)?.GetValue()
            ?? BacnetValue.FromUnsigned(0));
        var timestamp = BacnetDateTime.FromDateTime(GetDeviceNow());

        uint accumulated;
        BacnetAccumulatorStatus status;
        if (!_hasAcquiredLoggingRecord)
        {
            accumulated = 0;
            status = BacnetAccumulatorStatus.Starting;
        }
        else if (_valueChangedSinceAcquire)
        {
            accumulated = RecoveredAccumulatedValue(presentValue);
            status = BacnetAccumulatorStatus.Recovered;
        }
        else
        {
            accumulated = AccumulatorCount.ForwardDelta(_lastAcquiredPresentValue, presentValue, this);
            status = BacnetAccumulatorStatus.Normal;
        }

        _hasAcquiredLoggingRecord = true;
        _valueChangedSinceAcquire = false;
        _lastAcquiredPresentValue = presentValue;

        var record = new BacnetAccumulatorRecord(timestamp, presentValue, accumulated, status);
        GetProperty<LoggingRecordProperty>().Record = record;
        return record;
    }

    public BacnetObjectId LoggingObjectId => GetProperty<LoggingObjectProperty>().Value;

    protected override void OnPropertyChanged(
        BacnetPropertyIdentifier propertyId,
        BacnetValue? oldValue,
        BacnetValue newValue)
    {
        if (propertyId == BacnetPropertyIdentifier.Reliability)
        {
            var reliability = GetProperty<ReliabilityProperty>();
            GetProperty<StatusFlagsProperty>().SetFaultBit(reliability.HasFault);
        }
        else if (propertyId == BacnetPropertyIdentifier.OutOfService)
        {
            GetProperty<StatusFlagsProperty>().SetOutOfServiceBit(IsOutOfService());
        }
        else if (propertyId == BacnetPropertyIdentifier.PresentValue
            && !_applyingValueSet
            && !IsOutOfService())
        {
            var from = oldValue.HasValue ? AccumulatorCount.ToUnsigned(oldValue.Value) : 0u;
            var to = AccumulatorCount.ToUnsigned(newValue);
            _windowPulseCount += AccumulatorCount.ForwardDelta(from, to, this);
        }
    }

    private uint RecoveredAccumulatedValue(uint presentValue)
    {
        var valueSet = AccumulatorCount.ToUnsigned(
            GetProperty(BacnetPropertyIdentifier.ValueSet)?.GetValue()
            ?? BacnetValue.FromUnsigned(0));
        var valueBeforeChange = AccumulatorCount.ToUnsigned(
            GetProperty(BacnetPropertyIdentifier.ValueBeforeChange)?.GetValue()
            ?? BacnetValue.FromUnsigned(0));

        return AccumulatorCount.ForwardDelta(valueSet, presentValue, this)
            + AccumulatorCount.ForwardDelta(_lastAcquiredPresentValue, valueBeforeChange, this);
    }

    private void ApplyValueSet(BacnetValue written)
    {
        var currentPv = GetProperty(BacnetPropertyIdentifier.PresentValue)?.GetValue()
            ?? BacnetValue.FromUnsigned(0);
        var wrapped = AccumulatorCount.WrapValue(written, this);

        _applyingValueSet = true;
        try
        {
            base.SetProperty(BacnetPropertyIdentifier.ValueBeforeChange, currentPv);
            base.SetProperty(BacnetPropertyIdentifier.ValueSet, wrapped);
            base.SetProperty(BacnetPropertyIdentifier.PresentValue, wrapped);
            base.SetProperty(
                BacnetPropertyIdentifier.ValueChangeTime,
                BacnetValue.FromDateTime(BacnetDateTime.FromDateTime(GetDeviceNow())));
        }
        finally
        {
            _applyingValueSet = false;
        }

        if (_hasAcquiredLoggingRecord)
            _valueChangedSinceAcquire = true;
    }

    private DateTime GetDeviceNow()
    {
        if (_database.TryGetDeviceId(out var deviceId)
            && _database.GetObject(deviceId) is DeviceObject device)
        {
            return device.GetCurrentDeviceDateTime();
        }

        return DateTime.Now;
    }

    private static BacnetDateTime UnspecifiedDateTime() =>
        new(new BacnetDate(255, 255, 255, 255), new BacnetTime(255, 255, 255, 255));
}
