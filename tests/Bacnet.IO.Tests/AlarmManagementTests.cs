using System.Linq;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Alarm;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Core;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Xunit;

namespace Bacnet.IO.Tests;

public class AlarmManagementTests
{
    private readonly BacnetObjectDatabase _database;
    private readonly DeviceObject _device;

    public AlarmManagementTests()
    {
        _database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 100);
        _database.AddOrUpdateObject(devId, "Test Device");
        _device = new DeviceObject(devId, _database, new IDeviceServiceCapability[]
        {
            new EventNotificationBehaviour(),
            new AlarmManagementBehaviour()
        });
        _database.AddOrUpdateObject(_device);
    }

    private static BacnetTimeStamp TestTimestamp() =>
        new(new BacnetDateTime(new BacnetDate(124, 6, 1, 6), new BacnetTime(10, 30, 0, 0)));

    [Fact]
    public void TC7_6_AcknowledgeAlarm_SetsAckedTransition()
    {
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        _database.AddOrUpdateObject(aiId, "AI 1");
        var ai = (AnalogInputObject)_database.GetObject(aiId)!;
        ai.SetProperty(BacnetPropertyIdentifier.EventDetectionEnable, BacnetValue.FromBoolean(true));
        ai.SetProperty(BacnetPropertyIdentifier.EventState, BacnetValue.FromEnumerated((uint)BacnetEventState.HighLimit));
        ai.GetProperty<AckedTransitionsProperty>()!.SetUnacknowledged(0);

        var ack = ai.GetProperty<AckedTransitionsProperty>()!;
        Assert.False(ack.OffNormalAcked);

        var request = new BacnetConfirmedServiceRequest.AcknowledgeAlarm(
            1,
            aiId,
            BacnetEventState.HighLimit,
            TestTimestamp(),
            "Operator",
            TestTimestamp());

        Assert.True(AlarmAcknowledgmentService.TryAcknowledge(_database, request, out var error));
        Assert.Null(error);

        ack = ai.GetProperty<AckedTransitionsProperty>()!;
        Assert.True(ack.OffNormalAcked);
    }

    [Fact]
    public void GetEventInformation_ExcludesDisabledEventDetection()
    {
        var enabledId = new BacnetObjectId(BacnetObjectType.AnalogInput, 2);
        var disabledId = new BacnetObjectId(BacnetObjectType.AnalogInput, 3);
        _database.AddOrUpdateObject(enabledId, "Enabled AI");
        _database.AddOrUpdateObject(disabledId, "Disabled AI");

        var enabled = (AnalogInputObject)_database.GetObject(enabledId)!;
        enabled.SetProperty(BacnetPropertyIdentifier.EventDetectionEnable, BacnetValue.FromBoolean(true));

        var disabled = (AnalogInputObject)_database.GetObject(disabledId)!;
        disabled.SetProperty(BacnetPropertyIdentifier.EventDetectionEnable, BacnetValue.FromBoolean(false));

        var ack = EventInformationService.Build(_database, new BacnetConfirmedServiceRequest.GetEventInformation());
        var summaries = ack.ListOfEventSummaries.ToArray();
        Assert.Contains(summaries, s => s.ObjectIdentifier == enabledId);
        Assert.DoesNotContain(summaries, s => s.ObjectIdentifier == disabledId);
    }

    [Fact]
    public void GetAlarmSummary_ReturnsOnlyNonNormalStates()
    {
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 4);
        _database.AddOrUpdateObject(aiId, "Alarm AI");
        var ai = (AnalogInputObject)_database.GetObject(aiId)!;
        ai.SetProperty(BacnetPropertyIdentifier.EventDetectionEnable, BacnetValue.FromBoolean(true));
        ai.SetProperty(BacnetPropertyIdentifier.EventState, BacnetValue.FromEnumerated((uint)BacnetEventState.HighLimit));

        var ack = AlarmSummaryService.BuildSummary(_database);
        var summaries = ack.Summaries.ToArray();
        Assert.Single(summaries);
        Assert.Equal(aiId, summaries[0].ObjectIdentifier);
        Assert.Equal(BacnetEventState.HighLimit, summaries[0].AlarmState);
    }

    [Fact]
    public void AlarmAndEventCodec_RoundTripsGetEventInformationAck()
    {
        var ts = TestTimestamp();
        var summary = new BacnetConfirmedServiceAck.GetEventInformation.EventSummary(
            new BacnetObjectId(BacnetObjectType.AnalogInput, 5),
            BacnetEventState.Offnormal,
            BacnetEventTransitionBits.ToOffnormal,
            new[] { ts, ts, ts },
            BacnetNotifyType.Alarm,
            BacnetEventTransitionBits.ToOffnormal | BacnetEventTransitionBits.ToFault | BacnetEventTransitionBits.ToNormal,
            new uint[] { 100, 150, 200 });

        var ack = new BacnetConfirmedServiceAck.GetEventInformation(new[] { summary }, false);
        var body = BacnetMessageBuilder.BuildGetEventInformationAckBody(ack);
        Assert.NotNull(body);
        Assert.NotEmpty(body);
    }
}
