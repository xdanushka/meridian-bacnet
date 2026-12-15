using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Scheduling;
using Bacnet.Client.Exceptions;
using Bacnet.Core;
using Bacnet.Core.Enums;
using Xunit;

namespace Bacnet.IO.Tests;

/// <summary>
/// Tests mapped to bacnet-schedule-usecases-testcases.md sections.
/// </summary>
public class ScheduleUseCaseTests
{
    private readonly BacnetObjectDatabase _database;
    private readonly ScheduleObject _schedule;
    private readonly DeviceObject _device;

    public ScheduleUseCaseTests()
    {
        _database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 100);
        _database.AddOrUpdateObject(devId, "Test Device");
        _device = (DeviceObject)_database.GetObject(devId)!;

        var scheduleId = new BacnetObjectId(BacnetObjectType.Schedule, 1);
        _database.AddOrUpdateObject(scheduleId, "Test Schedule");
        _schedule = (ScheduleObject)_database.GetObject(scheduleId)!;
    }

    private void SetTime(DateTime dt) => _device.SynchronizeTime(dt, false);

    private void Evaluate() =>
        _schedule.Evaluate(_device.GetCurrentDeviceDateTime());

    private void SetupRealScheduleDefault(float value = 10f) =>
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, value));

    private static BacnetDailySchedule[] WeeklyForDay(int dayIndex, params BacnetTimeValue[] entries)
    {
        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
            weekly[i] = new BacnetDailySchedule(Array.Empty<BacnetTimeValue>());
        weekly[dayIndex] = new BacnetDailySchedule(entries);
        return weekly;
    }

    private static BacnetTimeValue Tv(int h, int m, float value) =>
        new(new BacnetTime((byte)h, (byte)m, 0, 0), new BacnetValue(BacnetApplicationTags.Real, value));

    private static BacnetTimeValue NullTv(int h, int m) =>
        new(new BacnetTime((byte)h, (byte)m, 0, 0), new BacnetValue(BacnetApplicationTags.Null, null));

    // Section 1 — Present_Value Calculation Engine

    [Fact]
    public void TC1_1_WeeklyScheduleOnly_ReturnsActiveValue()
    {
        SetupRealScheduleDefault(0f);
        var weekly = WeeklyForDay(0, Tv(8, 0, 1f), Tv(18, 0, 0f));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        SetTime(new DateTime(2026, 6, 22, 10, 0, 0)); // Monday
        Evaluate();
        Assert.Equal(1f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC1_2_BeforeFirstEntry_ReturnsScheduleDefault()
    {
        SetupRealScheduleDefault(99f);
        var weekly = WeeklyForDay(0, Tv(8, 0, 1f));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        SetTime(new DateTime(2026, 6, 22, 7, 0, 0));
        Evaluate();
        Assert.Equal(99f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC1_3_ExactlyAtTransition_ReturnsNewValue()
    {
        SetupRealScheduleDefault(0f);
        var weekly = WeeklyForDay(0, Tv(8, 0, 1f), Tv(18, 0, 2f));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        SetTime(new DateTime(2026, 6, 22, 18, 0, 0));
        Evaluate();
        Assert.Equal(2f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC1_4_ExceptionHigherPriorityOverridesWeekly()
    {
        SetupRealScheduleDefault(0f);
        var weekly = WeeklyForDay(0, Tv(8, 0, 20f));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        var special = new BacnetSpecialEvent(
            new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)),
            null,
            new List<BacnetTimeValue> { Tv(9, 0, 50f) },
            1);
        _schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { special }));

        SetTime(new DateTime(2026, 6, 22, 9, 30, 0));
        Evaluate();
        Assert.Equal(50f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC1_5_ExceptionNullFallsThroughToWeekly()
    {
        SetupRealScheduleDefault(5f);
        var weekly = WeeklyForDay(0, Tv(8, 0, 20f));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        var special = new BacnetSpecialEvent(
            new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)),
            null,
            new List<BacnetTimeValue> { NullTv(9, 0) },
            1);
        _schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { special }));

        SetTime(new DateTime(2026, 6, 22, 10, 0, 0));
        Evaluate();
        Assert.Equal(20f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC1_8_MultiExceptionNullCascade_UsesNextNonNullException()
    {
        SetupRealScheduleDefault(0f);
        var weekly = WeeklyForDay(0, Tv(8, 0, 20f));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        var events = new[]
        {
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)),
                null,
                new List<BacnetTimeValue> { NullTv(8, 0) },
                2),
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)),
                null,
                new List<BacnetTimeValue> { Tv(8, 0, 55f) },
                5)
        };
        _schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, events));

        SetTime(new DateTime(2026, 6, 22, 10, 0, 0));
        Evaluate();
        Assert.Equal(55f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC1_9_ThreeWayNullCascade_UsesThirdException()
    {
        SetupRealScheduleDefault(0f);
        var events = new[]
        {
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)), null,
                new List<BacnetTimeValue> { NullTv(8, 0) }, 1),
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)), null,
                new List<BacnetTimeValue> { NullTv(8, 0) }, 4),
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)), null,
                new List<BacnetTimeValue> { Tv(8, 0, 77f) }, 9)
        };
        _schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, events));
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 11f));

        SetTime(new DateTime(2026, 6, 22, 10, 0, 0));
        Evaluate();
        Assert.Equal(77f, (float)_schedule.PresentValue.RawValue!);
    }

    // Section 3 — Midnight behavior

    [Fact]
    public void TC3_1_ValueDoesNotCarryOverMidnightWithoutEntry()
    {
        SetupRealScheduleDefault(99f);
        var weekly = WeeklyForDay(0, Tv(10, 0, 1f));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        SetTime(new DateTime(2026, 6, 23, 0, 1, 0)); // Tuesday, no entries
        Evaluate();
        Assert.Equal(99f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC3_2_ExplicitMidnightEntryCarriesValue()
    {
        SetupRealScheduleDefault(0f);
        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
            weekly[i] = new BacnetDailySchedule(Array.Empty<BacnetTimeValue>());
        weekly[0] = new BacnetDailySchedule(new[] { Tv(10, 0, 1f) });
        weekly[1] = new BacnetDailySchedule(new[] { Tv(0, 0, 1f), Tv(22, 0, 0f) });
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        SetTime(new DateTime(2026, 6, 23, 1, 0, 0));
        Evaluate();
        Assert.Equal(1f, (float)_schedule.PresentValue.RawValue!);
    }

    // Section 4 — Weekly schedule semantics

    [Fact]
    public void TC4_2_DuplicateTimeRejected()
    {
        SetupRealScheduleDefault(1f);
        var weekly = WeeklyForDay(1, Tv(8, 0, 1f), Tv(8, 0, 2f));
        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            _schedule.WriteProperty(BacnetPropertyIdentifier.WeeklySchedule,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly)));
        Assert.Equal(BacnetErrorCode.DuplicateEntry, ex.ErrorCode);
    }

    [Fact]
    public void TC4_4_EmptyDayUsesScheduleDefault()
    {
        SetupRealScheduleDefault(42f);
        var weekly = WeeklyForDay(0, Tv(8, 0, 1f)); // only Monday populated
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        SetTime(new DateTime(2026, 6, 24, 12, 0, 0)); // Wednesday empty
        Evaluate();
        Assert.Equal(42f, (float)_schedule.PresentValue.RawValue!);
    }

    // Section 5 — Exception schedule

    [Fact]
    public void TC5_3_ExceptionPriorityWins()
    {
        SetupRealScheduleDefault(0f);
        var events = new[]
        {
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)), null,
                new List<BacnetTimeValue> { Tv(8, 0, 30f) }, 7),
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)), null,
                new List<BacnetTimeValue> { Tv(8, 0, 40f) }, 3)
        };
        _schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, events));
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 1f));

        SetTime(new DateTime(2026, 6, 22, 10, 0, 0));
        Evaluate();
        Assert.Equal(40f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC5_4_TiedPriorityLowerIndexWins()
    {
        SetupRealScheduleDefault(0f);
        var events = new[]
        {
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)), null,
                new List<BacnetTimeValue> { Tv(8, 0, 11f) }, 5),
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)), null,
                new List<BacnetTimeValue> { Tv(8, 0, 22f) }, 5)
        };
        _schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, events));
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 1f));

        SetTime(new DateTime(2026, 6, 22, 10, 0, 0));
        Evaluate();
        Assert.Equal(11f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC5_5_PartialDayNullFallsBackToWeekly()
    {
        SetupRealScheduleDefault(0f);
        var weekly = WeeklyForDay(0, Tv(8, 0, 20f));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        var special = new BacnetSpecialEvent(
            new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)),
            null,
            new List<BacnetTimeValue> { Tv(9, 0, 50f), NullTv(17, 0) },
            1);
        _schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { special }));

        SetTime(new DateTime(2026, 6, 22, 18, 0, 0));
        Evaluate();
        Assert.Equal(20f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC5_7_WeekNDayMatchesEveryMonday()
    {
        SetupRealScheduleDefault(0f);
        var weekNday = new BacnetWeekNDay(BacnetMonth.Any, BacnetWeekOfMonth.Any, BacnetDayOfWeek.Monday);
        var special = new BacnetSpecialEvent(
            new BacnetCalendarEntry(weekNday),
            null,
            new List<BacnetTimeValue> { Tv(0, 0, 88f) },
            1);
        _schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { special }));
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 1f));

        SetTime(new DateTime(2027, 3, 15, 12, 0, 0)); // Monday
        Evaluate();
        Assert.Equal(88f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC5_12_WeekNDayBeatsSpecificDateByPriority()
    {
        SetupRealScheduleDefault(0f);
        var events = new[]
        {
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)), null,
                new List<BacnetTimeValue> { Tv(8, 0, 10f) }, 10),
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetWeekNDay(BacnetMonth.Any, BacnetWeekOfMonth.Any, BacnetDayOfWeek.Monday)),
                null,
                new List<BacnetTimeValue> { Tv(8, 0, 30f) }, 3)
        };
        _schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, events));
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 1f));

        SetTime(new DateTime(2026, 6, 22, 12, 0, 0));
        Evaluate();
        Assert.Equal(30f, (float)_schedule.PresentValue.RawValue!);
    }

    // Section 6 — Effective period

    [Fact]
    public void TC6_7_FullyWildcardEffectivePeriodAlwaysActive()
    {
        SetupRealScheduleDefault(55f);
        var period = new BacnetDateRange(
            new BacnetDate(255, 255, 255, 255),
            new BacnetDate(255, 255, 255, 255));
        _schedule.SetProperty(BacnetPropertyIdentifier.EffectivePeriod,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, period));

        SetTime(new DateTime(2035, 1, 15, 12, 0, 0));
        Evaluate();
        Assert.Equal(55f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC6_8_RecurringEffectivePeriodJuneThroughAugust()
    {
        SetupRealScheduleDefault(0f);
        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
            weekly[i] = new BacnetDailySchedule(new[] { Tv(8, 0, 33f) });
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        var period = new BacnetDateRange(
            new BacnetDate(255, 6, 1, 255),
            new BacnetDate(255, 8, 31, 255));
        _schedule.SetProperty(BacnetPropertyIdentifier.EffectivePeriod,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, period));

        SetTime(new DateTime(2028, 7, 4, 10, 0, 0));
        Evaluate();
        Assert.Equal(33f, (float)_schedule.PresentValue.RawValue!);

        SetTime(new DateTime(2028, 9, 1, 10, 0, 0));
        Evaluate();
        Assert.Equal(0f, (float)_schedule.PresentValue.RawValue!);
    }

    // Section 8 — Out_Of_Service

    [Fact]
    public void TC8_2_OosManualPresentValueWritesToTargets()
    {
        var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, 5);
        _database.AddOrUpdateObject(avId, "Target");
        var av = _database.GetObject(avId)!;

        _schedule.SetProperty(BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new[] { new BacnetDeviceObjectPropertyReference(avId, BacnetPropertyIdentifier.PresentValue) }));
        _schedule.SetProperty(BacnetPropertyIdentifier.PriorityForWriting, BacnetValue.FromUnsigned(8));
        _schedule.SetProperty(BacnetPropertyIdentifier.OutOfService, BacnetValue.FromBoolean(true));
        _schedule.WriteProperty(BacnetPropertyIdentifier.PresentValue, new BacnetValue(BacnetApplicationTags.Real, 123f));

        var avPv = av.GetPropertyValue(BacnetPropertyIdentifier.PresentValue);
        Assert.Equal(123f, (float)avPv!.Value.RawValue!);
    }

    [Fact]
    public void TC8_4_OosFalseRecalculatesAndPushes()
    {
        SetupRealScheduleDefault(50f);
        _schedule.SetProperty(BacnetPropertyIdentifier.OutOfService, BacnetValue.FromBoolean(true));
        _schedule.WriteProperty(BacnetPropertyIdentifier.PresentValue, new BacnetValue(BacnetApplicationTags.Real, 999f));

        var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, 6);
        _database.AddOrUpdateObject(avId, "Target");
        var av = _database.GetObject(avId)!;
        _schedule.SetProperty(BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new[] { new BacnetDeviceObjectPropertyReference(avId, BacnetPropertyIdentifier.PresentValue) }));

        _schedule.SetProperty(BacnetPropertyIdentifier.OutOfService, BacnetValue.FromBoolean(false));
        SetTime(new DateTime(2026, 6, 22, 12, 0, 0));

        Assert.Equal(50f, (float)_schedule.PresentValue.RawValue!);
        var avPv = av.GetPropertyValue(BacnetPropertyIdentifier.PresentValue);
        Assert.Equal(50f, (float)avPv!.Value.RawValue!);
    }

    [Fact]
    public void TC8_5_StatusFlagsOutOfServiceTracksProperty()
    {
        _schedule.SetProperty(BacnetPropertyIdentifier.OutOfService, BacnetValue.FromBoolean(true));
        var flags = (BacnetBitString)_schedule.GetPropertyValue(BacnetPropertyIdentifier.StatusFlags)!.Value.RawValue!;
        Assert.True(flags[3]);

        _schedule.SetProperty(BacnetPropertyIdentifier.OutOfService, BacnetValue.FromBoolean(false));
        flags = (BacnetBitString)_schedule.GetPropertyValue(BacnetPropertyIdentifier.StatusFlags)!.Value.RawValue!;
        Assert.False(flags[3]);
    }

    // Section 9 — Reliability

    [Fact]
    public void TC9_1_MismatchedDatatypes_ConfigurationError()
    {
        SetupRealScheduleDefault(1f);
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Boolean, true));
        var weekly = WeeklyForDay(0, Tv(8, 0, 1f));
        _schedule.WriteProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        var reliability = (BacnetReliability)(uint)_schedule.GetPropertyValue(BacnetPropertyIdentifier.Reliability)!.Value.RawValue!;
        Assert.Equal(BacnetReliability.ConfigurationError, reliability);
    }

    [Fact]
    public void TC9_4_ReliabilityEvaluationInhibit_SuppressesFault()
    {
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Boolean, true));
        var weekly = WeeklyForDay(0, Tv(8, 0, 1f));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));
        _schedule.SetProperty(BacnetPropertyIdentifier.ReliabilityEvaluationInhibit, BacnetValue.FromBoolean(true));

        var reliability = (BacnetReliability)(uint)_schedule.GetPropertyValue(BacnetPropertyIdentifier.Reliability)!.Value.RawValue!;
        Assert.Equal(BacnetReliability.NoFaultDetected, reliability);
    }

    // Section 2 — Recalculation triggers

    [Fact]
    public void TC2_3_WeeklyWriteTriggersImmediateReevaluation()
    {
        SetupRealScheduleDefault(0f);
        SetTime(new DateTime(2026, 6, 22, 10, 0, 0));
        Evaluate();
        Assert.Equal(0f, (float)_schedule.PresentValue.RawValue!);

        var weekly = WeeklyForDay(0, Tv(8, 0, 44f));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        Assert.Equal(44f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC2_1_MidnightCrossing_UsesNewDaySchedule()
    {
        SetupRealScheduleDefault(99f);
        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
            weekly[i] = new BacnetDailySchedule(Array.Empty<BacnetTimeValue>());
        weekly[0] = new BacnetDailySchedule(new[] { Tv(22, 0, 0f) });
        weekly[1] = new BacnetDailySchedule(new[] { Tv(0, 0, 1f) });
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        SetTime(new DateTime(2026, 6, 22, 23, 30, 0)); // Monday OFF
        Evaluate();
        Assert.Equal(0f, (float)_schedule.PresentValue.RawValue!);

        SetTime(new DateTime(2026, 6, 23, 0, 30, 0)); // Tuesday ON via 00:00 entry
        Evaluate();
        Assert.Equal(1f, (float)_schedule.PresentValue.RawValue!);
    }

    // Section 5 — additional exception tests

    [Fact]
    public void TC5_2_CalendarReferenceActivatesOnListedDates()
    {
        SetupRealScheduleDefault(0f);
        var calId = new BacnetObjectId(BacnetObjectType.Calendar, 1);
        _database.AddOrUpdateObject(calId, "Holiday Calendar");
        var cal = _database.GetObject(calId)!;
        var entries = new[]
        {
            new BacnetCalendarEntry(new BacnetDate(126, 12, 25, 255)),
            new BacnetCalendarEntry(new BacnetDate(126, 1, 1, 255))
        };
        cal.SetProperty(BacnetPropertyIdentifier.DateList,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, entries));

        var special = new BacnetSpecialEvent(
            null,
            calId,
            new List<BacnetTimeValue> { Tv(0, 0, 100f) },
            1);
        _schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { special }));
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 5f));

        SetTime(new DateTime(2026, 12, 25, 12, 0, 0));
        Evaluate();
        Assert.Equal(100f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC5_6_ExceptionScheduleIndexZero_GrowsArray()
    {
        SetupRealScheduleDefault(1f);
        _schedule.WritePropertyAtIndex(BacnetPropertyIdentifier.ExceptionSchedule, 0,
            BacnetValue.FromUnsigned(3));

        var events = (BacnetSpecialEvent[])_schedule.GetPropertyValue(BacnetPropertyIdentifier.ExceptionSchedule)!.Value.RawValue!;
        Assert.Equal(3, events.Length);
        Assert.All(events, ev => Assert.Empty(ev.TimeValues));
    }

    [Fact]
    public void TC5_9_DuplicateExceptionTimeRejected()
    {
        SetupRealScheduleDefault(1f);
        var special = new BacnetSpecialEvent(
            new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)),
            null,
            new List<BacnetTimeValue> { Tv(9, 0, 1f), Tv(9, 0, 2f) },
            1);
        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            _schedule.WriteProperty(BacnetPropertyIdentifier.ExceptionSchedule,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { special })));
        Assert.Equal(BacnetErrorCode.DuplicateEntry, ex.ErrorCode);
    }

    // Section 6 — additional effective period tests

    [Fact]
    public void TC6_5_OpenStartSpecificEnd()
    {
        SetupRealScheduleDefault(77f);
        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
            weekly[i] = new BacnetDailySchedule(new[] { Tv(8, 0, 10f) });
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        var period = new BacnetDateRange(
            new BacnetDate(255, 255, 255, 255),
            new BacnetDate(126, 12, 31, 255));
        _schedule.SetProperty(BacnetPropertyIdentifier.EffectivePeriod,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, period));

        SetTime(new DateTime(2020, 1, 1, 12, 0, 0));
        Evaluate();
        Assert.Equal(10f, (float)_schedule.PresentValue.RawValue!);

        SetTime(new DateTime(2027, 1, 1, 12, 0, 0));
        Evaluate();
        Assert.Equal(77f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC6_6_SpecificStartOpenEnd()
    {
        SetupRealScheduleDefault(0f);
        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
            weekly[i] = new BacnetDailySchedule(new[] { Tv(8, 0, 66f) });
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        var period = new BacnetDateRange(
            new BacnetDate(126, 1, 1, 255),
            new BacnetDate(255, 255, 255, 255));
        _schedule.SetProperty(BacnetPropertyIdentifier.EffectivePeriod,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, period));

        SetTime(new DateTime(2025, 6, 1, 12, 0, 0));
        Evaluate();
        Assert.Equal(0f, (float)_schedule.PresentValue.RawValue!);

        SetTime(new DateTime(2030, 6, 1, 12, 0, 0));
        Evaluate();
        Assert.Equal(66f, (float)_schedule.PresentValue.RawValue!);
    }

    // Section 10 — Status flags

    [Fact]
    public void TC10_2_ConfigurationErrorSetsFaultBit()
    {
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Boolean, true));
        var weekly = WeeklyForDay(0, Tv(8, 0, 1f));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        var flags = (BacnetBitString)_schedule.GetPropertyValue(BacnetPropertyIdentifier.StatusFlags)!.Value.RawValue!;
        Assert.True(flags[1]); // FAULT
    }

    // Section 13 — integration

    [Fact]
    public void TC13_1_FullDayLifecycle_MidnightTransition()
    {
        SetupRealScheduleDefault(1f);
        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
            weekly[i] = new BacnetDailySchedule(Array.Empty<BacnetTimeValue>());
        weekly[0] = new BacnetDailySchedule(new[] { Tv(22, 0, 0f) });
        weekly[1] = new BacnetDailySchedule(new[] { Tv(0, 0, 1f) });
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, 20);
        _database.AddOrUpdateObject(avId, "Target");
        var av = _database.GetObject(avId)!;
        _schedule.SetProperty(BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new[] { new BacnetDeviceObjectPropertyReference(avId, BacnetPropertyIdentifier.PresentValue) }));

        SetTime(new DateTime(2026, 6, 22, 23, 0, 0));
        Evaluate();
        Assert.Equal(0f, (float)_schedule.PresentValue.RawValue!);

        SetTime(new DateTime(2026, 6, 23, 0, 30, 0));
        Evaluate();
        Assert.Equal(1f, (float)_schedule.PresentValue.RawValue!);
        Assert.Equal(1f, (float)av.GetPropertyValue(BacnetPropertyIdentifier.PresentValue)!.Value.RawValue!);
    }

    // Pure evaluator regression (TC1.7)

    [Fact]
    public void TC1_7_LatestOnOrBeforeCurrentTime()
    {
        SetupRealScheduleDefault(0f);
        var weekly = WeeklyForDay(0,
            Tv(8, 0, 1f),
            Tv(12, 0, 2f),
            Tv(18, 0, 3f));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        SetTime(new DateTime(2026, 6, 22, 14, 30, 0));
        Evaluate();
        Assert.Equal(2f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void WeeklyExplicitNullEntry_SetsPresentValueAndTargetToNull()
    {
        SetupRealScheduleDefault(99f);
        var weekly = WeeklyForDay(0, Tv(8, 0, 22f), NullTv(17, 0));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, 50);
        _database.AddOrUpdateObject(avId, "Target AV");
        var av = _database.GetObject(avId)!;
        _schedule.SetProperty(BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new[] { new BacnetDeviceObjectPropertyReference(avId, BacnetPropertyIdentifier.PresentValue) }));
        _schedule.SetProperty(BacnetPropertyIdentifier.PriorityForWriting, BacnetValue.FromUnsigned(8));

        SetTime(new DateTime(2026, 6, 22, 10, 0, 0));
        Evaluate();
        Assert.Equal(22f, (float)_schedule.PresentValue.RawValue!);

        SetTime(new DateTime(2026, 6, 22, 18, 0, 0));
        Evaluate();

        Assert.Equal(BacnetApplicationTags.Null, _schedule.PresentValue.Tag);
        Assert.Null(_schedule.PresentValue.RawValue);

        var priorityArray = av.GetPropertyValue(BacnetPropertyIdentifier.PriorityArray);
        Assert.NotNull(priorityArray);
        var array = (BacnetValue[])priorityArray!.Value.RawValue!;
        Assert.Equal(BacnetApplicationTags.Null, array[7].Tag);
    }

    [Fact]
    public void WeeklyNullOnDifferentDay_DoesNotApplyUntilThatDay()
    {
        SetupRealScheduleDefault(0f);
        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
            weekly[i] = new BacnetDailySchedule(Array.Empty<BacnetTimeValue>());
        weekly[4] = new BacnetDailySchedule(new[] { Tv(11, 25, 29.05f) }); // Friday
        weekly[5] = new BacnetDailySchedule(new[] { NullTv(11, 26) }); // Saturday
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        SetTime(new DateTime(2026, 7, 17, 11, 28, 0)); // Friday
        Evaluate();
        Assert.Equal(29.05f, (float)_schedule.PresentValue.RawValue!);

        SetTime(new DateTime(2026, 7, 18, 11, 27, 0)); // Saturday before null slot
        Evaluate();
        Assert.Equal(BacnetApplicationTags.Null, _schedule.PresentValue.Tag);

        SetTime(new DateTime(2026, 7, 18, 11, 28, 0)); // Saturday after null slot
        Evaluate();
        Assert.Equal(BacnetApplicationTags.Null, _schedule.PresentValue.Tag);
    }

    [Fact]
    public void StalePresentValue_RecoversOnNextEvaluation()
    {
        SetupRealScheduleDefault(99f);
        var weekly = WeeklyForDay(0, Tv(8, 0, 22f), NullTv(17, 0));
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        SetTime(new DateTime(2026, 6, 22, 18, 0, 0));
        Evaluate();
        Assert.Equal(BacnetApplicationTags.Null, _schedule.PresentValue.Tag);

        _schedule.PresentValue = new BacnetValue(BacnetApplicationTags.Real, 22f);
        Evaluate();
        Assert.Equal(BacnetApplicationTags.Null, _schedule.PresentValue.Tag);
    }
}
