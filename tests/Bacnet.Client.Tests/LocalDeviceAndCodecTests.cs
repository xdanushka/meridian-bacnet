using System.Collections.Concurrent;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties.Formatting;
using Bacnet.Core;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;

namespace Bacnet.Client.Tests;

public class LocalDeviceAndCodecTests
{
    private static readonly BacnetDevice B = new(2007, new BacnetAddress(RoutedRig.RemoteNetwork, [7]));

    private static async Task<RoutedRig> StartAsync()
    {
        var rig = new RoutedRig();
        await rig.StartAsync();
        rig.Client.Network.AddRoute(RoutedRig.RemoteNetwork, "IP", new BacnetAddress(0, RoutedRig.RouterMac));
        return rig;
    }

    [Fact]
    public async Task A_local_device_announces_itself_with_its_routed_address()
    {
        await using var rig = await StartAsync();
        await rig.Devices[0].AnnounceAsync();
        var until = DateTime.UtcNow.AddSeconds(2);
        while (rig.IAms.IsEmpty && DateTime.UtcNow < until) await Task.Delay(10);

        Assert.Contains((new BacnetAddress(RoutedRig.RemoteNetwork, [7]), 2007u), rig.IAms);
    }

    [Fact]
    public async Task The_configuration_file_can_be_read_for_backup()
    {
        await using var rig = await StartAsync();
        rig.Devices[0].RefreshConfigurationFile();

        var files = await rig.Transactions.ReadPropertyAsync(B, new BacnetObjectId(BacnetObjectType.Device, 2007), BacnetPropertyIdentifier.ConfigurationFiles);
        Assert.True(files.IsOk, files.ToString());
        var content = await rig.Transactions.ReadFileAsync(B, new BacnetObjectId(BacnetObjectType.File, 1));
        Assert.True(content.IsOk, content.ToString());
        Assert.True(content.Value!.Length > 100);
    }

    [Fact]
    public async Task The_object_factory_decides_what_CreateObject_may_create()
    {
        await using var rig = new RoutedRig();
        var restricted = new BacnetLocalDevice(3001, options: new BacnetLocalDeviceOptions { ObjectFactory = new NoTrendLogs() });
        restricted.Attach(rig.Hosted, [9]);
        restricted.Start();
        await rig.StartAsync();
        rig.Client.Network.AddRoute(RoutedRig.RemoteNetwork, "IP", new BacnetAddress(0, RoutedRig.RouterMac));
        var device = new BacnetDevice(3001, new BacnetAddress(RoutedRig.RemoteNetwork, [9]));

        var refused = await rig.Transactions.CreateObjectAsync(device, BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromType(BacnetObjectType.TrendLog));
        var accepted = await rig.Transactions.CreateObjectAsync(device, BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier.FromType(BacnetObjectType.AnalogValue));

        Assert.Equal(BacnetErrorCode.UnsupportedObjectType, refused.Error!.Value.ErrorCode);
        Assert.True(accepted.IsOk, accepted.ToString());
        await restricted.DisposeAsync();
    }

    private sealed class NoTrendLogs : BacnetObjectFactory
    {
        public override bool CanCreate(BacnetObjectType type) => type != BacnetObjectType.TrendLog && base.CanCreate(type);
    }

    [Fact]
    public async Task A_frame_observer_sees_traffic_in_both_directions()
    {
        await using var rig = await StartAsync();
        var frames = new ConcurrentQueue<(BacnetFrameDirection, string)>();
        rig.Client.Network.AddObserver(new Observer(frames));

        var read = await rig.Transactions.ReadPropertyAsync(B, new BacnetObjectId(BacnetObjectType.Device, 2007), BacnetPropertyIdentifier.ObjectName);

        Assert.True(read.IsOk);
        Assert.Contains((BacnetFrameDirection.Sent, "IP"), frames);
        Assert.Contains((BacnetFrameDirection.Received, "IP"), frames);
    }

    private sealed class Observer(ConcurrentQueue<(BacnetFrameDirection, string)> sink) : IBacnetFrameObserver
    {
        public void OnFrame(BacnetFrameDirection direction, string port, BacnetAddress peer, ReadOnlyMemory<byte> npdu) => sink.Enqueue((direction, port));
    }

    [Fact]
    public void Remote_values_are_formatted_and_parsed_without_a_local_object()
    {
        var units = PropertyValueFormatter.Instance.FormatRemote(BacnetPropertyIdentifier.Units, BacnetValue.FromEnumerated((uint)BacnetEngineeringUnits.DegreesCelsius));
        Assert.Equal(nameof(BacnetEngineeringUnits.DegreesCelsius), units.Value);

        var parsed = PropertyValueParser.Instance.ParseRemote(BacnetPropertyIdentifier.PresentValue, BacnetApplicationTags.Real, "21.5");
        Assert.Equal(21.5f, Convert.ToSingle(parsed.RawValue));
    }

    [Fact]
    public void Alarm_and_event_acks_use_the_standard_encoding()
    {
        var alarm = new BacnetConfirmedServiceAck.GetAlarmSummary([new BacnetConfirmedServiceAck.GetAlarmSummary.AlarmSummary(
            new BacnetObjectId(BacnetObjectType.AnalogInput, 1), BacnetEventState.HighLimit, BacnetEventTransitionBits.ToNormal)]);
        var buffer = new byte[256];
        var writer = new BacnetWriter(buffer);
        Assert.True(AlarmAndEventCodec.TryEncodeGetAlarmSummaryAck(ref writer, alarm));
        Assert.Equal(0xC4, buffer[0]); // application-tagged object identifier, no [0] wrapper
        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(AlarmAndEventClientCodec.TryDecodeGetAlarmSummaryAck(ref reader, out var decodedAlarm));
        Assert.Equal(BacnetEventState.HighLimit, decodedAlarm!.Summaries.Span[0].AlarmState);

        var stamp = new BacnetTimeStamp(BacnetDateTime.FromDateTime(new DateTime(2026, 1, 1, 12, 0, 0)));
        var summary = new BacnetConfirmedServiceAck.GetEventInformation.EventSummary(
            new BacnetObjectId(BacnetObjectType.AnalogInput, 1), BacnetEventState.HighLimit, BacnetEventTransitionBits.ToNormal,
            [stamp, stamp, stamp], BacnetNotifyType.Alarm, BacnetEventTransitionBits.ToOffnormal | BacnetEventTransitionBits.ToNormal, [1u, 2u, 3u]);
        var info = new BacnetConfirmedServiceAck.GetEventInformation([summary, summary], moreEvents: true);
        writer = new BacnetWriter(buffer);
        Assert.True(AlarmAndEventCodec.TryEncodeGetEventInformationAck(ref writer, info));
        Assert.Equal(0x0E, buffer[0]); // one [0] around the whole list
        Assert.Equal(0x19, buffer[writer.WrittenBytes - 2]); // moreEvents is context [1]
        reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(AlarmAndEventClientCodec.TryDecodeGetEventInformationAck(ref reader, out var decodedInfo));
        Assert.Equal(2, decodedInfo!.ListOfEventSummaries.Length);
        Assert.True(decodedInfo.MoreEvents);
    }
}