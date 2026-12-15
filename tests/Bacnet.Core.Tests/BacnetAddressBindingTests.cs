using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class BacnetAddressBindingTests
{
    [Fact]
    public void Constructor_WithDeviceIdentifier_ShouldInitializeCorrectly()
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        var address = BacnetAddress.CreateBroadcast(2);

        var binding = new BacnetAddressBinding(deviceId, address);

        Assert.Equal(deviceId, binding.DeviceIdentifier);
        Assert.Equal(address, binding.DeviceAddress);
    }

    [Fact]
    public void Constructor_WithNonDeviceIdentifier_ShouldThrow()
    {
        var analogId = new BacnetObjectId(BacnetObjectType.AnalogInput, 5);
        var address = BacnetAddress.CreateBroadcast();

        var ex = Assert.Throws<ArgumentException>(() => new BacnetAddressBinding(analogId, address));
        Assert.Contains("must be of type 'Device'", ex.Message);
    }

    [Fact]
    public void Equality_ShouldWorkProperly()
    {
        var deviceId1 = new BacnetObjectId(BacnetObjectType.Device, 1);
        var deviceId2 = new BacnetObjectId(BacnetObjectType.Device, 2);
        var address1 = BacnetAddress.CreateBroadcast(1);

        var b1 = new BacnetAddressBinding(deviceId1, address1);
        var b2 = new BacnetAddressBinding(deviceId1, address1);
        var b3 = new BacnetAddressBinding(deviceId2, address1);

        Assert.Equal(b1, b2);
        Assert.True(b1 == b2);
        Assert.NotEqual(b1, b3);
        Assert.True(b1 != b3);
    }
}
