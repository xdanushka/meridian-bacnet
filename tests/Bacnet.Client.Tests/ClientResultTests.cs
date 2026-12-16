using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.Client.Tests;

public class ClientResultTests
{
    private static BacnetDevice Device(byte mac, uint instance) => new(instance, new BacnetAddress(RoutedRig.RemoteNetwork, [mac]));
    private static readonly BacnetDevice B = Device(7, 2007);
    private static BacnetObjectId DeviceObject(uint instance) => new(BacnetObjectType.Device, instance);
    private static readonly BacnetObjectId Ao1 = new(BacnetObjectType.AnalogOutput, 1);

    private static async Task<RoutedRig> StartAsync()
    {
        var rig = new RoutedRig();
        await rig.StartAsync();
        rig.Client.Network.AddRoute(RoutedRig.RemoteNetwork, "IP", new BacnetAddress(0, RoutedRig.RouterMac));
        return rig;
    }

    [Fact]
    public async Task A_device_that_does_not_answer_gives_Timeout_and_leaves_no_open_transaction()
    {
        await using var rig = await StartAsync();
        var response = await rig.Transactions.ReadPropertyAsync(Device(99, 2099), DeviceObject(2099), BacnetPropertyIdentifier.ObjectName,
            options: new BacnetRequestOptions { Timeout = TimeSpan.FromMilliseconds(150) });

        Assert.Equal(BacnetResponseStatus.Timeout, response.Status);
        Assert.Equal(0, rig.Transactions.OpenTransactions);
    }

    [Fact]
    public async Task An_unknown_object_gives_Error_with_class_and_code()
    {
        await using var rig = await StartAsync();
        var response = await rig.Transactions.ReadPropertyAsync(B, new BacnetObjectId(BacnetObjectType.AnalogInput, 4000), BacnetPropertyIdentifier.PresentValue);

        Assert.Equal(BacnetResponseStatus.Error, response.Status);
        Assert.Equal(BacnetErrorClass.Object, response.Error!.Value.ErrorClass);
        Assert.Equal(BacnetErrorCode.UnknownObject, response.Error.Value.ErrorCode);
        Assert.Throws<BacnetProtocolException>(() => response.GetValueOrThrow());
    }

    [Fact]
    public async Task Cancelling_a_request_gives_Cancelled()
    {
        await using var rig = await StartAsync();
        using var cts = new CancellationTokenSource();
        var pending = rig.Transactions.ReadPropertyAsync(Device(99, 2099), DeviceObject(2099), BacnetPropertyIdentifier.ObjectName,
            options: new BacnetRequestOptions { Timeout = TimeSpan.FromSeconds(10) }, cancellationToken: cts.Token);
        cts.Cancel();

        Assert.Equal(BacnetResponseStatus.Cancelled, (await pending).Status);
    }

    [Fact]
    public async Task An_unreachable_network_gives_NoRoute()
    {
        await using var rig = await StartAsync();
        rig.Client.Network.RouteDiscoveryTimeout = TimeSpan.FromMilliseconds(100);
        var response = await rig.Transactions.ReadPropertyAsync(new BacnetDevice(1, new BacnetAddress(77, [1])), DeviceObject(1), BacnetPropertyIdentifier.ObjectName);

        Assert.Equal(BacnetResponseStatus.NoRoute, response.Status);
    }

    [Fact]
    public async Task Invoke_ids_with_an_open_request_are_not_reused()
    {
        await using var rig = await StartAsync();
        var silent = Device(99, 2099);
        var options = new BacnetRequestOptions { Timeout = TimeSpan.FromSeconds(3) };
        var open = Enumerable.Range(0, 256)
            .Select(_ => rig.Transactions.ReadPropertyAsync(silent, DeviceObject(2099), BacnetPropertyIdentifier.ObjectName, options: options))
            .ToArray();

        var extra = await rig.Transactions.ReadPropertyAsync(silent, DeviceObject(2099), BacnetPropertyIdentifier.ObjectName, options: options);

        Assert.Equal(BacnetResponseStatus.TooManyRequests, extra.Status);
        Assert.Equal(256, rig.Transactions.OpenTransactions);
        await Task.WhenAll(open);
    }

    [Fact]
    public async Task Writing_null_at_a_priority_relinquishes_it()
    {
        await using var rig = await StartAsync();
        var priority = (BacnetPriority)8;

        Assert.True((await rig.Transactions.WritePropertyAsync(B, Ao1, BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(42f), priority: priority)).IsOk);
        var commanded = await rig.Transactions.ReadPropertyAsync(B, Ao1, BacnetPropertyIdentifier.PriorityArray, 8);
        Assert.Equal(42f, Convert.ToSingle(commanded.GetValueOrThrow().RawValue));

        Assert.True((await rig.Transactions.WritePropertyAsync(B, Ao1, BacnetPropertyIdentifier.PresentValue, BacnetValue.Null, priority: priority)).IsOk);
        var relinquished = await rig.Transactions.ReadPropertyAsync(B, Ao1, BacnetPropertyIdentifier.PriorityArray, 8);
        Assert.Equal(BacnetApplicationTags.Null, relinquished.GetValueOrThrow().Tag);
    }

    [Fact]
    public async Task ReadPropertyMultiple_reads_several_objects_in_one_request()
    {
        await using var rig = await StartAsync();
        var specs = new[]
        {
            new ReadAccessSpecification(DeviceObject(2007), [new BacnetPropertyReference(BacnetPropertyIdentifier.ObjectName)]),
            new ReadAccessSpecification(Ao1, [new BacnetPropertyReference(BacnetPropertyIdentifier.PresentValue), new BacnetPropertyReference(BacnetPropertyIdentifier.Units)])
        };

        var response = await rig.Transactions.ReadPropertyMultipleAsync(B, specs);

        var results = response.GetValueOrThrow();
        Assert.Equal(2, results.Count);
        Assert.Equal(Ao1, results[1].ObjectIdentifier);
        Assert.Equal(2, results[1].Results.Length);
    }

    [Fact]
    public async Task A_request_larger_than_the_devices_max_APDU_is_not_sent()
    {
        await using var rig = await StartAsync();
        var small = new BacnetDevice(2007, new BacnetAddress(RoutedRig.RemoteNetwork, [7])) { MaxApdu = 50 };
        var props = Enumerable.Range(0, 40).Select(_ => BacnetPropertyIdentifier.ObjectName).ToArray();

        var response = await rig.Transactions.ReadPropertyMultipleAsync(small, DeviceObject(2007), props);

        Assert.Equal(BacnetResponseStatus.TooLarge, response.Status);
    }

    [Fact]
    public async Task Composite_reads_return_the_object_list_and_all_properties()
    {
        await using var rig = await StartAsync();

        var objects = (await rig.Transactions.ReadObjectListAsync(B)).GetValueOrThrow();
        Assert.Contains(DeviceObject(2007), objects);
        Assert.Contains(Ao1, objects);

        var properties = (await rig.Transactions.ReadAllPropertiesAsync(B, Ao1)).GetValueOrThrow();
        Assert.Contains(properties, p => p.Property == BacnetPropertyIdentifier.PresentValue && p.IsOk);
    }
}