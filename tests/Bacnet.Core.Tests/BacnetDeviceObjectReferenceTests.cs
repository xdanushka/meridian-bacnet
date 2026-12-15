using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class BacnetDeviceObjectReferenceTests
{
    [Fact]
    public void Constructor_WithDeviceIdentifier_ShouldInitializeCorrectly()
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogInput, 5);

        var reference = new BacnetDeviceObjectReference(objectId, deviceId);

        Assert.Equal(deviceId, reference.DeviceIdentifier);
        Assert.Equal(objectId, reference.ObjectIdentifier);
        Assert.True(reference.DeviceIdentifier.HasValue);
    }

    [Fact]
    public void Constructor_WithoutDeviceIdentifier_ShouldInitializeCorrectly()
    {
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogInput, 5);

        var reference = new BacnetDeviceObjectReference(objectId);

        Assert.False(reference.DeviceIdentifier.HasValue);
        Assert.Equal(objectId, reference.ObjectIdentifier);
    }

    [Fact]
    public void Constructor_WithNonDeviceIdentifier_ShouldThrow()
    {
        var invalidDeviceId = new BacnetObjectId(BacnetObjectType.AnalogInput, 5);
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogOutput, 10);

        var ex = Assert.Throws<ArgumentException>(() => new BacnetDeviceObjectReference(objectId, invalidDeviceId));
        Assert.Contains("must be of type 'Device'", ex.Message);
    }

    [Fact]
    public void Equality_ShouldWorkProperly()
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 1);
        var objectId1 = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        var objectId2 = new BacnetObjectId(BacnetObjectType.AnalogValue, 2);

        var r1 = new BacnetDeviceObjectReference(objectId1, deviceId);
        var r2 = new BacnetDeviceObjectReference(objectId1, deviceId);
        var r3 = new BacnetDeviceObjectReference(objectId2, deviceId);
        var r4 = new BacnetDeviceObjectReference(objectId1); // No device ID

        Assert.Equal(r1, r2);
        Assert.True(r1 == r2);
        Assert.NotEqual(r1, r3);
        Assert.True(r1 != r3);
        Assert.NotEqual(r1, r4);
        Assert.True(r1 != r4);
    }
}
