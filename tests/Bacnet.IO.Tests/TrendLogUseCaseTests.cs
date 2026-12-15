using System;
using System.Linq;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties.Trend;
using Bacnet.Client.Database.TrendLogging;
using Bacnet.Client.Exceptions;
using Bacnet.Client.Runtime;
using Bacnet.Core;
using Bacnet.Core.Enums;
using Xunit;

namespace Bacnet.IO.Tests;

public class TrendLogUseCaseTests
{
    private readonly BacnetObjectDatabase _database;
    private readonly DeviceObject _device;

    public TrendLogUseCaseTests()
    {
        _database = new BacnetObjectDatabase(new BacnetObjectFactory());
        _database.RuntimeScheduler = new ObjectRuntimeScheduler(_database, TimeSpan.FromMilliseconds(50));
        var devId = new BacnetObjectId(BacnetObjectType.Device, 100);
        _database.AddOrUpdateObject(devId, "Test Device");
        _device = (DeviceObject)_database.GetObject(devId)!;
    }

    private TrendLogObject CreateTrendLog(uint instance, BacnetObjectId monitoredObject)
    {
        var tlId = new BacnetObjectId(BacnetObjectType.TrendLog, instance);
        _database.AddOrUpdateObject(tlId, $"TrendLog {instance}");
        var tl = (TrendLogObject)_database.GetObject(tlId)!;
        tl.SetProperty(BacnetPropertyIdentifier.LogDeviceObjectProperty,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetDeviceObjectPropertyReference(monitoredObject, BacnetPropertyIdentifier.PresentValue)));
        return tl;
    }

    private static AnalogInputObject CreateAi(BacnetObjectDatabase db, uint instance, float value)
    {
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, instance);
        db.AddOrUpdateObject(aiId, $"AI {instance}");
        var ai = (AnalogInputObject)db.GetObject(aiId)!;
        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(value));
        return ai;
    }

    // Section 1 — Logging Type Selection

    [Fact]
    public void TC1_4_PolledToZeroInterval_SwitchesToCov()
    {
        var ai = CreateAi(_database, 1, 10f);
        var tl = CreateTrendLog(1, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.LoggingType, BacnetValue.FromEnumerated((uint)BacnetLoggingType.Polled));
        tl.SetProperty(BacnetPropertyIdentifier.LogInterval, BacnetValue.FromUnsigned(1000));

        tl.WriteProperty(BacnetPropertyIdentifier.LogInterval, BacnetValue.FromUnsigned(0));

        Assert.Equal(BacnetLoggingType.Cov, tl.GetProperty<LoggingTypeProperty>().Value);
        Assert.Equal(0u, tl.GetProperty<LogIntervalProperty>().Value);
    }

    [Fact]
    public void TC1_5_CovToNonZeroInterval_SwitchesToPolled()
    {
        var ai = CreateAi(_database, 2, 10f);
        var tl = CreateTrendLog(2, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.LoggingType, BacnetValue.FromEnumerated((uint)BacnetLoggingType.Cov));
        tl.SetProperty(BacnetPropertyIdentifier.LogInterval, BacnetValue.FromUnsigned(0));

        tl.WriteProperty(BacnetPropertyIdentifier.LogInterval, BacnetValue.FromUnsigned(200));

        Assert.Equal(BacnetLoggingType.Polled, tl.GetProperty<LoggingTypeProperty>().Value);
        Assert.Equal(200u, tl.GetProperty<LogIntervalProperty>().Value);
    }

    [Fact]
    public void TC1_6_PolledWithZeroInterval_AssignsDefault()
    {
        var ai = CreateAi(_database, 3, 10f);
        var tl = CreateTrendLog(3, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.LogInterval, BacnetValue.FromUnsigned(0));

        tl.WriteProperty(BacnetPropertyIdentifier.LoggingType,
            BacnetValue.FromEnumerated((uint)BacnetLoggingType.Polled));

        Assert.Equal(TrendLogConstants.DefaultPolledIntervalHundredths, tl.GetProperty<LogIntervalProperty>().Value);
    }

    [Fact]
    public void TC1_7_TriggeredForcesZeroLogInterval()
    {
        var ai = CreateAi(_database, 4, 10f);
        var tl = CreateTrendLog(4, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.LogInterval, BacnetValue.FromUnsigned(500));

        tl.WriteProperty(BacnetPropertyIdentifier.LoggingType,
            BacnetValue.FromEnumerated((uint)BacnetLoggingType.Triggered));

        Assert.Equal(0u, tl.GetProperty<LogIntervalProperty>().Value);
    }

    [Fact]
    public void TC1_9_UnsupportedLoggingType_Rejected()
    {
        var ai = CreateAi(_database, 5, 10f);
        var tl = CreateTrendLog(5, ai.ObjectId);

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            tl.WriteProperty(BacnetPropertyIdentifier.LoggingType, BacnetValue.FromEnumerated(99)));

        Assert.Equal(BacnetErrorCode.OptionalFunctionalityNotSupported, ex.ErrorCode);
    }

    [Fact]
    public void TC1_10_TriggeredMode_RejectsLogIntervalWrite()
    {
        var ai = CreateAi(_database, 6, 10f);
        var tl = CreateTrendLog(6, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.LoggingType,
            BacnetValue.FromEnumerated((uint)BacnetLoggingType.Triggered));

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            tl.WriteProperty(BacnetPropertyIdentifier.LogInterval, BacnetValue.FromUnsigned(100)));

        Assert.Equal(BacnetErrorCode.WriteAccessDenied, ex.ErrorCode);
    }

    // Section 2 — Enable / Start / Stop gating

    [Fact]
    public void TC2_2_StartTimeInFuture_SuppressesDataLogging()
    {
        var ai = CreateAi(_database, 10, 22f);
        var tl = CreateTrendLog(10, ai.ObjectId);
        _device.SynchronizeTime(new DateTime(2026, 6, 22, 10, 0, 0), isUtc: false);

        var futureStart = BacnetDateTime.FromDateTime(new DateTime(2026, 6, 22, 11, 0, 0));
        tl.SetProperty(BacnetPropertyIdentifier.StartTime, BacnetValue.FromDateTime(futureStart));

        tl.PerformLogRecord();

        Assert.Equal(0, tl.GetProperty<LogBufferProperty>().Records.Count(r => r.Value != null));
        Assert.True(tl.GetProperty<LogEnableProperty>().Value);
    }

    [Fact]
    public void TC2_3_StopTimeReached_SuppressesWithoutChangingEnable()
    {
        var ai = CreateAi(_database, 11, 22f);
        var tl = CreateTrendLog(11, ai.ObjectId);
        _device.SynchronizeTime(new DateTime(2026, 6, 22, 12, 0, 0), isUtc: false);

        var stop = BacnetDateTime.FromDateTime(new DateTime(2026, 6, 22, 11, 30, 0));
        tl.SetProperty(BacnetPropertyIdentifier.StopTime, BacnetValue.FromDateTime(stop));
        tl.SetProperty(BacnetPropertyIdentifier.Enable, BacnetValue.FromBoolean(true));

        tl.PerformLogRecord();

        Assert.True(tl.GetProperty<LogEnableProperty>().Value);
        Assert.DoesNotContain(tl.GetProperty<LogBufferProperty>().Records, r => r.Value != null);
    }

    [Fact]
    public void TC2_4_StartAfterStop_DisablesLogging()
    {
        var ai = CreateAi(_database, 12, 22f);
        var tl = CreateTrendLog(12, ai.ObjectId);
        _device.SynchronizeTime(new DateTime(2026, 8, 15, 10, 0, 0), isUtc: false);

        tl.SetProperty(BacnetPropertyIdentifier.StartTime,
            BacnetValue.FromDateTime(BacnetDateTime.FromDateTime(new DateTime(2026, 8, 1, 0, 0, 0))));
        tl.SetProperty(BacnetPropertyIdentifier.StopTime,
            BacnetValue.FromDateTime(BacnetDateTime.FromDateTime(new DateTime(2026, 7, 1, 0, 0, 0))));

        tl.PerformLogRecord();

        Assert.DoesNotContain(tl.GetProperty<LogBufferProperty>().Records, r => r.Value != null);
    }

    [Fact]
    public void TC2_5_BufferPurgedRecordedWhenEnableFalse()
    {
        var ai = CreateAi(_database, 13, 22f);
        var tl = CreateTrendLog(13, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.Enable, BacnetValue.FromBoolean(false));
        tl.PerformLogRecord();

        tl.WriteProperty(BacnetPropertyIdentifier.RecordCount, BacnetValue.FromUnsigned(0));

        var buffer = tl.GetProperty<LogBufferProperty>().Records;
        Assert.Single(buffer);
        Assert.Equal(BacnetLogStatus.BufferPurged | BacnetLogStatus.LogDisabled, buffer[0].LogStatus);
    }

    [Fact]
    public void TC2_6_ReEnableWhenFullWithStopWhenFull_Rejected()
    {
        var ai = CreateAi(_database, 14, 22f);
        var tl = CreateTrendLog(14, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.BufferSize, BacnetValue.FromUnsigned(2));
        tl.SetProperty(BacnetPropertyIdentifier.StopWhenFull, BacnetValue.FromBoolean(true));

        tl.PerformLogRecord();
        tl.PerformLogRecord();
        Assert.False(tl.GetProperty<LogEnableProperty>().Value);

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            tl.WriteProperty(BacnetPropertyIdentifier.Enable, BacnetValue.FromBoolean(true)));

        Assert.Equal(BacnetErrorCode.LogBufferFull, ex.ErrorCode);
    }

    // Section 3 — Log_DeviceObjectProperty

    [Fact]
    public void TC3_3_ReferenceChange_PurgesBufferAndInsertsBufferPurged()
    {
        var ai1 = CreateAi(_database, 20, 10f);
        var ai2 = CreateAi(_database, 21, 20f);
        var tl = CreateTrendLog(20, ai1.ObjectId);
        tl.PerformLogRecord();
        Assert.True(tl.GetProperty<LogBufferProperty>().Records.Any(r => r.Value != null));

        var newRef = new BacnetDeviceObjectPropertyReference(ai2.ObjectId, BacnetPropertyIdentifier.PresentValue);
        tl.WriteProperty(BacnetPropertyIdentifier.LogDeviceObjectProperty,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, newRef));

        var buffer = tl.GetProperty<LogBufferProperty>().Records;
        Assert.Single(buffer);
        Assert.Equal(BacnetLogStatus.BufferPurged | BacnetLogStatus.LogInterrupted, buffer[0].LogStatus);
        Assert.Equal(0u, (uint)tl.GetPropertyValue(BacnetPropertyIdentifier.RecordsSinceNotification)!.Value.RawValue!);
    }

    [Fact]
    public void TC3_4_LocalOnlyMode_RejectsRemoteReference()
    {
        _database.TrendLogReferencesLocalOnly = true;
        var ai = CreateAi(_database, 22, 10f);
        var tl = CreateTrendLog(22, ai.ObjectId);

        var remoteRef = new BacnetDeviceObjectPropertyReference(
            new BacnetObjectId(BacnetObjectType.Device, 200),
            new BacnetObjectId(BacnetObjectType.AnalogInput, 1),
            BacnetPropertyIdentifier.PresentValue);

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            tl.WriteProperty(BacnetPropertyIdentifier.LogDeviceObjectProperty,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, remoteRef)));

        Assert.Equal(BacnetErrorCode.OptionalFunctionalityNotSupported, ex.ErrorCode);
    }

    // Section 4 — Buffer management

    [Fact]
    public void TC4_1_FifoWrap_KeepsMostRecentRecords()
    {
        var ai = CreateAi(_database, 30, 1f);
        var tl = CreateTrendLog(30, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.BufferSize, BacnetValue.FromUnsigned(3));
        tl.SetProperty(BacnetPropertyIdentifier.StopWhenFull, BacnetValue.FromBoolean(false));
        tl.WriteProperty(BacnetPropertyIdentifier.RecordCount, BacnetValue.FromUnsigned(0));

        for (float v = 1; v <= 4; v++)
        {
            ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(v));
            tl.PerformLogRecord();
        }

        var values = tl.GetProperty<LogBufferProperty>().Records
            .Where(r => r.Value != null)
            .Select(r => (float)r.Value!.Value.RawValue!)
            .ToArray();

        Assert.Equal(new[] { 2f, 3f, 4f }, values);
        Assert.True((uint)tl.GetPropertyValue(BacnetPropertyIdentifier.TotalRecordCount)!.Value.RawValue! >= 4u);
    }

    [Fact]
    public void TC4_2_StopWhenFull_DisablesOnOverflowWithoutSixthRecord()
    {
        var ai = CreateAi(_database, 31, 1f);
        var tl = CreateTrendLog(31, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.BufferSize, BacnetValue.FromUnsigned(2));
        tl.SetProperty(BacnetPropertyIdentifier.StopWhenFull, BacnetValue.FromBoolean(true));
        tl.WriteProperty(BacnetPropertyIdentifier.RecordCount, BacnetValue.FromUnsigned(0));

        tl.PerformLogRecord();
        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(99f));
        tl.PerformLogRecord();

        Assert.False(tl.GetProperty<LogEnableProperty>().Value);
        Assert.Equal(1, tl.GetProperty<LogBufferProperty>().Records.Count(r => r.Value != null));
        Assert.Contains(tl.GetProperty<LogBufferProperty>().Records,
            r => r.LogStatus == BacnetLogStatus.LogDisabled);
    }

    [Fact]
    public void TC4_6_BufferSizeWriteWhileEnabled_Rejected()
    {
        var ai = CreateAi(_database, 32, 1f);
        var tl = CreateTrendLog(32, ai.ObjectId);

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            tl.WriteProperty(BacnetPropertyIdentifier.BufferSize, BacnetValue.FromUnsigned(50)));

        Assert.Equal(BacnetErrorCode.WriteAccessDenied, ex.ErrorCode);
    }

    [Fact]
    public void TC4_8_RecordCountZeroWrite_PurgesAndInsertsBufferPurged()
    {
        var ai = CreateAi(_database, 33, 1f);
        var tl = CreateTrendLog(33, ai.ObjectId);
        tl.PerformLogRecord();
        tl.PerformLogRecord();

        tl.WriteProperty(BacnetPropertyIdentifier.RecordCount, BacnetValue.FromUnsigned(0));

        var buffer = tl.GetProperty<LogBufferProperty>().Records;
        Assert.Single(buffer);
        Assert.Equal(BacnetLogStatus.BufferPurged, buffer[0].LogStatus);
    }

    [Fact]
    public void TC4_9_NonZeroRecordCountWrite_Rejected()
    {
        var ai = CreateAi(_database, 34, 1f);
        var tl = CreateTrendLog(34, ai.ObjectId);

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            tl.WriteProperty(BacnetPropertyIdentifier.RecordCount, BacnetValue.FromUnsigned(5)));

        Assert.Equal(BacnetErrorCode.WriteAccessDenied, ex.ErrorCode);
    }

    [Fact]
    public void TC4_10_TotalRecordCount_WrapsToOne()
    {
        var ai = CreateAi(_database, 35, 1f);
        var tl = CreateTrendLog(35, ai.ObjectId);
        tl.SetTotalRecordCountForTesting(TrendLogConstants.TotalRecordCountMax);

        tl.PerformLogRecord();

        Assert.Equal(1u, (uint)tl.GetPropertyValue(BacnetPropertyIdentifier.TotalRecordCount)!.Value.RawValue!);
    }

    // Section 5 — Log buffer record types

    [Fact]
    public void TC5_4_EnableFalse_AppendsLogDisabledStatus()
    {
        var ai = CreateAi(_database, 40, 10f);
        var tl = CreateTrendLog(40, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.Enable, BacnetValue.FromBoolean(true));
        tl.SetProperty(BacnetPropertyIdentifier.Enable, BacnetValue.FromBoolean(false));

        Assert.Contains(tl.GetProperty<LogBufferProperty>().Records,
            r => r.LogStatus == BacnetLogStatus.LogDisabled);
    }

    [Fact]
    public void TC5_4b_EnableFalseViaWriteProperty_AppendsLogDisabledStatus()
    {
        var ai = CreateAi(_database, 44, 10f);
        var tl = CreateTrendLog(44, ai.ObjectId);
        tl.WriteProperty(BacnetPropertyIdentifier.Enable, BacnetValue.FromBoolean(false));

        Assert.Contains(tl.GetProperty<LogBufferProperty>().Records,
            r => r.LogStatus == BacnetLogStatus.LogDisabled);
    }

    [Fact]
    public void TC5_9_PurgeWhileDisabledAndOutsideWindow_StillRecordsBufferPurged()
    {
        var ai = CreateAi(_database, 43, 10f);
        var tl = CreateTrendLog(43, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.Enable, BacnetValue.FromBoolean(false));
        _device.SynchronizeTime(new DateTime(2026, 8, 15, 10, 0, 0), isUtc: false);
        tl.SetProperty(BacnetPropertyIdentifier.StartTime,
            BacnetValue.FromDateTime(BacnetDateTime.FromDateTime(new DateTime(2026, 9, 1, 0, 0, 0))));
        tl.SetProperty(BacnetPropertyIdentifier.StopTime,
            BacnetValue.FromDateTime(BacnetDateTime.FromDateTime(new DateTime(2026, 8, 1, 0, 0, 0))));

        tl.WriteProperty(BacnetPropertyIdentifier.RecordCount, BacnetValue.FromUnsigned(0));

        var buffer = tl.GetProperty<LogBufferProperty>().Records;
        Assert.Single(buffer);
        Assert.Equal(BacnetLogStatus.BufferPurged | BacnetLogStatus.LogDisabled, buffer[0].LogStatus);
    }

    [Fact]
    public void TC5_10_Restart_AppendsLogInterrupted()
    {
        var ai = CreateAi(_database, 41, 10f);
        var tl = CreateTrendLog(41, ai.ObjectId);
        tl.NotifyLoggingInterrupted();

        Assert.Contains(tl.GetProperty<LogBufferProperty>().Records,
            r => r.LogStatus == BacnetLogStatus.LogInterrupted);
    }

    [Fact]
    public void TC5_11_MissingMonitoredObject_LogsFailureRecord()
    {
        var ai = CreateAi(_database, 42, 10f);
        var tl = CreateTrendLog(42, ai.ObjectId);
        _database.RemoveObject(ai.ObjectId);

        tl.PerformLogRecord();

        Assert.Contains(tl.GetProperty<LogBufferProperty>().Records, r => r.FailureError.HasValue);
    }

    // Section 6 — Trigger

    [Fact]
    public void TC6_1_TriggeredMode_AcquiresAndResetsTrigger()
    {
        var ai = CreateAi(_database, 50, 55f);
        var tl = CreateTrendLog(50, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.LoggingType,
            BacnetValue.FromEnumerated((uint)BacnetLoggingType.Triggered));

        tl.FireTrigger();

        Assert.False(tl.GetProperty<TriggerProperty>().Value);
        Assert.Contains(tl.GetProperty<LogBufferProperty>().Records, r => r.Value != null);
    }

    [Fact]
    public void TC6_3_NonTriggeredTriggerWrite_Rejected()
    {
        var ai = CreateAi(_database, 51, 55f);
        var tl = CreateTrendLog(51, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.LoggingType,
            BacnetValue.FromEnumerated((uint)BacnetLoggingType.Polled));

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            tl.WriteProperty(BacnetPropertyIdentifier.Trigger, BacnetValue.FromBoolean(true)));

        Assert.Equal(BacnetErrorCode.NotConfiguredForTriggeredLogging, ex.ErrorCode);
    }

    [Fact]
    public void TC6_6_DoubleTriggerWhileTrue_OnlyOneAcquisition()
    {
        var ai = CreateAi(_database, 52, 55f);
        var tl = CreateTrendLog(52, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.LoggingType,
            BacnetValue.FromEnumerated((uint)BacnetLoggingType.Triggered));

        tl.GetProperty<TriggerProperty>().SetValue(BacnetValue.FromBoolean(true));
        tl.WriteProperty(BacnetPropertyIdentifier.Trigger, BacnetValue.FromBoolean(true));

        Assert.Equal(0, tl.GetProperty<LogBufferProperty>().Records.Count(r => r.Value != null));
    }

    // Section 7 — Align intervals

    [Fact]
    public void TC7_1_AlignedPolling_LogsOnAlignedBoundary()
    {
        var ai = CreateAi(_database, 60, 12f);
        var tl = CreateTrendLog(60, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.LoggingType,
            BacnetValue.FromEnumerated((uint)BacnetLoggingType.Polled));
        tl.SetProperty(BacnetPropertyIdentifier.LogInterval, BacnetValue.FromUnsigned(3000));
        tl.SetProperty(BacnetPropertyIdentifier.AlignIntervals, BacnetValue.FromBoolean(true));

        _device.SynchronizeTime(new DateTime(2026, 6, 22, 10, 0, 15), isUtc: false);
        tl.Evaluate(_device.GetCurrentDeviceDateTime());
        Assert.Empty(tl.GetProperty<LogBufferProperty>().Records.Where(r => r.Value != null));

        _device.SynchronizeTime(new DateTime(2026, 6, 22, 10, 0, 30), isUtc: false);
        tl.Evaluate(_device.GetCurrentDeviceDateTime());
        Assert.Single(tl.GetProperty<LogBufferProperty>().Records.Where(r => r.Value != null));
    }

    [Fact]
    public void TC7_4_IntervalOffset_UsesModulo()
    {
        double intervalSec = 30;
        double offsetSec = (3100u % 3000u) / 100.0;
        Assert.True(TrendLogPollingCalculator.IsOnAlignedBoundary(
            new DateTime(2026, 6, 22, 10, 0, 1), intervalSec, offsetSec));
    }

    // Section 8 — Intrinsic reporting counters

    [Fact]
    public void TC8_0_TrendLog_ExposesIntrinsicReportingPropertiesIncludingNotificationClass()
    {
        var ai = CreateAi(_database, 69, 1f);
        var tl = CreateTrendLog(69, ai.ObjectId);

        Assert.NotNull(tl.GetProperty(BacnetPropertyIdentifier.NotificationClass));
        Assert.NotNull(tl.GetProperty(BacnetPropertyIdentifier.EventEnable));
        Assert.NotNull(tl.GetProperty(BacnetPropertyIdentifier.AckedTransitions));
        Assert.NotNull(tl.GetProperty(BacnetPropertyIdentifier.NotifyType));
        Assert.Equal(1u, (uint)tl.GetPropertyValue(BacnetPropertyIdentifier.NotificationClass)!.Value.RawValue!);
    }

    [Fact]
    public void TC8_1_NotificationThreshold_ResetsRecordsSinceNotification()
    {
        var ai = CreateAi(_database, 70, 1f);
        var tl = CreateTrendLog(70, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.EventDetectionEnable, BacnetValue.FromBoolean(true));
        tl.SetProperty(BacnetPropertyIdentifier.NotificationThreshold, BacnetValue.FromUnsigned(2));
        tl.WriteProperty(BacnetPropertyIdentifier.RecordCount, BacnetValue.FromUnsigned(0));

        tl.PerformLogRecord();
        Assert.Equal(1u, (uint)tl.GetPropertyValue(BacnetPropertyIdentifier.RecordsSinceNotification)!.Value.RawValue!);

        tl.PerformLogRecord();
        Assert.Equal(0u, (uint)tl.GetPropertyValue(BacnetPropertyIdentifier.RecordsSinceNotification)!.Value.RawValue!);
    }

    // Section 11 — Integration

    [Fact]
    public void TC11_1_FullLifecycle_StopWhenFullAndNotifications()
    {
        var ai = CreateAi(_database, 80, 1f);
        var tl = CreateTrendLog(80, ai.ObjectId);
        tl.SetProperty(BacnetPropertyIdentifier.BufferSize, BacnetValue.FromUnsigned(5));
        tl.SetProperty(BacnetPropertyIdentifier.StopWhenFull, BacnetValue.FromBoolean(true));
        tl.SetProperty(BacnetPropertyIdentifier.EventDetectionEnable, BacnetValue.FromBoolean(true));
        tl.SetProperty(BacnetPropertyIdentifier.NotificationThreshold, BacnetValue.FromUnsigned(2));
        tl.WriteProperty(BacnetPropertyIdentifier.RecordCount, BacnetValue.FromUnsigned(0));

        for (int i = 0; i < 5; i++)
        {
            ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(i));
            tl.PerformLogRecord();
        }

        Assert.False(tl.GetProperty<LogEnableProperty>().Value);
        Assert.Equal(4, tl.GetProperty<LogBufferProperty>().Records.Count(r => r.Value != null));
    }
}
