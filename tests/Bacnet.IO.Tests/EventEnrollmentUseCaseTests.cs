using System;
using System.Linq;
using Bacnet.Client.Database;
using Bacnet.Client.Database.EventEnrollment;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.EventEnrollment;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Client.Exceptions;
using Bacnet.Client.Runtime;
using Bacnet.Core;
using Bacnet.Core.Enums;
using Xunit;

namespace Bacnet.IO.Tests;

public class EventEnrollmentUseCaseTests
{
    private readonly BacnetObjectDatabase _database;
    private readonly DeviceObject _device;

    public EventEnrollmentUseCaseTests()
    {
        _database = new BacnetObjectDatabase(new BacnetObjectFactory());
        _database.RuntimeScheduler = new ObjectRuntimeScheduler(_database, TimeSpan.FromMilliseconds(50));
        var devId = new BacnetObjectId(BacnetObjectType.Device, 100);
        _database.AddOrUpdateObject(devId, "Test Device");
        _device = (DeviceObject)_database.GetObject(devId)!;
        _device.SynchronizeTime(new DateTime(2026, 6, 23, 10, 0, 0), false);
    }

    private EventEnrollmentObject CreateEe(uint instance = 1) =>
        (EventEnrollmentObject)_database.GetObject(
            _database.AddOrUpdateObjectAndReturnId(new BacnetObjectId(BacnetObjectType.EventEnrollment, instance), $"EE {instance}"))!;

