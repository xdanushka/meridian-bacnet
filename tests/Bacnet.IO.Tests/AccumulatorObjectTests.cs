using System;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.Accumulator;
using Bacnet.Core;
using Xunit;

namespace Bacnet.IO.Tests;

public class AccumulatorObjectTests
{
    [Fact]
    public void Factory_CreatesUnsignedPresentValueScaleAndMaxPresValue()
    {
        var obj = CreateAccumulator();

        Assert.IsType<AccumulatorObject>(obj);

        var pv = obj.GetProperty(BacnetPropertyIdentifier.PresentValue);
        Assert.NotNull(pv);
        Assert.IsType<UnsignedPresentValueProperty>(pv);
        Assert.Equal(BacnetApplicationTags.UnsignedInt, pv.ApplicationTag);
        Assert.Equal(0u, Convert.ToUInt32(pv.GetValue().RawValue));

        var scale = Assert.IsType<BacnetScale>(
            obj.GetPropertyValue(BacnetPropertyIdentifier.Scale)!.Value.RawValue);
        Assert.Equal(BacnetScaleChoice.FloatScale, scale.Choice);
        Assert.Equal(1.0f, scale.FloatScale);

        var max = obj.GetProperty(BacnetPropertyIdentifier.MaxPresValue);
        Assert.NotNull(max);
        Assert.IsType<UnsignedMaxPresValueProperty>(max);
        Assert.Equal(BacnetApplicationTags.UnsignedInt, max.ApplicationTag);
        Assert.Equal(1_000_000u, Convert.ToUInt32(max.GetValue().RawValue));
    }

    [Fact]
    public void WritePresentValue_InService_Fails_AfterOutOfService_Succeeds()
    {
        var obj = CreateAccumulator();

        Assert.Throws<InvalidOperationException>(() =>
            obj.WriteProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromUnsigned(5)));

