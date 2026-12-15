using Bacnet.Client.Database;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Core;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Client.Tests;

public class DiscoveryTests
{
    private static async Task Eventually(Func<bool> condition, int timeoutMs = 3000)
    {
        var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition())
        {
            if (DateTime.UtcNow > until) Assert.Fail("Condition not met in time.");
            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task Who_is_fills_the_registry_with_routed_devices_and_their_capabilities()
    {
        await using var rig = new RoutedRig();
        var registry = new BacnetDeviceRegistry();
        rig.Client.RegisterHandler(registry);
        await rig.StartAsync();

        await rig.Transactions.WhoIsAsync(destination: BacnetAddress.CreateBroadcast(0xFFFF));
        await Eventually(() => registry.Devices.Count >= 2);

        Assert.True(registry.TryGet(2007, out var b));
        Assert.Equal(new BacnetAddress(RoutedRig.RemoteNetwork, [7]), b.Address);
        Assert.True(b.MaxApdu > 0);

        Assert.True((await rig.Transactions.ReadDeviceCapabilitiesAsync(b)).IsOk);
        Assert.True(b.Supports(BacnetConfirmedServiceChoice.ReadProperty));
        Assert.True(b.Supports(BacnetConfirmedServiceChoice.ReadPropertyMultiple));
    }

    [Fact]
    public async Task Who_is_with_limits_finds_only_devices_in_the_range()
    {
        await using var rig = new RoutedRig();
        var registry = new BacnetDeviceRegistry();
        rig.Client.RegisterHandler(registry);
        await rig.StartAsync();

        await rig.Transactions.WhoIsAsync(2008, 2008, BacnetAddress.CreateBroadcast(RoutedRig.RemoteNetwork),
            new BacnetSendOptions { NextHop = new BacnetAddress(0, RoutedRig.RouterMac) });
        await Eventually(() => registry.Devices.Count >= 1);
        await Task.Delay(100);

        Assert.Equal(2008u, Assert.Single(registry.Devices).Instance);
    }

    [Fact]
    public void I_have_is_encoded_with_application_tags_and_both_forms_decode()
    {
        var request = new BacnetUnconfirmedServiceRequest.IHave(new BacnetObjectId(BacnetObjectType.Device, 5), new BacnetObjectId(BacnetObjectType.AnalogInput, 1), "AI-1");
        var buffer = new byte[64];
        var writer = new BacnetWriter(buffer);
        Assert.True(IHave.TryEncode(ref writer, request));
        // Application tag 12 (object identifier), length 4.
        Assert.Equal(0xC4, buffer[0]);

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(IHave.TryDecode(ref reader, out var decoded));
        Assert.Equal("AI-1", decoded!.ObjectName);

        var legacy = new byte[64];
        var legacyWriter = new BacnetWriter(legacy);
        Assert.True(legacyWriter.TryWriteContextObjectId(0, request.DeviceIdentifier));
        Assert.True(legacyWriter.TryWriteContextObjectId(1, request.ObjectIdentifier));
        Assert.True(legacyWriter.TryWriteContextCharacterString(2, request.ObjectName));
        var legacyReader = new BacnetReader(legacy.AsSpan(0, legacyWriter.WrittenBytes));
        Assert.True(IHave.TryDecode(ref legacyReader, out var fromLegacy));
        Assert.Equal(request.ObjectIdentifier, fromLegacy!.ObjectIdentifier);
    }

    [Fact]
    public async Task Who_has_reports_the_object_through_the_registry()
    {
        await using var rig = new RoutedRig();
        var registry = new BacnetDeviceRegistry();
        var found = new TaskCompletionSource<BacnetObjectFound>();
        registry.ObjectFound += (_, e) => found.TrySetResult(e);
        rig.Client.RegisterHandler(registry);
        await rig.StartAsync();

        await rig.Transactions.WhoHasAsync(
            BacnetUnconfirmedServiceRequest.WhoHas.ObjectChoice.FromName("AO-1"),
            new BacnetUnconfirmedServiceRequest.WhoHas.Limits(2007, 2007),
            BacnetAddress.CreateBroadcast(0xFFFF));

        var answer = await found.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(new BacnetObjectId(BacnetObjectType.AnalogOutput, 1), answer.ObjectId);
        Assert.Equal(new BacnetAddress(RoutedRig.RemoteNetwork, [7]), answer.Source);
    }

    [Fact]
    public async Task The_slave_scan_finds_devices_that_do_not_answer_who_is()
    {
        var bus = new InMemoryBus();
        await using var client = new BacnetNode(NullLogger<BacnetNode>.Instance, bus.Attach("MSTP", 1));
        var transactions = new ClientTransactionHandler(NullLogger.Instance, client, new BacnetDriverConfig());
        client.RegisterHandler(transactions);
        await using var slave = new BacnetNode(NullLogger<BacnetNode>.Instance, bus.Attach("MSTP", 5));
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 3005);
        database.AddOrUpdateObject(new DeviceObject(deviceId, database, Array.Empty<IDeviceServiceCapability>()));
        var handler = new DeviceDatabaseHandler(NullLogger.Instance, database, deviceId);
        handler.RegisterSender(slave);
        slave.RegisterHandler(handler);
        await client.StartAsync();
        await slave.StartAsync();
        var direct = await transactions.ReadPropertyAsync(new BacnetDevice(3005, new BacnetAddress(0, [5])) { Port = "MSTP" }, new BacnetObjectId(BacnetObjectType.Device, 4194303), BacnetPropertyIdentifier.ObjectIdentifier);
        Assert.True(direct.IsOk, direct.ToString());
        var registry = new BacnetDeviceRegistry("MSTP");

        var count = await registry.ScanMstpSlavesAsync(transactions, 2, 8, ownMac: 1, timeoutPerMac: TimeSpan.FromMilliseconds(150));

        Assert.Equal(1, count);
        Assert.True(registry.TryGet(3005, out var found));
        Assert.Equal(new BacnetAddress(0, [5]), found.Address);
        Assert.Equal("MSTP", found.Port);
    }
}