    private AnalogInputObject CreateAi(uint instance, float value)
    {
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, instance);
        _database.AddOrUpdateObject(aiId, $"AI {instance}");
        var ai = (AnalogInputObject)_database.GetObject(aiId)!;
        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(value));
        return ai;
    }

    private static void ConfigureOutOfRange(
        EventEnrollmentObject ee,
        BacnetObjectId monitoredObject,
        float low,
        float high,
        float deadband,
        uint timeDelay = 0)
    {
        ee.SetProperty(BacnetPropertyIdentifier.ObjectPropertyReference,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetDeviceObjectPropertyReference(monitoredObject, BacnetPropertyIdentifier.PresentValue)));
        ee.SetProperty(BacnetPropertyIdentifier.EventParameters,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetEventParameter.OutOfRange(timeDelay, low, high, deadband)));
    }

    private static BacnetEventState EventState(BacnetObjectBase obj) =>
        (BacnetEventState)(uint)obj.GetPropertyValue(BacnetPropertyIdentifier.EventState)!.Value.RawValue!;

    private static BacnetEventType EventType(BacnetObjectBase obj) =>
        (BacnetEventType)(uint)obj.GetPropertyValue(BacnetPropertyIdentifier.EventType)!.Value.RawValue!;

    private static BacnetFaultType FaultType(BacnetObjectBase obj) =>
        (BacnetFaultType)(uint)obj.GetPropertyValue(BacnetPropertyIdentifier.FaultType)!.Value.RawValue!;

    private static BacnetReliability Reliability(BacnetObjectBase obj) =>
        (BacnetReliability)(uint)obj.GetPropertyValue(BacnetPropertyIdentifier.Reliability)!.Value.RawValue!;

    // Section 1 — Event_Type ↔ Event_Parameters

    [Fact]
    public void TC1_1_EventParametersOutOfRange_SetsEventType()
    {
        var ee = CreateEe();
        ee.SetProperty(BacnetPropertyIdentifier.EventParameters,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetEventParameter.OutOfRange(0, 1, 10, 0)));

        Assert.Equal(BacnetEventType.OutOfRange, EventType(ee));
    }

    [Fact]
    public void TC1_2_DirectEventTypeWrite_Rejected()
    {
        var ee = CreateEe();
        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            ee.WriteProperty(BacnetPropertyIdentifier.EventType,
                BacnetValue.FromEnumerated((uint)BacnetEventType.ChangeOfReliability)));
        Assert.Equal(BacnetErrorCode.WriteAccessDenied, ex.ErrorCode);
    }

    [Fact]
    public void TC1_3_EventParametersNone_KeepsEventStateNormal()
    {
        var ai = CreateAi(10, 99f);
        var ee = CreateEe(10);
        ConfigureOutOfRange(ee, ai.ObjectId, 0, 50, 0);
        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(99f));

        ee.SetProperty(BacnetPropertyIdentifier.EventParameters,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, BacnetEventParameter.NoneParameter.Instance));

        Assert.Equal(BacnetEventType.None, EventType(ee));
        Assert.Equal(BacnetEventState.Normal, EventState(ee));
    }

    [Fact]
    public void TC1_8_SwitchEventParameters_ClearsPendingTransition()
    {
        var ai = CreateAi(11, 20f);
        var ee = CreateEe(11);
        ConfigureOutOfRange(ee, ai.ObjectId, 0, 30, 0, timeDelay: 60);
        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(40f));
        Assert.Equal(BacnetEventState.Normal, EventState(ee));

        ee.SetProperty(BacnetPropertyIdentifier.EventParameters,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetEventParameter.ChangeOfState(0, Array.Empty<BacnetPropertyStates>())));

        Assert.Equal(BacnetEventType.ChangeOfState, EventType(ee));
    }

    // Section 2 — Object_Property_Reference

    [Fact]
    public void TC2_1_LocalReference_OutOfRangeEvaluation()
    {
        var ai = CreateAi(20, 22f);
        var ee = CreateEe(20);
        ConfigureOutOfRange(ee, ai.ObjectId, 15, 30, 2);

        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(35f));
        Assert.Equal(BacnetEventState.Offnormal, EventState(ee));
    }

    [Fact]
    public void TC2_3_LocalOnlyMode_RejectsRemoteReference()
    {
        _database.EventEnrollmentReferencesLocalOnly = true;
        var ee = CreateEe(21);
        var remoteRef = new BacnetDeviceObjectPropertyReference(
            new BacnetObjectId(BacnetObjectType.Device, 200),
            new BacnetObjectId(BacnetObjectType.AnalogInput, 1),
            BacnetPropertyIdentifier.PresentValue);

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            ee.WriteProperty(BacnetPropertyIdentifier.ObjectPropertyReference,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, remoteRef)));

        Assert.Equal(BacnetErrorCode.OptionalFunctionalityNotSupported, ex.ErrorCode);
    }

    // Section 3 — Algorithm behavior

    [Fact]
    public void TC3_8_1_OutOfRange_DeadbandHysteresis()
    {
        var ai = CreateAi(30, 22f);
        var ee = CreateEe(30);
        ConfigureOutOfRange(ee, ai.ObjectId, 10, 90, 5);

        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(95f));
        Assert.Equal(BacnetEventState.Offnormal, EventState(ee));

        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(88f));
        Assert.Equal(BacnetEventState.Offnormal, EventState(ee));

        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(84f));
        Assert.Equal(BacnetEventState.Normal, EventState(ee));
    }

    [Fact]
    public void TC3_9_1_UnsignedRange_NoDeadband()
    {
        var ai = CreateAi(31, 50f);
        var ee = CreateEe(31);
        ee.SetProperty(BacnetPropertyIdentifier.ObjectPropertyReference,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetDeviceObjectPropertyReference(ai.ObjectId, BacnetPropertyIdentifier.PresentValue)));
        ee.SetProperty(BacnetPropertyIdentifier.EventParameters,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetEventParameter.UnsignedRange(0, 10, 90)));

        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(95f));
        Assert.Equal(BacnetEventState.Offnormal, EventState(ee));

        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(90f));
        Assert.Equal(BacnetEventState.Normal, EventState(ee));
    }

    [Fact]
    public void TC3_8_3_OutOfRange_TimeDelayDebouncesTransition()
    {
        var ai = CreateAi(32, 20f);
        var ee = CreateEe(32);
        ConfigureOutOfRange(ee, ai.ObjectId, 10, 90, 0, timeDelay: 5);
        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(95f));
        Assert.Equal(BacnetEventState.Normal, EventState(ee));

        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(20f));
        ee.Tick();
        Assert.Equal(BacnetEventState.Normal, EventState(ee));
    }

    // Section 5 — Reliability precedence

    [Fact]
    public void TC5_1_ConfigurationErrorOverridesMonitoredReliability()
    {
        var ee = CreateEe(40);
        ee.SetProperty(BacnetPropertyIdentifier.ObjectPropertyReference,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetDeviceObjectPropertyReference(
                    new BacnetObjectId(BacnetObjectType.AnalogInput, 999),
                    BacnetPropertyIdentifier.PresentValue)));

        ee.Evaluate(null);
        Assert.Equal(BacnetReliability.CommunicationFailure, Reliability(ee));
    }

    [Fact]
    public void TC5_3_FaultOutOfRange_DetectedWhenMonitoredHealthy()
    {
        var ai = CreateAi(41, 100f);
        ai.SetProperty(BacnetPropertyIdentifier.Reliability,
            BacnetValue.FromEnumerated((uint)BacnetReliability.NoFaultDetected));
        var ee = CreateEe(41);
        ConfigureOutOfRange(ee, ai.ObjectId, 0, 50, 0);
        ee.SetProperty(BacnetPropertyIdentifier.FaultParameters,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetFaultParameter.FaultOutOfRange(
                    new BacnetFaultParameter.RangeLimit(10f),
                    new BacnetFaultParameter.RangeLimit(90f))));

        ee.Evaluate(null);
        Assert.Equal(BacnetReliability.OverRange, Reliability(ee));
    }

    [Fact]
    public void TC5_4_FaultParametersNone_SyncsFaultType()
    {
        var ee = CreateEe(42);
        ee.SetProperty(BacnetPropertyIdentifier.FaultParameters,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, BacnetFaultParameter.NoneFault.Instance));
        Assert.Equal(BacnetFaultType.None, FaultType(ee));
    }

    // Section 6 — Reliability_Evaluation_Inhibit

    [Fact]
    public void TC6_1_ReliabilityEvaluationInhibit_ForcesNoFaultDetected()
    {
        var ee = CreateEe(50);
        ee.SetProperty(BacnetPropertyIdentifier.ObjectPropertyReference,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetDeviceObjectPropertyReference(
                    new BacnetObjectId(BacnetObjectType.AnalogInput, 999),
                    BacnetPropertyIdentifier.PresentValue)));
        ee.SetProperty(BacnetPropertyIdentifier.ReliabilityEvaluationInhibit, BacnetValue.FromBoolean(true));
        ee.Evaluate(null);

        Assert.Equal(BacnetReliability.NoFaultDetected, Reliability(ee));
    }

    // Section 7 — Event reporting properties

    [Fact]
    public void TC7_1_ActiveOffnormal_ReportsOffnormalState()
    {
        var ai = CreateAi(60, 20f);
        var ee = CreateEe(60);
        ConfigureOutOfRange(ee, ai.ObjectId, 0, 30, 0);
        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(40f));

        Assert.Equal(BacnetEventState.Offnormal, EventState(ee));
    }

    [Fact]
    public void TC7_4_InitialAckedTransitionsAndTimestamps()
    {
        var ee = CreateEe(61);
        var ack = ee.GetProperty<AckedTransitionsProperty>();
        Assert.True(ack.OffNormalAcked && ack.FaultAcked && ack.NormalAcked);

        var timestamps = ee.GetProperty<EventTimeStampsProperty>().Value;
        Assert.All(timestamps, ts => Assert.True(ts.IsUnspecified));
    }

    [Fact]
    public void TC7_5_OffnormalTransition_UpdatesTimestampAndAck()
    {
        var ai = CreateAi(62, 20f);
        var ee = CreateEe(62);
        ConfigureOutOfRange(ee, ai.ObjectId, 0, 30, 0);
        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(40f));

        var ack = ee.GetProperty<AckedTransitionsProperty>();
        Assert.False(ack.OffNormalAcked);
        Assert.False(ee.GetProperty<EventTimeStampsProperty>().Value[0].IsUnspecified);
    }

    // Section 8 — Event_Detection_Enable

    [Fact]
    public void TC8_1_EventDetectionDisable_ResetsReportingState()
    {
        var ai = CreateAi(70, 20f);
        var ee = CreateEe(70);
        ConfigureOutOfRange(ee, ai.ObjectId, 0, 30, 0);
        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(40f));
        Assert.Equal(BacnetEventState.Offnormal, EventState(ee));

        ee.SetProperty(BacnetPropertyIdentifier.EventDetectionEnable, BacnetValue.FromBoolean(false));
        Assert.Equal(BacnetEventState.Normal, EventState(ee));
        Assert.True(ee.GetProperty<AckedTransitionsProperty>().OffNormalAcked);
    }

    // Section 9 — Event_Algorithm_Inhibit

    [Fact]
    public void TC9_5_EventAlgorithmInhibit_SuppressesTransition()
    {
        var ai = CreateAi(80, 20f);
        var ee = CreateEe(80);
        ConfigureOutOfRange(ee, ai.ObjectId, 0, 30, 0);
        ee.SetProperty(BacnetPropertyIdentifier.EventAlgorithmInhibit, BacnetValue.FromBoolean(true));
        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(40f));

        Assert.Equal(BacnetEventState.Normal, EventState(ee));
    }

    // Section 10 — Time_Delay_Normal

    [Fact]
    public void TC10_1_TimeDelayNormal_UsedForReturnToNormal()
    {
        var ai = CreateAi(90, 20f);
        var ee = CreateEe(90);
        ConfigureOutOfRange(ee, ai.ObjectId, 10, 90, 5, timeDelay: 0);
        ee.SetProperty(BacnetPropertyIdentifier.TimeDelayNormal, BacnetValue.FromUnsigned(30));

        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(95f));
        ai.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(50f));
        ee.Tick();

        Assert.Equal(BacnetEventState.Offnormal, EventState(ee));
    }

    // Section 12 — Integration

    [Fact]
    public void TC12_1_EventAndFaultAlgorithms_UseDistinctLimits()
    {
        var ai = CreateAi(100, 60f);
        var ee = CreateEe(100);
        ConfigureOutOfRange(ee, ai.ObjectId, 0, 50, 0);
        ee.SetProperty(BacnetPropertyIdentifier.FaultParameters,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetFaultParameter.FaultOutOfRange(
                    new BacnetFaultParameter.RangeLimit(0f),
                    new BacnetFaultParameter.RangeLimit(100f))));

        ee.Evaluate(null);
        Assert.Equal(BacnetEventState.Offnormal, EventState(ee));
        Assert.Equal(BacnetReliability.NoFaultDetected, Reliability(ee));
    }
}

internal static class EventEnrollmentTestExtensions
{
    public static BacnetObjectId AddOrUpdateObjectAndReturnId(
        this BacnetObjectDatabase database,
        BacnetObjectId objectId,
        string name)
    {
        database.AddOrUpdateObject(objectId, name);
        return objectId;
    }
}