        obj.WriteProperty(BacnetPropertyIdentifier.OutOfService, BacnetValue.FromBoolean(true));
        obj.WriteProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromUnsigned(5));

        Assert.Equal(5u, Convert.ToUInt32(obj.GetPropertyValue(BacnetPropertyIdentifier.PresentValue)!.Value.RawValue));
    }

    [Fact]
    public void WriteValueSet_UpdatesPresentValueTrioAndStampsTime()
    {
        var obj = CreateAccumulator();
        obj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromUnsigned(42));

        obj.WriteProperty(BacnetPropertyIdentifier.ValueSet, BacnetValue.FromUnsigned(100));

        Assert.Equal(100u, Convert.ToUInt32(obj.GetPropertyValue(BacnetPropertyIdentifier.PresentValue)!.Value.RawValue));
        Assert.Equal(100u, Convert.ToUInt32(obj.GetPropertyValue(BacnetPropertyIdentifier.ValueSet)!.Value.RawValue));
        Assert.Equal(42u, Convert.ToUInt32(obj.GetPropertyValue(BacnetPropertyIdentifier.ValueBeforeChange)!.Value.RawValue));

        var changeTime = Assert.IsType<BacnetDateTime>(
            obj.GetPropertyValue(BacnetPropertyIdentifier.ValueChangeTime)!.Value.RawValue);
        Assert.False(changeTime.IsUnspecified);
    }

    [Fact]
    public void IncrementPastMaxPresValue_Wraps()
    {
        var obj = CreateAccumulator();
        obj.SetProperty(BacnetPropertyIdentifier.MaxPresValue, BacnetValue.FromUnsigned(10));
        obj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromUnsigned(11));

        Assert.Equal(0u, Convert.ToUInt32(obj.GetPropertyValue(BacnetPropertyIdentifier.PresentValue)!.Value.RawValue));
    }

    [Fact]
    public void ProtocolObjectTypesSupported_IncludesAccumulator()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        database.AddOrUpdateObject(deviceId, "Test Device");

        var raw = database.GetObject(deviceId)!
            .GetPropertyValue(BacnetPropertyIdentifier.ProtocolObjectTypesSupported)!.Value.RawValue;
        var flags = ((BacnetBitString)raw!).ToFlags<BacnetObjectTypesSupported>();

        Assert.True(flags.HasFlag(BacnetObjectTypesSupported.Accumulator));
    }

    [Fact]
    public void ScaleFormatterAndParser_RoundTrip()
    {
        var obj = CreateAccumulator();
        var scaleProp = obj.GetProperty(BacnetPropertyIdentifier.Scale)!;
        scaleProp.SetValue(new BacnetValue(
            BacnetApplicationTags.ContextSpecificEncoded,
            BacnetScale.FromInteger(4)));

        var formatted = scaleProp.GetFormattedValue();
        Assert.NotNull(formatted);

        scaleProp.SetValueFromJson("""{"choice":"floatScale","value":2.5}""");
        var parsed = Assert.IsType<BacnetScale>(scaleProp.GetValue().RawValue);
        Assert.Equal(BacnetScaleChoice.FloatScale, parsed.Choice);
        Assert.Equal(2.5f, parsed.FloatScale);
    }

    [Fact]
    public void ApplyPulses_PrescaleTwoOverFifteen_KeepsRemainder()
    {
        var obj = CreateAccumulator();
        obj.SetProperty(
            BacnetPropertyIdentifier.Prescale,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new BacnetPrescale(2, 15)));

        obj.ApplyPulses(15);
        Assert.Equal(2u, ReadUnsigned(obj, BacnetPropertyIdentifier.PresentValue));

        obj.ApplyPulses(7);
        Assert.Equal(2u, ReadUnsigned(obj, BacnetPropertyIdentifier.PresentValue));

        obj.ApplyPulses(1);
        Assert.Equal(3u, ReadUnsigned(obj, BacnetPropertyIdentifier.PresentValue));
    }

    [Fact]
    public void WritePulseRate_InService_Fails_AfterOutOfService_Succeeds()
    {
        var obj = CreateAccumulator();

        Assert.Throws<InvalidOperationException>(() =>
            obj.WriteProperty(BacnetPropertyIdentifier.PulseRate, BacnetValue.FromUnsigned(7)));

        obj.WriteProperty(BacnetPropertyIdentifier.OutOfService, BacnetValue.FromBoolean(true));
        obj.WriteProperty(BacnetPropertyIdentifier.PulseRate, BacnetValue.FromUnsigned(7));

        Assert.Equal(7u, ReadUnsigned(obj, BacnetPropertyIdentifier.PulseRate));
    }

    [Fact]
    public void Tick_StoresWrapAwarePulseCount_AndDoesNotOverwriteWhileOutOfService()
    {
        var obj = CreateAccumulator();
        obj.SetProperty(BacnetPropertyIdentifier.LimitMonitoringInterval, BacnetValue.FromUnsigned(1));
        obj.SetProperty(BacnetPropertyIdentifier.MaxPresValue, BacnetValue.FromUnsigned(10));
        obj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromUnsigned(10));
        obj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromUnsigned(0));

        obj.Tick();
        Assert.Equal(11u, ReadUnsigned(obj, BacnetPropertyIdentifier.PulseRate));

        obj.WriteProperty(BacnetPropertyIdentifier.OutOfService, BacnetValue.FromBoolean(true));
        obj.WriteProperty(BacnetPropertyIdentifier.PulseRate, BacnetValue.FromUnsigned(99));
        obj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromUnsigned(3));
        obj.Tick();

        Assert.Equal(99u, ReadUnsigned(obj, BacnetPropertyIdentifier.PulseRate));
    }

    [Fact]
    public void LoggingRecord_Acquire_StartingThenNormal_AndRecoveredAfterValueSet()
    {
        var obj = CreateAccumulator();
        obj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromUnsigned(5));

        var fresh = ReadRecord(obj);
        Assert.True(fresh.Timestamp.IsUnspecified);
        Assert.Equal(0u, fresh.PresentValue);
        Assert.Equal(0u, fresh.AccumulatedValue);
        Assert.Equal(BacnetAccumulatorStatus.Starting, fresh.AccumulatorStatus);

        var first = obj.AcquireLoggingRecord();
        Assert.False(first.Timestamp.IsUnspecified);
        Assert.Equal(5u, first.PresentValue);
        Assert.Equal(0u, first.AccumulatedValue);
        Assert.Equal(BacnetAccumulatorStatus.Starting, first.AccumulatorStatus);
        Assert.Equal(first, ReadRecord(obj));

        obj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromUnsigned(8));
        Assert.Equal(first, ReadRecord(obj));

        var second = obj.AcquireLoggingRecord();
        Assert.Equal(BacnetAccumulatorStatus.Normal, second.AccumulatorStatus);
        Assert.Equal(8u, second.PresentValue);
        Assert.Equal(3u, second.AccumulatedValue);

        obj.WriteProperty(BacnetPropertyIdentifier.ValueSet, BacnetValue.FromUnsigned(100));
        var recovered = obj.AcquireLoggingRecord();
        Assert.Equal(BacnetAccumulatorStatus.Recovered, recovered.AccumulatorStatus);
        Assert.Equal(100u, recovered.PresentValue);
    }

    [Fact]
    public void TrendLog_MatchingLoggingObject_AcquiresOnPoll_GetValueDoesNot()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        database.AddOrUpdateObject(new BacnetObjectId(BacnetObjectType.Device, 100), "Test Device");
        var accId = new BacnetObjectId(BacnetObjectType.Accumulator, 1);
        var tlId = new BacnetObjectId(BacnetObjectType.TrendLog, 1);
        database.AddOrUpdateObject(accId, "Meter");
        database.AddOrUpdateObject(tlId, "Log");

        var acc = (AccumulatorObject)database.GetObject(accId)!;
        var tl = (TrendLogObject)database.GetObject(tlId)!;

        acc.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromUnsigned(12));
        acc.SetProperty(BacnetPropertyIdentifier.LoggingObject, BacnetValue.FromObjectId(tlId));
        tl.SetProperty(
            BacnetPropertyIdentifier.LogDeviceObjectProperty,
            new BacnetValue(
                BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetDeviceObjectPropertyReference(accId, BacnetPropertyIdentifier.LoggingRecord)));

        Assert.True(ReadRecord(acc).Timestamp.IsUnspecified);

        tl.PerformLogRecord();

        var acquired = ReadRecord(acc);
        Assert.False(acquired.Timestamp.IsUnspecified);
        Assert.Equal(12u, acquired.PresentValue);
        Assert.Equal(BacnetAccumulatorStatus.Starting, acquired.AccumulatorStatus);
    }

    [Fact]
    public void PrescaleFormatterAndParser_RoundTrip()
    {
        var obj = CreateAccumulator();
        var prop = obj.GetProperty(BacnetPropertyIdentifier.Prescale)!;
        prop.SetValueFromJson("""{"multiplier":2,"moduloDivide":15}""");

        var parsed = Assert.IsType<BacnetPrescale>(prop.GetValue().RawValue);
        Assert.Equal(2u, parsed.Multiplier);
        Assert.Equal(15u, parsed.ModuloDivide);
        Assert.NotNull(prop.GetFormattedValue());
    }

    private static uint ReadUnsigned(BacnetObjectBase obj, BacnetPropertyIdentifier id) =>
        Convert.ToUInt32(obj.GetPropertyValue(id)!.Value.RawValue);

    private static BacnetAccumulatorRecord ReadRecord(BacnetObjectBase obj) =>
        Assert.IsType<BacnetAccumulatorRecord>(
            obj.GetPropertyValue(BacnetPropertyIdentifier.LoggingRecord)!.Value.RawValue);

    private static AccumulatorObject CreateAccumulator()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var obj = (AccumulatorObject)new BacnetObjectFactory()
            .CreateObject(new BacnetObjectId(BacnetObjectType.Accumulator, 1), database);
        return obj;
    }
}
