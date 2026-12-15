using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.NotificationClass;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Client.Exceptions;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Enums;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class NotificationClassUseCaseTests
{
    private readonly BacnetObjectId _deviceId = new(BacnetObjectType.Device, 100);

    private BacnetObjectDatabase CreateDatabase(
        bool intrinsicReporting = false,
        NotificationClassRecipientListMode recipientListMode =
            NotificationClassRecipientListMode.WritableUnrestricted,
        bool hasForwarder = false)
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory())
        {
            NotificationClassSupportsIntrinsicReporting = intrinsicReporting,
            NotificationClassRecipientListMode = recipientListMode,
            HasLocalNotificationForwarder = hasForwarder
        };
        database.AddOrUpdateObject(_deviceId, "Test Device");
        var device = (DeviceObject)database.GetObject(_deviceId)!;
        device.SynchronizeTime(new DateTime(2026, 6, 24, 12, 0, 0), false); // Tuesday
        return database;
    }

    private static NotificationClassObject CreateNc(
        BacnetObjectDatabase database,
        uint instance = 1,
        Action<NotificationClassObject>? configure = null)
    {
        var ncId = new BacnetObjectId(BacnetObjectType.NotificationClass, instance);
        database.AddOrUpdateObject(ncId, $"NC {instance}");
        var nc = (NotificationClassObject)database.GetObject(ncId)!;
        configure?.Invoke(nc);
        return nc;
    }

    private static AnalogInputObject CreateAi(BacnetObjectDatabase database, uint instance = 1, uint ncRef = 1)
    {
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, instance);
        database.AddOrUpdateObject(aiId, $"AI {instance}");
        var ai = (AnalogInputObject)database.GetObject(aiId)!;
        ai.SetProperty(BacnetPropertyIdentifier.NotificationClass, BacnetValue.FromUnsigned(ncRef));
        return ai;
    }

    private static DeviceDatabaseHandler CreateHandler(
        BacnetObjectDatabase database,
        BacnetObjectId deviceId,
        out AutoAckCollectingMockSender sender)
    {
        var handler = new DeviceDatabaseHandler(NullLogger.Instance, database, deviceId);
        sender = new AutoAckCollectingMockSender(handler);
        handler.RegisterSender(sender);
        return handler;
    }

    private static BacnetDestination BuildDestination(
        BacnetAddress address,
        uint processId = 1,
        bool confirmed = false,
        BacnetBitString? validDays = null,
        BacnetTime? from = null,
        BacnetTime? to = null,
        BacnetBitString? transitions = null) =>
        new(
            validDays ?? NotificationClassConstants.AllValidDays,
            from ?? NotificationClassConstants.FullDayFrom,
            to ?? NotificationClassConstants.FullDayTo,
            new BacnetRecipient(address),
            processId,
            confirmed,
            transitions ?? NotificationClassConstants.AllTransitions);

    private static BacnetObjectId RequireDeviceId(BacnetObjectDatabase database)
    {
        Assert.True(database.TryGetDeviceId(out var deviceId));
        return deviceId;
    }

    private static async Task TriggerEventAsync(
        BacnetObjectDatabase database,
        AnalogInputObject ai,
        BacnetEventState state)
    {
        var deviceId = RequireDeviceId(database);
        _ = CreateHandler(database, deviceId, out _);
        ai.SetProperty(BacnetPropertyIdentifier.EventState, BacnetValue.FromEnumerated((uint)state));
        await Task.Delay(30);
    }

    private static async Task<(AutoAckCollectingMockSender sender, List<SentMessage> messages)> TriggerAndCollectAsync(
        BacnetObjectDatabase database,
        AnalogInputObject ai,
        BacnetEventState state)
    {
        var deviceId = RequireDeviceId(database);
        _ = CreateHandler(database, deviceId, out var sender);
        ai.SetProperty(BacnetPropertyIdentifier.EventState, BacnetValue.FromEnumerated((uint)state));
        await Task.Delay(30);
        return (sender, sender.Messages.ToList());
    }

    private static SentMessage? DecodeLastUnconfirmed(List<SentMessage> messages)
    {
        var last = messages.LastOrDefault();
        if (last.Payload == null) return null;

        Assert.True(BacnetNpduCodec.TryDecode(last.Payload, out var npdu, out int npduConsumed));
        last.NpduPriority = npdu.Priority;

        var reader = new BacnetReader(last.Payload.AsSpan(npduConsumed + 2));
        Assert.True(EventNotificationCodec.TryDecodeUnconfirmed(ref reader, out var notification));
        last.Notification = notification;
        return last;
    }

    // Section 1 — Priority

    [Fact]
    public async Task TC1_1_ToFault_UsesConfiguredPriorityAndNetworkBand()
    {
        var db = CreateDatabase();
        var addr = new BacnetAddress(0, new byte[] { 192, 168, 0, 10, 0xBA, 0xC0 });
        CreateNc(db, configure: nc =>
        {
            nc.SetProperty(BacnetPropertyIdentifier.Priority,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new uint[] { 50, 10, 200 }));
            nc.SetProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { BuildDestination(addr) }));
        });
        var ai = CreateAi(db);

        var (_, messages) = await TriggerAndCollectAsync(db, ai, BacnetEventState.Fault);
        var decoded = DecodeLastUnconfirmed(messages);

        Assert.NotNull(decoded?.Notification);
        Assert.Equal(10, decoded.Notification!.Priority);
        Assert.Equal((byte)1, decoded.NpduPriority); // Urgent per Table 13-6
    }

    [Fact]
    public async Task TC1_2_SuccessiveTransitions_UseOwnPriorities()
    {
        var db = CreateDatabase();
        var addr = new BacnetAddress(0, new byte[] { 192, 168, 0, 10, 0xBA, 0xC0 });
        CreateNc(db, configure: nc =>
        {
            nc.SetProperty(BacnetPropertyIdentifier.Priority,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new uint[] { 50, 10, 200 }));
            nc.SetProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { BuildDestination(addr) }));
        });
        var ai = CreateAi(db);

        var (_, offnormalMessages) = await TriggerAndCollectAsync(db, ai, BacnetEventState.HighLimit);
        var offnormal = DecodeLastUnconfirmed(offnormalMessages);
        Assert.Equal(50, offnormal!.Notification!.Priority);

        var (_, normalMessages) = await TriggerAndCollectAsync(db, ai, BacnetEventState.Normal);
        var normal = DecodeLastUnconfirmed(normalMessages);
        Assert.Equal(200, normal!.Notification!.Priority);
    }

    [Fact]
    public void TC1_3_PriorityOutOfRange_Rejected()
    {
        var db = CreateDatabase();
        var nc = CreateNc(db);

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            nc.WritePropertyAtIndex(
                BacnetPropertyIdentifier.Priority,
                1,
                BacnetValue.FromUnsigned(256)));

        Assert.Equal(BacnetErrorCode.ValueOutOfRange, ex.ErrorCode);
    }

    // Section 2 — Ack_Required

    [Fact]
    public async Task TC2_1_AckRequiredFlagsReflectedInNotification()
    {
        var db = CreateDatabase();
        var addr = new BacnetAddress(0, new byte[] { 192, 168, 0, 10, 0xBA, 0xC0 });
        CreateNc(db, configure: nc =>
        {
            nc.SetProperty(BacnetPropertyIdentifier.AckRequired,
                new BacnetValue(BacnetApplicationTags.BitString,
                    BacnetBitString.FromBits(new[] { true, true, false })));
            nc.SetProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { BuildDestination(addr) }));
        });
        var ai = CreateAi(db);

        var (_, offMessages) = await TriggerAndCollectAsync(db, ai, BacnetEventState.HighLimit);
        Assert.True(DecodeLastUnconfirmed(offMessages)!.Notification!.AckRequired);

        var (_, normalMessages) = await TriggerAndCollectAsync(db, ai, BacnetEventState.Normal);
        Assert.False(DecodeLastUnconfirmed(normalMessages)!.Notification!.AckRequired);
    }

    [Fact]
    public async Task TC2_2_AckRequired_SetsAckedTransitionsUnacknowledged()
    {
        var db = CreateDatabase();
        var addr = new BacnetAddress(0, new byte[] { 192, 168, 0, 10, 0xBA, 0xC0 });
        CreateNc(db, configure: nc =>
        {
            nc.SetProperty(BacnetPropertyIdentifier.AckRequired,
                new BacnetValue(BacnetApplicationTags.BitString,
                    BacnetBitString.FromBits(new[] { false, true, false })));
            nc.SetProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { BuildDestination(addr) }));
        });
        var ai = CreateAi(db);
        await TriggerEventAsync(db, ai, BacnetEventState.Fault);

        var ack = ai.GetProperty<AckedTransitionsProperty>();
        Assert.False(ack.FaultAcked);
    }

    // Section 3 — Recipient_List filtering

    [Fact]
    public async Task TC3_1_ValidDaysFilter_WeekdayOnly()
    {
        var db = CreateDatabase();
        var device = (DeviceObject)db.GetObject(_deviceId)!;
        device.SynchronizeTime(new DateTime(2026, 6, 27, 12, 0, 0), false); // Saturday

        var addr = new BacnetAddress(0, new byte[] { 192, 168, 0, 10, 0xBA, 0xC0 });
        var weekdays = BacnetBitString.FromBits(new[] { true, true, true, true, true, false, false });
        CreateNc(db, configure: nc =>
            nc.SetProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[]
                {
                    BuildDestination(addr, validDays: weekdays,
                        from: new BacnetTime(8, 0, 0, 0), to: new BacnetTime(17, 0, 0, 0))
                })));
        var ai = CreateAi(db);

        var (_, messages) = await TriggerAndCollectAsync(db, ai, BacnetEventState.HighLimit);
        Assert.Empty(messages);
    }

    [Fact]
    public void TC3_2_TimeWindow_IsInclusive()
    {
        var addr = new BacnetAddress(0, new byte[] { 192, 168, 0, 10, 0xBA, 0xC0 });
        var destination = BuildDestination(addr,
            from: new BacnetTime(8, 0, 0, 0),
            to: new BacnetTime(17, 0, 0, 0));

        Assert.True(NotificationClassDestinationFilter.Matches(
            destination, new DateTime(2026, 6, 24, 8, 0, 0), 0));
        Assert.True(NotificationClassDestinationFilter.Matches(
            destination, new DateTime(2026, 6, 24, 17, 0, 0), 0));
        Assert.False(NotificationClassDestinationFilter.Matches(
            destination, new DateTime(2026, 6, 24, 17, 0, 1), 0));
    }

    [Fact]
    public async Task TC3_3_TransitionFilter_ExcludesFault()
    {
        var db = CreateDatabase();
        var faultAddr = new BacnetAddress(0, new byte[] { 192, 168, 0, 10, 0xBA, 0xC0 });
        var allAddr = new BacnetAddress(0, new byte[] { 192, 168, 0, 11, 0xBA, 0xC0 });
        var noFault = BacnetBitString.FromBits(new[] { true, false, true });

        CreateNc(db, configure: nc =>
            nc.SetProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[]
                {
                    BuildDestination(faultAddr, processId: 1, transitions: noFault),
                    BuildDestination(allAddr, processId: 2)
                })));
        var ai = CreateAi(db);

        var (_, messages) = await TriggerAndCollectAsync(db, ai, BacnetEventState.Fault);
        Assert.Single(messages);
        Assert.Equal(allAddr, messages[0].Destination);
    }

    [Fact]
    public async Task TC3_4_MultiDestinationFanOut()
    {
        var db = CreateDatabase();
        var addrA = new BacnetAddress(0, new byte[] { 192, 168, 0, 10, 0xBA, 0xC0 });
        var addrB = BacnetAddress.CreateBroadcast();
        CreateNc(db, configure: nc =>
            nc.SetProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[]
                {
                    BuildDestination(addrA,
                        from: new BacnetTime(8, 0, 0, 0),
                        to: new BacnetTime(17, 0, 0, 0)),
                    BuildDestination(addrB)
                })));
        var ai = CreateAi(db);

        var (_, messages) = await TriggerAndCollectAsync(db, ai, BacnetEventState.HighLimit);
        Assert.Equal(2, messages.Count);
    }

    [Fact]
    public void TC3_7_BroadcastWithConfirmed_RejectedAtWrite()
    {
        var db = CreateDatabase();
        var nc = CreateNc(db);
        var dest = BuildDestination(BacnetAddress.CreateBroadcast(), confirmed: true);

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            nc.WriteProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { dest })));

        Assert.Equal(BacnetErrorCode.ValueOutOfRange, ex.ErrorCode);
    }

    [Fact]
    public void TC3_9_MidnightSpan_RejectedAtWrite()
    {
        var db = CreateDatabase();
        var nc = CreateNc(db);
        var dest = BuildDestination(
            new BacnetAddress(0, new byte[] { 192, 168, 0, 10, 0xBA, 0xC0 }),
            from: new BacnetTime(22, 0, 0, 0),
            to: new BacnetTime(6, 0, 0, 0));

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            nc.WriteProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { dest })));

        Assert.Equal(BacnetErrorCode.ValueOutOfRange, ex.ErrorCode);
    }

    [Fact]
    public async Task TC3_10_ProcessIdentifier_PassedThrough()
    {
        var db = CreateDatabase();
        var addr = new BacnetAddress(0, new byte[] { 192, 168, 0, 10, 0xBA, 0xC0 });
        CreateNc(db, configure: nc =>
            nc.SetProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[]
                {
                    BuildDestination(addr, processId: 4242)
                })));
        var ai = CreateAi(db);

        var (_, messages) = await TriggerAndCollectAsync(db, ai, BacnetEventState.HighLimit);
        var decoded = DecodeLastUnconfirmed(messages);
        Assert.Equal(4242u, decoded!.Notification!.ProcessIdentifier);
    }

    // Section 4 — Read-only Recipient_List

    [Fact]
    public void TC4_2_ReadOnlyRecipientList_WriteRejected()
    {
        var db = CreateDatabase(recipientListMode: NotificationClassRecipientListMode.ReadOnlyDefaultBroadcast);
        var nc = CreateNc(db);

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            nc.WriteProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, Array.Empty<BacnetDestination>())));

        Assert.Equal(BacnetErrorCode.WriteAccessDenied, ex.ErrorCode);
    }

    [Fact]
    public void TC4_3_ReadOnlyDefaultBroadcast_HasMandatedEntry()
    {
        var db = CreateDatabase(recipientListMode: NotificationClassRecipientListMode.ReadOnlyDefaultBroadcast);
        var nc = CreateNc(db);
        var list = (BacnetDestination[])nc.GetPropertyValue(BacnetPropertyIdentifier.RecipientList)!.Value.RawValue!;

        Assert.Single(list);
        Assert.Equal(NotificationClassConstants.CreateMandatedDefaultBroadcastEntry(), list[0]);
    }

    // Section 5 — Restricted writable Recipient_List

    [Fact]
    public void TC5_1_AlwaysSendOnly_RejectsPartialDays()
    {
        var db = CreateDatabase(recipientListMode: NotificationClassRecipientListMode.WritableAlwaysSendOnly);
        var nc = CreateNc(db);
        var partialDays = BacnetBitString.FromBits(new[] { true, false, true, false, true, false, false });
        var dest = BuildDestination(new BacnetAddress(0, new byte[] { 1 }), validDays: partialDays);

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            nc.WriteProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { dest })));

        Assert.Equal(BacnetErrorCode.ValueOutOfRange, ex.ErrorCode);
    }

    [Fact]
    public void TC5_4_AlwaysSendOnly_AllowsCustomRecipientAndConfirmed()
    {
        var db = CreateDatabase(recipientListMode: NotificationClassRecipientListMode.WritableAlwaysSendOnly);
        var nc = CreateNc(db);
        var dest = BuildDestination(
            new BacnetAddress(0, new byte[] { 192, 168, 0, 10, 0xBA, 0xC0 }),
            processId: 77,
            confirmed: true);

        nc.WriteProperty(BacnetPropertyIdentifier.RecipientList,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { dest }));

        var written = (BacnetDestination[])nc.GetPropertyValue(BacnetPropertyIdentifier.RecipientList)!.Value.RawValue!;
        Assert.Equal(77u, written[0].ProcessIdentifier);
        Assert.True(written[0].IssueConfirmedNotifications);
    }

    // Section 6 — Optional intrinsic reporting

    [Fact]
    public void TC6_1_WithoutIntrinsicReporting_OmitsReportingProperties()
    {
        var db = CreateDatabase(intrinsicReporting: false);
        var nc = CreateNc(db);
        var props = nc.GetPropertyIdentifiers();

        Assert.Null(nc.GetProperty(BacnetPropertyIdentifier.StatusFlags));
        Assert.Null(nc.GetProperty(BacnetPropertyIdentifier.EventState));
        Assert.Null(nc.GetProperty(BacnetPropertyIdentifier.Reliability));
        Assert.DoesNotContain(BacnetPropertyIdentifier.EventDetectionEnable, props);
    }

    [Fact]
    public void TC6_2_WithIntrinsicReporting_IncludesReportingProperties()
    {
        var db = CreateDatabase(intrinsicReporting: true);
        var nc = CreateNc(db);

        Assert.NotNull(nc.GetProperty(BacnetPropertyIdentifier.StatusFlags));
        Assert.NotNull(nc.GetProperty(BacnetPropertyIdentifier.EventState));
        Assert.NotNull(nc.GetProperty(BacnetPropertyIdentifier.Reliability));
        Assert.NotNull(nc.GetProperty(BacnetPropertyIdentifier.NotifyType));
        Assert.NotNull(nc.GetProperty(BacnetPropertyIdentifier.EventTimeStamps));
    }

    [Fact]
    public void TC6_4_InvalidRecipientList_SetsConfigurationErrorReliability()
    {
        var db = CreateDatabase(intrinsicReporting: true);
        var nc = CreateNc(db);
        nc.SetProperty(BacnetPropertyIdentifier.RecipientList,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, Array.Empty<BacnetDestination>()));

        var reliability = (BacnetReliability)(uint)nc.GetPropertyValue(BacnetPropertyIdentifier.Reliability)!.Value.RawValue!;
        Assert.Equal(BacnetReliability.ConfigurationError, reliability);
    }

    // Section 7 — Reliability_Evaluation_Inhibit

    [Fact]
    public void TC7_1_ReliabilityEvaluationInhibit_RejectedWithoutIntrinsicReporting()
    {
        var db = CreateDatabase(intrinsicReporting: false);
        var nc = CreateNc(db);

        var ex = Assert.Throws<BacnetPropertyWriteException>(() =>
            nc.WriteProperty(BacnetPropertyIdentifier.ReliabilityEvaluationInhibit, BacnetValue.FromBoolean(true)));

        Assert.Equal(BacnetErrorCode.WriteAccessDenied, ex.ErrorCode);
    }

    [Fact]
    public void TC7_2_ReliabilityEvaluationInhibit_SuppressesFault()
    {
        var db = CreateDatabase(intrinsicReporting: true);
        var nc = CreateNc(db);
        nc.SetProperty(BacnetPropertyIdentifier.RecipientList,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, Array.Empty<BacnetDestination>()));
        nc.WriteProperty(BacnetPropertyIdentifier.ReliabilityEvaluationInhibit, BacnetValue.FromBoolean(true));

        var reliability = (BacnetReliability)(uint)nc.GetPropertyValue(BacnetPropertyIdentifier.Reliability)!.Value.RawValue!;
        Assert.Equal(BacnetReliability.NoFaultDetected, reliability);
    }

    // Section 9 — Property_List

    [Fact]
    public void TC9_1_PropertyList_ReflectsIntrinsicReportingPresence()
    {
        var without = CreateDatabase(intrinsicReporting: false);
        CreateNc(without, 1);
        var withoutNc = (NotificationClassObject)without.GetObject(new BacnetObjectId(BacnetObjectType.NotificationClass, 1))!;
        var withoutList = (BacnetPropertyIdentifier[])withoutNc.GetPropertyValue(BacnetPropertyIdentifier.PropertyList)!.Value.RawValue!;

        var with = CreateDatabase(intrinsicReporting: true);
        CreateNc(with, 2);
        var withNc = (NotificationClassObject)with.GetObject(new BacnetObjectId(BacnetObjectType.NotificationClass, 2))!;
        var withList = (BacnetPropertyIdentifier[])withNc.GetPropertyValue(BacnetPropertyIdentifier.PropertyList)!.Value.RawValue!;

        Assert.DoesNotContain(BacnetPropertyIdentifier.EventState, withoutList);
        Assert.Contains(BacnetPropertyIdentifier.EventState, withList);
        Assert.Contains(BacnetPropertyIdentifier.NotifyType, withList);
    }

    // Section 10 — Cross-cutting fan-out

    [Fact]
    public async Task TC10_1_MixedFilters_RouteExpectedDestinations()
    {
        var db = CreateDatabase();
        var dayShift = new BacnetAddress(0, new byte[] { 10, 0, 0, 1, 0xBA, 0xC0 });
        var supervisor = new BacnetAddress(0, new byte[] { 10, 0, 0, 2, 0xBA, 0xC0 });
        var weekend = new BacnetAddress(0, new byte[] { 10, 0, 0, 3, 0xBA, 0xC0 });
        var weekdays = BacnetBitString.FromBits(new[] { true, true, true, true, true, false, false });
        var weekendDays = BacnetBitString.FromBits(new[] { false, false, false, false, false, true, true });
        var faultOnly = BacnetBitString.FromBits(new[] { false, true, false });

        CreateNc(db, configure: nc =>
            nc.SetProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[]
                {
                    BuildDestination(dayShift, processId: 1, validDays: weekdays,
                        from: new BacnetTime(8, 0, 0, 0), to: new BacnetTime(17, 0, 0, 0)),
                    BuildDestination(supervisor, processId: 2, transitions: faultOnly, confirmed: true),
                    BuildDestination(weekend, processId: 3, validDays: weekendDays)
                })));

        var device = (DeviceObject)db.GetObject(_deviceId)!;
        var ai = CreateAi(db);

        device.SynchronizeTime(new DateTime(2026, 6, 24, 14, 0, 0), false); // Wed 14:00
        var (_, faultMessages) = await TriggerAndCollectAsync(db, ai, BacnetEventState.Fault);
        Assert.Equal(2, faultMessages.Count);
        Assert.Contains(faultMessages, m => m.Destination == dayShift);
        Assert.Contains(faultMessages, m => m.Destination == supervisor);

        device.SynchronizeTime(new DateTime(2026, 6, 27, 3, 0, 0), false); // Sat 03:00
        var (_, offMessages) = await TriggerAndCollectAsync(db, ai, BacnetEventState.HighLimit);
        Assert.Single(offMessages);
        Assert.Equal(weekend, offMessages[0].Destination);
    }

    [Fact]
    public async Task EventEnrollment_OutOfRangeNotification_UsesOutOfRangeParameters()
    {
        var db = CreateDatabase();
        var addr = new BacnetAddress(0, new byte[] { 192, 168, 0, 10, 0xBA, 0xC0 });
        CreateNc(db, configure: nc =>
            nc.SetProperty(BacnetPropertyIdentifier.RecipientList,
                new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { BuildDestination(addr) })));

        var avId = new BacnetObjectId(BacnetObjectType.AnalogValue, 1);
        db.AddOrUpdateObject(avId, "Test AV");
        var av = (AnalogValueObject)db.GetObject(avId)!;
        av.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(100f));

        var eeId = new BacnetObjectId(BacnetObjectType.EventEnrollment, 1);
        db.AddOrUpdateObject(eeId, "Test EE");
        var ee = (EventEnrollmentObject)db.GetObject(eeId)!;

        var targetRef = new BacnetDeviceObjectPropertyReference(avId, BacnetPropertyIdentifier.PresentValue);
        ee.SetProperty(BacnetPropertyIdentifier.ObjectPropertyReference,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, targetRef));
        ee.SetProperty(BacnetPropertyIdentifier.NotificationClass, BacnetValue.FromUnsigned(1));

        var limits = new BacnetEventParameter.OutOfRange(0, 15f, 30f, 1f);
        ee.SetProperty(BacnetPropertyIdentifier.EventParameters,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, limits));

        var deviceId = RequireDeviceId(db);
        _ = CreateHandler(db, deviceId, out var sender);

        // Ensure a fresh transition even if Evaluate already committed Offnormal during setup.
        ee.SetProperty(BacnetPropertyIdentifier.EventState, BacnetValue.FromEnumerated((uint)BacnetEventState.Normal));
        ee.SetProperty(BacnetPropertyIdentifier.EventState, BacnetValue.FromEnumerated((uint)BacnetEventState.Offnormal));
        await Task.Delay(30);

        var decoded = DecodeLastUnconfirmed(sender.Messages.ToList());
        Assert.NotNull(decoded);
        Assert.NotNull(decoded!.Notification);
        Assert.Equal(BacnetEventType.OutOfRange, decoded.Notification!.EventType);
        Assert.NotNull(decoded.Notification.EventValues);
        Assert.Equal(BacnetEventParameterChoice.OutOfRange, decoded.Notification.EventValues!.Choice);
        Assert.Equal(100f, decoded.Notification.EventValues.ExceedingValue);
        Assert.Equal(1f, decoded.Notification.EventValues.Deadband);
        Assert.Equal(30f, decoded.Notification.EventValues.ExceededLimit);
    }

    [Fact]
    public void NotificationClassNetworkPriorityMapper_MapsTable13_6()
    {
        Assert.Equal(3, NotificationClassNetworkPriorityMapper.MapToNpduPriority(0));
        Assert.Equal(2, NotificationClassNetworkPriorityMapper.MapToNpduPriority(5));
        Assert.Equal(1, NotificationClassNetworkPriorityMapper.MapToNpduPriority(10));
        Assert.Equal(0, NotificationClassNetworkPriorityMapper.MapToNpduPriority(200));
    }

    private sealed class AutoAckCollectingMockSender : IBacnetSender
    {
        private readonly DeviceDatabaseHandler _handler;

        public AutoAckCollectingMockSender(DeviceDatabaseHandler handler)
        {
            _handler = handler;
        }

        public List<SentMessage> Messages { get; } = new();

        public async Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload)
        {
            Messages.Add(new SentMessage(destination, payload.ToArray()));

            if (!BacnetNpduCodec.TryDecode(payload.Span, out _, out int npduConsumed))
                return;

            var apdu = payload.Slice(npduConsumed);
            var pduType = (BacnetPduType)(apdu.Span[0] >> 4);
            if (pduType != BacnetPduType.ConfirmedRequest)
                return;

            if (!BacnetApduCodec.TryDecodeConfirmedRequestHeader(
                    apdu.Span,
                    out byte invokeId,
                    out _,
                    out _,
                    out var serviceChoice,
                    out _,
                    out _,
                    out _,
                    out _))
            {
                return;
            }

            if (serviceChoice != BacnetConfirmedServiceChoice.ConfirmedEventNotification &&
                serviceChoice != BacnetConfirmedServiceChoice.ConfirmedCovNotification)
            {
                return;
            }

            var ackApdu = BuildSimpleAckApdu(invokeId, serviceChoice);
            await _handler.HandleIncomingMessageAsync(this, destination, BacnetPduType.SimpleAck, ackApdu);
        }

        private static byte[] BuildSimpleAckApdu(byte invokeId, BacnetConfirmedServiceChoice serviceChoice)
        {
            var full = BacnetMessageBuilder.BuildWritePropertyAckPayload(invokeId, serviceChoice)!;
            BacnetNpduCodec.TryDecode(full, out _, out int npduConsumed);
            return full.AsSpan(npduConsumed).ToArray();
        }
    }

    private sealed class SentMessage
    {
        public SentMessage(BacnetAddress destination, byte[] payload)
        {
            Destination = destination;
            Payload = payload;
        }

        public BacnetAddress Destination { get; }
        public byte[] Payload { get; }
        public byte NpduPriority { get; set; }
        public BacnetUnconfirmedServiceRequest.UnconfirmedEventNotification? Notification { get; set; }
    }
}
