using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Scheduling;
using Bacnet.Client.Exceptions;
using Bacnet.Client.Runtime;
using Bacnet.Core;
using Bacnet.Core.Enums;
using Xunit;

namespace Bacnet.IO.Tests;

/// <summary>
/// Edge-case and cross-cutting schedule tests (TC5.8, TC5.13–16, TC7.4, TC13.2–13.8).
/// </summary>
public class ScheduleEdgeIntegrationTests
{
    private readonly BacnetObjectDatabase _database;
    private readonly DeviceObject _device;
    private readonly BacnetObjectId _deviceId;

    public ScheduleEdgeIntegrationTests()
    {
        _database = new BacnetObjectDatabase(new BacnetObjectFactory());
        _deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        _database.AddOrUpdateObject(_deviceId, "Test Device");
        _device = (DeviceObject)_database.GetObject(_deviceId)!;
    }

    private ScheduleObject CreateSchedule(uint instance = 1)
    {
        var scheduleId = new BacnetObjectId(BacnetObjectType.Schedule, instance);
        _database.AddOrUpdateObject(scheduleId, $"Schedule {instance}");
        return (ScheduleObject)_database.GetObject(scheduleId)!;
    }

    private void SetTime(DateTime dt) => _device.SynchronizeTime(dt, false);

    private static BacnetTimeValue Tv(int h, int m, float value) =>
        new(new BacnetTime((byte)h, (byte)m, 0, 0), new BacnetValue(BacnetApplicationTags.Real, value));

    private static BacnetDailySchedule[] WeeklyAllDays(params BacnetTimeValue[] entries)
    {
        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
            weekly[i] = new BacnetDailySchedule(entries);
        return weekly;
    }

    // Section 5 — edge exception / calendar cases

