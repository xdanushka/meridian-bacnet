using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Enums;
using Bacnet.Core.Services;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Runtime;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class ScheduleTests
{
    private readonly BacnetObjectDatabase _database;
    private readonly ScheduleObject _schedule;
    private readonly DeviceObject _device;

    public ScheduleTests()
    {
        _database = new BacnetObjectDatabase(new BacnetObjectFactory());
        _database.RuntimeScheduler = new ObjectRuntimeScheduler(_database);
        _database.RuntimeScheduler.Start();
        
        var devId = new BacnetObjectId(BacnetObjectType.Device, 100);
        _database.AddOrUpdateObject(devId, "Test Device");
        _device = (DeviceObject)_database.GetObject(devId)!;

        var scheduleId = new BacnetObjectId(BacnetObjectType.Schedule, 1);
        _database.AddOrUpdateObject(scheduleId, "Test Schedule");
        _schedule = (ScheduleObject)_database.GetObject(scheduleId)!;
    }

    private void SetDeviceTime(DateTime dt)
    {
        _device.SynchronizeTime(dt, false);
    }

    private void InvokeEvaluate()
    {
        var devObj = _database.GetAllObjects().OfType<DeviceObject>().FirstOrDefault();
        var now = devObj?.GetCurrentDeviceDateTime() ?? DateTime.Now;
        _schedule.Evaluate(now);
    }

    [Fact]
    public void Test_DefaultValue_WhenNoActiveSchedule()
    {
        // Setup default value
        var defaultValue = new BacnetValue(BacnetApplicationTags.Real, 21.0f);
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, defaultValue);

        // Outside effective period (start/end dates are 255/wildcard by default, so let's set a concrete range)
        var startDate = new BacnetDate(126, 1, 1, 255); // 2026-01-01
        var endDate = new BacnetDate(126, 12, 31, 255); // 2026-12-31
        _schedule.SetProperty(BacnetPropertyIdentifier.EffectivePeriod, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new BacnetDateRange(startDate, endDate)));

        // Set device time to 2025 (outside period)
        SetDeviceTime(new DateTime(2025, 6, 1, 12, 0, 0));
        InvokeEvaluate();

        Assert.Equal(21.0f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void Test_WeeklySchedule_Evaluation()
    {
        // Setup default value
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 18.0f));

        // Weekly schedule: Wednesday has:
        // 08:00:00 -> 22.0f
        // 17:00:00 -> 19.0f
        var wednesdayDaily = new BacnetDailySchedule(new List<BacnetTimeValue>
        {
            new BacnetTimeValue(new BacnetTime(8, 0, 0, 0), new BacnetValue(BacnetApplicationTags.Real, 22.0f)),
            new BacnetTimeValue(new BacnetTime(17, 0, 0, 0), new BacnetValue(BacnetApplicationTags.Real, 19.0f))
        });

        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
        {
            weekly[i] = i == 2 // Wednesday is index 2 (1-based dayOfWeek: Wed is 3, index in weekly array: dayOfWeek-1 = 2)
                ? wednesdayDaily
                : new BacnetDailySchedule(Array.Empty<BacnetTimeValue>());
        }

        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        // Let's test 3 points on a Wednesday (2026-06-24 is a Wednesday)
        
        // 1. Wednesday 07:59 -> Should evaluate to default (18.0f)
        SetDeviceTime(new DateTime(2026, 6, 24, 7, 59, 59));
        InvokeEvaluate();
        Assert.Equal(18.0f, (float)_schedule.PresentValue.RawValue!);

        // 2. Wednesday 08:01 -> Should evaluate to 22.0f
        SetDeviceTime(new DateTime(2026, 6, 24, 8, 1, 0));
        InvokeEvaluate();
        Assert.Equal(22.0f, (float)_schedule.PresentValue.RawValue!);

        // 3. Wednesday 18:00 -> Should evaluate to 19.0f
        SetDeviceTime(new DateTime(2026, 6, 24, 18, 0, 0));
        InvokeEvaluate();
        Assert.Equal(19.0f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void Test_ExceptionSchedule_OverridesWeeklySchedule()
    {
        // Weekly schedule: Wednesday 08:00 -> 22.0f
        var wednesdayDaily = new BacnetDailySchedule(new List<BacnetTimeValue>
        {
            new BacnetTimeValue(new BacnetTime(8, 0, 0, 0), new BacnetValue(BacnetApplicationTags.Real, 22.0f))
        });
        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++) weekly[i] = i == 2 ? wednesdayDaily : new BacnetDailySchedule(Array.Empty<BacnetTimeValue>());
        _schedule.SetProperty(BacnetPropertyIdentifier.WeeklySchedule, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly));

        // Special Event on 2026-06-24 (Wednesday): 07:00 -> 25.0f
        var eventDate = new BacnetCalendarEntry(new BacnetDate(126, 6, 24, 3)); // 2026-06-24 (Wed)
        var specialEvent = new BacnetSpecialEvent(
            eventDate,
            null,
            new List<BacnetTimeValue> { new BacnetTimeValue(new BacnetTime(7, 0, 0, 0), new BacnetValue(BacnetApplicationTags.Real, 25.0f)) },
            1 // high priority
        );

        _schedule.SetProperty(BacnetPropertyIdentifier.ExceptionSchedule, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { specialEvent }));

        // Device time: 2026-06-24 07:30
        SetDeviceTime(new DateTime(2026, 6, 24, 7, 30, 0));
        InvokeEvaluate();

        // Exception schedule value (25.0f) should be active, overriding weekly schedule (not yet active or overridden)
        Assert.Equal(25.0f, (float)_schedule.PresentValue.RawValue!);

        // Device time: 2026-06-24 08:30
        SetDeviceTime(new DateTime(2026, 6, 24, 8, 30, 0));
        InvokeEvaluate();

        // Special Event value (25.0f) is still active since it has higher priority/precedence for this day
        Assert.Equal(25.0f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void Test_TargetWriteBack_WithPriority()
    {
        // 1. Create a target Analog Value object
        var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, 10);
        _database.AddOrUpdateObject(avId, "Target AV");
        var avObj = _database.GetObject(avId)!;

        // 2. Set List_Of_Object_Property_References and Priority_For_Writing
        var targetRef = new BacnetDeviceObjectPropertyReference(avId, BacnetPropertyIdentifier.PresentValue);
        _schedule.SetProperty(BacnetPropertyIdentifier.ListOfObjectPropertyReferences, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { targetRef }));
        _schedule.SetProperty(BacnetPropertyIdentifier.PriorityForWriting, BacnetValue.FromUnsigned(8));

        // 3. Setup default value on schedule
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 15.5f));

        // 4. Evaluate to trigger write
        SetDeviceTime(new DateTime(2026, 6, 24, 12, 0, 0));
        InvokeEvaluate();

        // Verify PresentValue of Schedule
        Assert.Equal(15.5f, (float)_schedule.PresentValue.RawValue!);

        // Verify PresentValue of Target AV Object
        var avPresentVal = avObj.GetPropertyValue(BacnetPropertyIdentifier.PresentValue);
        Assert.NotNull(avPresentVal);
        Assert.Equal(15.5f, (float)avPresentVal.Value.RawValue!);

        // Verify the value was written to Priority 8 in Priority Array
        var avPriorityArray = avObj.GetPropertyValue(BacnetPropertyIdentifier.PriorityArray);
        Assert.NotNull(avPriorityArray);
        var array = (BacnetValue[])avPriorityArray.Value.RawValue!;
        Assert.Equal(15.5f, (float)array[7].RawValue!); // Index 7 is priority 8 (1-based index)
    }

    [Fact]
    public void Test_OutOfService_PreventsEvaluation()
    {
        // Setup default value
        _schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 20.0f));

        // Set Out_Of_Service = true
        _schedule.SetProperty(BacnetPropertyIdentifier.OutOfService, BacnetValue.FromBoolean(true));

        // Write manual value to PresentValue (since Out_Of_Service is true, SchedulePresentValueProperty allows it)
        _schedule.SetProperty(BacnetPropertyIdentifier.PresentValue, new BacnetValue(BacnetApplicationTags.Real, 99.0f));

        // Evaluate schedule
        SetDeviceTime(new DateTime(2026, 6, 24, 12, 0, 0));
        InvokeEvaluate();

        // PresentValue should remain manual value (99.0f) and not get overridden by 20.0f
        Assert.Equal(99.0f, (float)_schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void ListOfObjectPropertyReferences_ReadPropertyAck_RoundTrip_ShouldWork()
    {
        var avId1 = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        var piId = new BacnetObjectId(BacnetObjectType.PositiveIntegerValue, 56);
        var devId = new BacnetObjectId(BacnetObjectType.Device, 102);

        var refs = new[]
        {
            new BacnetDeviceObjectPropertyReference(avId1, BacnetPropertyIdentifier.PresentValue),
            new BacnetDeviceObjectPropertyReference(devId, piId, BacnetPropertyIdentifier.PresentValue, 1),
            new BacnetDeviceObjectPropertyReference(avId1, BacnetPropertyIdentifier.PriorityArray, 8),
            new BacnetDeviceObjectPropertyReference(devId, piId, BacnetPropertyIdentifier.Reliability),
        };

        _schedule.SetProperty(
            BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, refs));

        var ack = new BacnetConfirmedServiceAck.ReadProperty(
            _schedule.ObjectId,
            BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
            _schedule.GetProperty(BacnetPropertyIdentifier.ListOfObjectPropertyReferences)!.GetValue());

        var buffer = new byte[4096];
        var writer = new BacnetWriter(buffer);
        Assert.True(ReadPropertyAck.TryEncode(ref writer, ack));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(ReadPropertyAck.TryDecode(ref reader, out var decoded));
        Assert.NotNull(decoded);

        var roundTrip = decoded!.PropertyValue.RawValue as BacnetDeviceObjectPropertyReference[];
        Assert.NotNull(roundTrip);
        Assert.Equal(refs.Length, roundTrip!.Length);
        for (int i = 0; i < refs.Length; i++)
        {
            Assert.Equal(refs[i], roundTrip[i]);
        }
    }

    [Fact]
    public void Test_ListOfObjectPropertyReferences_EliminatesDuplicates()
    {
        var avId1 = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        var avId2 = new BacnetObjectId(BacnetObjectType.AnalogValue, 2);

        var ref1 = new BacnetDeviceObjectPropertyReference(avId1, BacnetPropertyIdentifier.PresentValue);
        var ref2 = new BacnetDeviceObjectPropertyReference(avId1, BacnetPropertyIdentifier.PresentValue); // Duplicate of ref1
        var ref3 = new BacnetDeviceObjectPropertyReference(avId2, BacnetPropertyIdentifier.PresentValue);

        var prop = new ListOfObjectPropertyReferencesProperty(_schedule, new[] { ref1, ref2, ref3, ref1 });

        // Constructor deduplication check
        Assert.Equal(2, prop.Value.Length);
        Assert.Contains(ref1, prop.Value);
        Assert.Contains(ref3, prop.Value);

        // SetValue deduplication check
        prop.SetValue(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { ref3, ref3, ref1 }));
        Assert.Equal(2, prop.Value.Length);
        Assert.Equal(ref3, prop.Value[0]);
        Assert.Equal(ref1, prop.Value[1]);

        // Value property setter deduplication check
        prop.Value = new[] { ref1, ref1, ref1 };
        Assert.Single(prop.Value);
        Assert.Equal(ref1, prop.Value[0]);

        // GetFormattedValue check
        var formatted = prop.GetFormattedValue() as Bacnet.Client.Database.Properties.FormattedValueResult;
        Assert.NotNull(formatted);
        var valueArray = formatted.Value as object[];
        Assert.NotNull(valueArray);
        Assert.Single(valueArray);
        
        // SetValueFromJson check
        string json = "[{\"deviceIdentifier\":102,\"objectIdentifier\":{\"type\":2,\"instance\":2},\"propertyIdentifier\":{\"value\":85,\"name\":\"PresentValue\"},\"propertyArrayIndex\":1}]";
        prop.SetValueFromJson(json);
        Assert.Single(prop.Value);
        Assert.Equal(avId2, prop.Value[0].ObjectIdentifier);
        Assert.Equal(BacnetPropertyIdentifier.PresentValue, prop.Value[0].PropertyIdentifier);
        Assert.Equal(1u, prop.Value[0].PropertyArrayIndex);
        Assert.NotNull(prop.Value[0].DeviceIdentifier);
        Assert.Equal(102u, prop.Value[0].DeviceIdentifier.Value.Instance);
    }

    [Fact]
    public void WeeklySchedule_RoundtripEncodingDecoding_ShouldWork()
    {
        var wednesdayDaily = new BacnetDailySchedule(new List<BacnetTimeValue>
        {
            new BacnetTimeValue(new BacnetTime(8, 0, 0, 0), new BacnetValue(BacnetApplicationTags.Real, 22.0f)),
            new BacnetTimeValue(new BacnetTime(17, 0, 0, 0), new BacnetValue(BacnetApplicationTags.Real, 19.0f))
        });

        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
        {
            weekly[i] = i == 2
                ? wednesdayDaily
                : new BacnetDailySchedule(Array.Empty<BacnetTimeValue>());
        }

        var value = new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, weekly);

        // Encode using BacnetValueCodec
        var buffer = new byte[2048];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetValueCodec.TryWriteApplicationValue(ref writer, value));

        var encodedBytes = buffer.AsSpan(0, writer.WrittenBytes);

        // Decode using BacnetContextValueCodec
        var reader = new BacnetReader(encodedBytes);
        var success = BacnetContextValueCodec.TryDecode(ref reader, BacnetPropertyIdentifier.WeeklySchedule, out var decodedValue);
        Assert.True(success);
        Assert.NotNull(decodedValue);
        var decodedWeekly = decodedValue.Value.RawValue as BacnetDailySchedule[];
        Assert.NotNull(decodedWeekly);
        Assert.Equal(7, decodedWeekly.Length);
        
        Assert.Equal(2, decodedWeekly[2].DaySchedule.Count);
        Assert.Equal(new BacnetTime(8, 0, 0, 0), decodedWeekly[2].DaySchedule[0].Time);
        Assert.Equal(22.0f, (float)decodedWeekly[2].DaySchedule[0].Value.RawValue!);
    }

    [Fact]
    public void WeeklySchedule_FlatDecoding_ShouldWork()
    {
        var wednesdayDaily = new BacnetDailySchedule(new List<BacnetTimeValue>
        {
            new BacnetTimeValue(new BacnetTime(8, 0, 0, 0), new BacnetValue(BacnetApplicationTags.Real, 22.0f))
        });

        var weekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
        {
            weekly[i] = i == 2 ? wednesdayDaily : new BacnetDailySchedule(Array.Empty<BacnetTimeValue>());
        }

        // Encode FLATly (without index wrappers)
        var buffer = new byte[2048];
        var writer = new BacnetWriter(buffer);
        for (int i = 0; i < 7; i++)
        {
            Assert.True(BacnetDailyScheduleCodec.TryEncode(ref writer, weekly[i]));
        }

        var encodedBytes = buffer.AsSpan(0, writer.WrittenBytes);

        // Decode
        var reader = new BacnetReader(encodedBytes);
        var success = BacnetContextValueCodec.TryDecode(ref reader, BacnetPropertyIdentifier.WeeklySchedule, out var decodedValue);
        Assert.True(success);
        Assert.NotNull(decodedValue);
        var decodedWeekly = decodedValue.Value.RawValue as BacnetDailySchedule[];
        Assert.NotNull(decodedWeekly);
        Assert.Equal(7, decodedWeekly.Length);
        Assert.Single(decodedWeekly[2].DaySchedule);
        Assert.Equal(22.0f, (float)decodedWeekly[2].DaySchedule[0].Value.RawValue!);
    }

    [Fact]
    public void ExceptionSchedule_RoundtripEncodingDecoding_ShouldWork()
    {
        var eventDate = new BacnetCalendarEntry(new BacnetDate(126, 6, 24, 3));
        var originalEvents = new[]
        {
            new BacnetSpecialEvent(
                eventDate,
                null,
                new List<BacnetTimeValue> { new BacnetTimeValue(new BacnetTime(7, 0, 0, 0), new BacnetValue(BacnetApplicationTags.Real, 25.0f)) },
                1
            )
        };

        var value = new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, originalEvents);

        // Encode
        var buffer = new byte[2048];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetValueCodec.TryWriteApplicationValue(ref writer, value));

        var encodedBytes = buffer.AsSpan(0, writer.WrittenBytes);

        // Decode
        var reader = new BacnetReader(encodedBytes);
        var success = BacnetContextValueCodec.TryDecode(ref reader, BacnetPropertyIdentifier.ExceptionSchedule, out var decodedValue);
        Assert.True(success);
        Assert.NotNull(decodedValue);
        var decodedEvents = decodedValue.Value.RawValue as BacnetSpecialEvent[];
        Assert.NotNull(decodedEvents);
        Assert.Single(decodedEvents);
        Assert.Equal(1u, decodedEvents[0].Priority);
    }

    [Fact]
    public void ExceptionSchedule_FlatDecoding_ShouldWork()
    {
        var eventDate = new BacnetCalendarEntry(new BacnetDate(126, 6, 24, 3));
        var originalEvent = new BacnetSpecialEvent(
            eventDate,
            null,
            new List<BacnetTimeValue> { new BacnetTimeValue(new BacnetTime(7, 0, 0, 0), new BacnetValue(BacnetApplicationTags.Real, 25.0f)) },
            1
        );

        // Encode FLATly
        var buffer = new byte[2048];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetSpecialEventCodec.TryEncode(ref writer, originalEvent));

        var encodedBytes = buffer.AsSpan(0, writer.WrittenBytes);

        // Decode
        var reader = new BacnetReader(encodedBytes);
        var success = BacnetContextValueCodec.TryDecode(ref reader, BacnetPropertyIdentifier.ExceptionSchedule, out var decodedValue);
        Assert.True(success);
        Assert.NotNull(decodedValue);
        var decodedEvents = decodedValue.Value.RawValue as BacnetSpecialEvent[];
        Assert.NotNull(decodedEvents);
        Assert.Single(decodedEvents);
        Assert.Equal(1u, decodedEvents[0].Priority);
    }

    [Fact]
    public void WeeklySchedule_Wrapped0BasedDecoding_ShouldWork()
    {
        var originalWeekly = new BacnetDailySchedule[7];
        for (int i = 0; i < 7; i++)
        {
            originalWeekly[i] = new BacnetDailySchedule(new List<BacnetTimeValue>
            {
                new BacnetTimeValue(new BacnetTime(8, 0, 0, 0), new BacnetValue(BacnetApplicationTags.Real, 20.0f + i))
            });
        }

        // Encode manually with 0-based tags
        var buffer = new byte[2048];
        var writer = new BacnetWriter(buffer);
        for (int i = 0; i < 7; i++)
        {
            Assert.True(writer.TryWriteOpeningTag((byte)i));
            Assert.True(BacnetDailyScheduleCodec.TryEncode(ref writer, originalWeekly[i]));
            Assert.True(writer.TryWriteClosingTag((byte)i));
        }

        var encodedBytes = buffer.AsSpan(0, writer.WrittenBytes);

        // Decode
        var reader = new BacnetReader(encodedBytes);
        var success = BacnetContextValueCodec.TryDecode(ref reader, BacnetPropertyIdentifier.WeeklySchedule, out var decodedValue);
        Assert.True(success);
        Assert.NotNull(decodedValue);
        var decodedWeekly = decodedValue.Value.RawValue as BacnetDailySchedule[];
        Assert.NotNull(decodedWeekly);
        Assert.Equal(7, decodedWeekly.Length);
        Assert.Equal(20.0f, (float)decodedWeekly[0].DaySchedule[0].Value.RawValue!);
        Assert.Equal(26.0f, (float)decodedWeekly[6].DaySchedule[0].Value.RawValue!);
    }

    [Fact]
    public void ExceptionSchedule_Wrapped0BasedDecoding_ShouldWork()
    {
        var eventDate = new BacnetCalendarEntry(new BacnetDate(126, 6, 24, 3));
        var originalEvent = new BacnetSpecialEvent(
            eventDate,
            null,
            new List<BacnetTimeValue> { new BacnetTimeValue(new BacnetTime(7, 0, 0, 0), new BacnetValue(BacnetApplicationTags.Real, 25.0f)) },
            1
        );

        // Encode manually with 0-based tags
        var buffer = new byte[2048];
        var writer = new BacnetWriter(buffer);
        Assert.True(writer.TryWriteOpeningTag(0));
        Assert.True(BacnetSpecialEventCodec.TryEncode(ref writer, originalEvent));
        Assert.True(writer.TryWriteClosingTag(0));

        var encodedBytes = buffer.AsSpan(0, writer.WrittenBytes);

        // Decode
        var reader = new BacnetReader(encodedBytes);
        var success = BacnetContextValueCodec.TryDecode(ref reader, BacnetPropertyIdentifier.ExceptionSchedule, out var decodedValue);
        Assert.True(success);
        Assert.NotNull(decodedValue);
        var decodedEvents = decodedValue.Value.RawValue as BacnetSpecialEvent[];
        Assert.NotNull(decodedEvents);
        Assert.Single(decodedEvents);
        Assert.Equal(1u, decodedEvents[0].Priority);
    }

    [Fact]
    public void WeeklySchedule_WritePropertyArrayIndex_ShouldWork()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 100);
        database.AddOrUpdateObject(devId, "Test Device");

        var scheduleId = new BacnetObjectId(BacnetObjectType.Schedule, 1);
        database.AddOrUpdateObject(scheduleId, "Test Schedule");
        var schedule = (ScheduleObject)database.GetObject(scheduleId)!;

        // Ensure initially weekly schedule is empty
        var initialWeekly = (BacnetDailySchedule[])schedule.GetPropertyValue(BacnetPropertyIdentifier.WeeklySchedule)!.Value.RawValue!;
        Assert.All(initialWeekly, day => Assert.Empty(day.DaySchedule));

        // Create a daily schedule for Wednesday (day 3 in BACnet array indexing)
        var wednesdayDaily = new BacnetDailySchedule(new List<BacnetTimeValue>
        {
            new BacnetTimeValue(new BacnetTime(8, 0, 0, 0), new BacnetValue(BacnetApplicationTags.Real, 22.0f))
        });

        var logger = NullLogger<DeviceDatabaseHandler>.Instance;
        var handler = new DeviceDatabaseHandler(logger, database, devId);

        // Build the WriteProperty request bytes manually (Wednesday is index 3)
        var req = new BacnetConfirmedServiceRequest.WriteProperty(
            scheduleId,
            BacnetPropertyIdentifier.WeeklySchedule,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, wednesdayDaily),
            3,
            null
        );

        var reqBuffer = new byte[2048];
        var reqWriter = new BacnetWriter(reqBuffer);
        Assert.True(WriteProperty.TryEncode(ref reqWriter, req));

        // Decode it to simulate receiving it
        var reqReader = new BacnetReader(reqBuffer.AsSpan(0, reqWriter.WrittenBytes));
        Assert.True(WriteProperty.TryDecode(ref reqReader, out var decodedReq));
        Assert.NotNull(decodedReq);

        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        // Build confirmed request APDU
        var apdu = new byte[4 + reqWriter.WrittenBytes];
        apdu[0] = 0x02; // PDU type (Confirmed Request, SA=true)
        apdu[1] = 0x05; // Max APDU
        apdu[2] = 0x01; // Invoke ID
        apdu[3] = 0x0F; // Service Choice (WriteProperty = 15)
        reqBuffer.AsSpan(0, reqWriter.WrittenBytes).CopyTo(apdu.AsSpan(4));

        var remoteAddr = new BacnetAddress(0, new byte[] { 192, 168, 1, 5 });
        var task = handler.HandleIncomingMessageAsync(mockSender, remoteAddr, BacnetPduType.ConfirmedRequest, apdu);
        Assert.True(task.IsCompletedSuccessfully ? task.Result : task.GetAwaiter().GetResult());

        // Verify write-property SimpleAck response
        Assert.NotNull(mockSender.LastSentPayload);
        Assert.Equal(BacnetPduType.SimpleAck, mockSender.LastSentPduType);

        // Verify Tuesday remains empty and Wednesday is updated
        var updatedWeekly = (BacnetDailySchedule[])schedule.GetPropertyValue(BacnetPropertyIdentifier.WeeklySchedule)!.Value.RawValue!;
        Assert.Equal(7, updatedWeekly.Length);
        Assert.Empty(updatedWeekly[0].DaySchedule); // Monday (index 0)
        Assert.Empty(updatedWeekly[1].DaySchedule); // Tuesday (index 1)
        Assert.Single(updatedWeekly[2].DaySchedule); // Wednesday (index 2)
        Assert.Equal(22.0f, (float)updatedWeekly[2].DaySchedule[0].Value.RawValue!);
        Assert.Empty(updatedWeekly[3].DaySchedule); // Thursday (index 3)
    }

    private class MockSender : IBacnetSender
    {
        public BacnetAddress? LastSentDestination { get; private set; }
        public byte[]? LastSentPayload { get; private set; }
        public BacnetPduType LastSentPduType { get; private set; }

        public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, BacnetSendOptions options = default, CancellationToken cancellationToken = default)
        {
            LastSentDestination = destination;
            LastSentPayload = payload.ToArray();
            if (LastSentPayload.Length > 0)
            {
                LastSentPduType = (BacnetPduType)(LastSentPayload[0] >> 4);
            }
            return Task.CompletedTask;
        }
    }
}