    [Fact]
    public void TC5_8_DateRangeException_ActiveOnlyWithinInclusiveRange()
    {
        var schedule = CreateSchedule();
        schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 1f));

        var range = new BacnetDateRange(
            new BacnetDate(126, 7, 1, 255),
            new BacnetDate(126, 7, 5, 255));
        var special = new BacnetSpecialEvent(
            new BacnetCalendarEntry(range),
            null,
            new List<BacnetTimeValue> { Tv(0, 0, 55f) },
            1);
        schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { special }));

        SetTime(new DateTime(2026, 7, 3, 12, 0, 0));
        schedule.Evaluate(_device.GetCurrentDeviceDateTime());
        Assert.Equal(55f, (float)schedule.PresentValue.RawValue!);

        SetTime(new DateTime(2026, 7, 6, 12, 0, 0));
        schedule.Evaluate(_device.GetCurrentDeviceDateTime());
        Assert.Equal(1f, (float)schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC5_13_TiedPriorityDateRangeLowerIndexWinsOverDate()
    {
        var schedule = CreateSchedule();
        schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 0f));

        var events = new[]
        {
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDateRange(
                    new BacnetDate(126, 7, 1, 255),
                    new BacnetDate(126, 7, 10, 255))),
                null,
                new List<BacnetTimeValue> { Tv(8, 0, 11f) },
                5),
            new BacnetSpecialEvent(null, null, new List<BacnetTimeValue>(), 16),
            new BacnetSpecialEvent(null, null, new List<BacnetTimeValue>(), 16),
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDate(126, 7, 4, 255)),
                null,
                new List<BacnetTimeValue> { Tv(8, 0, 22f) },
                5)
        };
        schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, events));

        SetTime(new DateTime(2026, 7, 4, 10, 0, 0));
        schedule.Evaluate(_device.GetCurrentDeviceDateTime());
        Assert.Equal(11f, (float)schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC5_14_CalendarReferenceUnionMatchesOverlappingEntriesOnce()
    {
        var schedule = CreateSchedule();
        schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 0f));

        var calId = new BacnetObjectId(BacnetObjectType.Calendar, 1);
        _database.AddOrUpdateObject(calId, "Holiday Calendar");
        var cal = _database.GetObject(calId)!;
        cal.SetProperty(BacnetPropertyIdentifier.DateList, new BacnetValue(
            BacnetApplicationTags.ContextSpecificEncoded,
            new[]
            {
                new BacnetCalendarEntry(new BacnetDate(126, 7, 4, 255)),
                new BacnetCalendarEntry(new BacnetDateRange(
                    new BacnetDate(126, 7, 1, 255),
                    new BacnetDate(126, 7, 10, 255)))
            }));

        var special = new BacnetSpecialEvent(null, calId, new List<BacnetTimeValue> { Tv(0, 0, 50f) }, 1);
        schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { special }));

        SetTime(new DateTime(2026, 7, 4, 12, 0, 0));
        schedule.Evaluate(_device.GetCurrentDeviceDateTime());
        Assert.Equal(50f, (float)schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC5_15_TwoCalendarReferencesResolvedByPriorityAndIndex()
    {
        var schedule = CreateSchedule();
        schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 0f));

        var calA = new BacnetObjectId(BacnetObjectType.Calendar, 1);
        var calB = new BacnetObjectId(BacnetObjectType.Calendar, 2);
        _database.AddOrUpdateObject(calA, "Cal A");
        _database.AddOrUpdateObject(calB, "Cal B");

        _database.GetObject(calA)!.SetProperty(BacnetPropertyIdentifier.DateList,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new[] { new BacnetCalendarEntry(new BacnetDate(126, 7, 4, 255)) }));
        _database.GetObject(calB)!.SetProperty(BacnetPropertyIdentifier.DateList,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new[] { new BacnetCalendarEntry(new BacnetDate(126, 7, 4, 255)) }));

        var events = new[]
        {
            new BacnetSpecialEvent(null, calA, new List<BacnetTimeValue> { Tv(8, 0, 40f) }, 3),
            new BacnetSpecialEvent(null, calB, new List<BacnetTimeValue> { Tv(8, 0, 60f) }, 7)
        };
        schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, events));

        SetTime(new DateTime(2026, 7, 4, 10, 0, 0));
        schedule.Evaluate(_device.GetCurrentDeviceDateTime());
        Assert.Equal(40f, (float)schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void TC5_16_SpecificDateDoesNotBeatWeekNDayWithoutPriority()
    {
        var schedule = CreateSchedule();
        schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 0f));

        // 2026-07-06 is a Monday
        var events = new[]
        {
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetWeekNDay(BacnetMonth.Any, BacnetWeekOfMonth.Any, BacnetDayOfWeek.Monday)),
                null,
                new List<BacnetTimeValue> { Tv(8, 0, 30f) },
                2),
            new BacnetSpecialEvent(
                new BacnetCalendarEntry(new BacnetDate(126, 7, 6, 1)),
                null,
                new List<BacnetTimeValue> { Tv(8, 0, 10f) },
                8)
        };
        schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, events));

        SetTime(new DateTime(2026, 7, 6, 12, 0, 0));
        schedule.Evaluate(_device.GetCurrentDeviceDateTime());
        Assert.Equal(30f, (float)schedule.PresentValue.RawValue!);
    }

    // Section 7 — local-only references

    [Fact]
    public void TC7_4_LocalOnlyMode_RejectsRemoteDeviceReference()
    {
        _database.ScheduleReferencesLocalOnly = true;
        var schedule = CreateSchedule();
        schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 1f));

        var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        var remoteRef = new BacnetDeviceObjectPropertyReference(
            new BacnetObjectId(BacnetObjectType.Device, 200),
            avId,
            BacnetPropertyIdentifier.PresentValue);

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            schedule.WriteProperty(
                BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { remoteRef })));

        Assert.Equal(BacnetErrorCode.OptionalFunctionalityNotSupported, ex.ErrorCode);
    }

    [Fact]
    public void TC7_4_LocalOnlyMode_AllowsSameDeviceReference()
    {
        _database.ScheduleReferencesLocalOnly = true;
        var schedule = CreateSchedule();
        schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 1f));

        var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        _database.AddOrUpdateObject(avId, "Local AV");

        var localRef = new BacnetDeviceObjectPropertyReference(
            _deviceId,
            avId,
            BacnetPropertyIdentifier.PresentValue);

        schedule.WriteProperty(
            BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { localRef }));
    }

    // Section 13 — integration scenarios

    [Fact]
    public void TC13_2_TwoSchedulesShareHolidayCalendar()
    {
        var calId = new BacnetObjectId(BacnetObjectType.Calendar, 10);
        _database.AddOrUpdateObject(calId, "Shared Holiday");
        _database.GetObject(calId)!.SetProperty(BacnetPropertyIdentifier.DateList,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new[] { new BacnetCalendarEntry(new BacnetDate(126, 12, 25, 255)) }));

        var scheduleA = CreateSchedule(1);
        var scheduleB = CreateSchedule(2);

        foreach (var schedule in new[] { scheduleA, scheduleB })
        {
            schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 5f));
            schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, WeeklyAllDays(Tv(8, 0, 20f))));
            schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[]
                {
                    new BacnetSpecialEvent(null, calId, new List<BacnetTimeValue> { Tv(0, 0, 0f) }, 1)
                }));
        }

        SetTime(new DateTime(2026, 12, 25, 12, 0, 0));
        scheduleA.Evaluate(_device.GetCurrentDeviceDateTime());
        scheduleB.Evaluate(_device.GetCurrentDeviceDateTime());

        Assert.Equal(0f, (float)scheduleA.PresentValue.RawValue!);
        Assert.Equal(0f, (float)scheduleB.PresentValue.RawValue!);
    }

    [Fact]
    public void TC13_3_OosToggleControlsTargetWrites()
    {
        var schedule = CreateSchedule();
        var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, 20);
        _database.AddOrUpdateObject(avId, "Target");
        var av = _database.GetObject(avId)!;

        schedule.SetProperty(BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new[] { new BacnetDeviceObjectPropertyReference(avId, BacnetPropertyIdentifier.PresentValue) }));
        schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 50f));
        schedule.SetProperty(BacnetPropertyIdentifier.OutOfService, BacnetValue.FromBoolean(true));
        schedule.WriteProperty(BacnetPropertyIdentifier.PresentValue, new BacnetValue(BacnetApplicationTags.Real, 99f));

        Assert.Equal(99f, (float)av.GetPropertyValue(BacnetPropertyIdentifier.PresentValue)!.Value.RawValue!);

        schedule.SetProperty(BacnetPropertyIdentifier.OutOfService, BacnetValue.FromBoolean(false));
        SetTime(new DateTime(2026, 6, 22, 12, 0, 0));

        Assert.Equal(50f, (float)schedule.PresentValue.RawValue!);
        Assert.Equal(50f, (float)av.GetPropertyValue(BacnetPropertyIdentifier.PresentValue)!.Value.RawValue!);
    }

    [Fact]
    public void TC13_4_EffectivePeriodHandoffBetweenSchedules()
    {
        var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, 30);
        _database.AddOrUpdateObject(avId, "Shared Target");
        var av = _database.GetObject(avId)!;
        var targetRef = new BacnetDeviceObjectPropertyReference(avId, BacnetPropertyIdentifier.PresentValue);

        var summer = CreateSchedule(1);
        summer.SetProperty(BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { targetRef }));
        summer.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 100f));
        summer.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, WeeklyAllDays(Tv(0, 0, 100f))));
        summer.SetProperty(BacnetPropertyIdentifier.EffectivePeriod,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetDateRange(new BacnetDate(255, 6, 1, 255), new BacnetDate(255, 8, 31, 255))));

        var winter = CreateSchedule(2);
        winter.SetProperty(BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { targetRef }));
        winter.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 200f));
        winter.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, WeeklyAllDays(Tv(0, 0, 200f))));
        winter.SetProperty(BacnetPropertyIdentifier.EffectivePeriod,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetDateRange(new BacnetDate(255, 9, 1, 255), new BacnetDate(255, 5, 31, 255))));

        SetTime(new DateTime(2026, 8, 15, 12, 0, 0));
        summer.ForceReevaluate(_device.GetCurrentDeviceDateTime());
        Assert.Equal(100f, (float)av.GetPropertyValue(BacnetPropertyIdentifier.PresentValue)!.Value.RawValue!);

        SetTime(new DateTime(2026, 9, 1, 0, 30, 0));
        winter.ForceReevaluate(_device.GetCurrentDeviceDateTime());
        Assert.Equal(200f, (float)av.GetPropertyValue(BacnetPropertyIdentifier.PresentValue)!.Value.RawValue!);
    }

    [Fact]
    public void TC13_5_PriorityArbitrationStressTest()
    {
        var schedule = CreateSchedule();
        schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 0f));
        schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, WeeklyAllDays(Tv(8, 0, 5f))));

        var mondayWeekN = new BacnetSpecialEvent(
            new BacnetCalendarEntry(new BacnetWeekNDay(BacnetMonth.Any, BacnetWeekOfMonth.Any, BacnetDayOfWeek.Monday)),
            null,
            new List<BacnetTimeValue> { Tv(8, 0, 70f) },
            4);
        var specificDate = new BacnetSpecialEvent(
            new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)),
            null,
            new List<BacnetTimeValue> { Tv(8, 0, 90f) },
            6);
        var highPriorityDate = new BacnetSpecialEvent(
            new BacnetCalendarEntry(new BacnetDate(126, 6, 22, 1)),
            null,
            new List<BacnetTimeValue> { Tv(8, 0, 80f) },
            2);

        schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new[] { mondayWeekN, specificDate, highPriorityDate }));

        var cases = new (DateTime When, float Expected)[]
        {
            (new DateTime(2026, 6, 22, 10, 0, 0), 80f), // Monday: priority 2 beats 4 and 6
            (new DateTime(2026, 6, 23, 10, 0, 0), 5f),  // Tuesday: weekly only
            (new DateTime(2026, 6, 29, 10, 0, 0), 70f)  // Next Monday: WeekNDay
        };

        foreach (var (when, expected) in cases)
        {
            SetTime(when);
            schedule.Evaluate(_device.GetCurrentDeviceDateTime());
            Assert.Equal(expected, (float)schedule.PresentValue.RawValue!);
        }
    }

    [Fact]
    public void TC13_6_EmptyScheduleConfiguration_FlagsReliabilityError()
    {
        var schedule = CreateSchedule();
        var reliability = (BacnetReliability)(uint)schedule
            .GetPropertyValue(BacnetPropertyIdentifier.Reliability)!.Value.RawValue!;
        Assert.Equal(BacnetReliability.ConfigurationError, reliability);
    }

    [Fact]
    public void TC13_7_DuplicateEntryRejectedIndependentlyForWeeklyAndException()
    {
        var schedule = CreateSchedule();
        schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 1f));

        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
            weekly[i] = new BacnetDailySchedule(Array.Empty<BacnetTimeValue>());
        weekly[1] = new BacnetDailySchedule(new[] { Tv(8, 0, 1f), Tv(8, 0, 2f) });

        var weeklyEx = Assert.Throws<BacnetPropertyWriteException>(() =>
            schedule.WriteProperty(BacnetPropertyIdentifier.WeeklySchedule,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly)));
        Assert.Equal(BacnetErrorCode.DuplicateEntry, weeklyEx.ErrorCode);

        var exceptionEx = Assert.Throws<BacnetPropertyWriteException>(() =>
            schedule.WriteProperty(BacnetPropertyIdentifier.ExceptionSchedule,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[]
                {
                    new BacnetSpecialEvent(
                        new BacnetCalendarEntry(new BacnetDate(126, 1, 1, 255)),
                        null,
                        new List<BacnetTimeValue> { Tv(9, 0, 1f), Tv(9, 0, 2f) },
                        1)
                })));
        Assert.Equal(BacnetErrorCode.DuplicateEntry, exceptionEx.ErrorCode);
    }

    [Fact]
    public void TC13_8_PartialWriteFailureDoesNotStopRemainingTargets()
    {
        var schedule = CreateSchedule();
        schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 1f));

        var targets = new List<BacnetObjectId>();
        for (uint i = 1; i <= 10; i++)
        {
            var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, i);
            _database.AddOrUpdateObject(avId, $"AV {i}");
            targets.Add(avId);
        }

        var refs = targets
            .Select(id => new BacnetDeviceObjectPropertyReference(id, BacnetPropertyIdentifier.PresentValue))
            .ToArray();
        schedule.SetProperty(BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, refs));

        var flakyWriter = new FlakyScheduleTargetWriter(_database, _deviceId, failureRatePercent: 30, seed: 42);
        _database.ScheduleTargetWriter = flakyWriter;

        for (int transition = 0; transition < 100; transition++)
        {
            var value = 10f + transition;
            schedule.SetProperty(
                BacnetPropertyIdentifier.ScheduleDefault,
                new BacnetValue(BacnetApplicationTags.Real, value));
        }

        Assert.Equal(100 * 10, flakyWriter.TotalAttempts);
        Assert.True(flakyWriter.SuccessCount > 0);
        Assert.True(flakyWriter.FailureCount > 0);
        Assert.Equal(flakyWriter.TotalAttempts, flakyWriter.SuccessCount + flakyWriter.FailureCount);
        Assert.Equal(109f, (float)schedule.PresentValue.RawValue!);

        foreach (var avId in targets)
        {
            var pv = _database.GetObject(avId)!.GetPropertyValue(BacnetPropertyIdentifier.PresentValue);
            Assert.NotNull(pv);
            Assert.True((float)pv.Value.RawValue! >= 10f);
        }
    }

    private sealed class FlakyScheduleTargetWriter : IScheduleTargetWriter
    {
        private readonly BacnetObjectDatabase _database;
        private readonly BacnetObjectId _localDeviceId;
        private readonly Random _random;

        public FlakyScheduleTargetWriter(
            BacnetObjectDatabase database,
            BacnetObjectId localDeviceId,
            int failureRatePercent,
            int seed)
        {
            _database = database;
            _localDeviceId = localDeviceId;
            _random = new Random(seed);
            FailureRatePercent = failureRatePercent;
        }

        public int FailureRatePercent { get; }
        public int TotalAttempts { get; private set; }
        public int SuccessCount { get; private set; }
        public int FailureCount { get; private set; }

        public void WriteToTargets(
            BacnetDeviceObjectPropertyReference[] targets,
            BacnetValue value,
            uint priority)
        {
            foreach (var target in targets)
            {
                TotalAttempts++;
                try
                {
                    if (_random.Next(100) < FailureRatePercent)
                        throw new InvalidOperationException("Simulated write failure.");

                    var targetObj = _database.GetObject(target.ObjectIdentifier);
                    if (targetObj == null)
                    {
                        FailureCount++;
                        continue;
                    }

                    targetObj.WriteProperty(target.PropertyIdentifier, value, priority);
                    SuccessCount++;
                }
                catch
                {
                    FailureCount++;
                }
            }
        }
    }
}
