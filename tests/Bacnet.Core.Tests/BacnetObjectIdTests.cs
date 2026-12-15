using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;


public class BacnetObjectIdTests
{
    [Fact]
    public void Constructor_ShouldPackBitsCorrectly()
    {
        // Arrange
        var type = BacnetObjectType.AnalogInput; // 0
        uint instance = 12345;

        // Act
        var objectId = new BacnetObjectId(type, instance);

        // Assert
        Assert.Equal(type, objectId.Type);
        Assert.Equal(instance, objectId.Instance);
        Assert.Equal(12345u, objectId.Id); // 0 << 22 | 12345 = 12345
    }

    [Fact]
    public void Constructor_FromRawUint_ShouldUnpackBitsCorrectly()
    {
        // Arrange
        // AnalogValue (2) << 22 = 8,388,608
        // Instance = 10
        // Raw = 8,388,618
        uint raw = (2u << 22) | 10u;

        // Act
        var objectId = new BacnetObjectId(raw);

        // Assert
        Assert.Equal(BacnetObjectType.AnalogValue, objectId.Type);
        Assert.Equal(10u, objectId.Instance);
        Assert.Equal(raw, objectId.Id);
    }

    [Fact]
    public void Constructor_ShouldThrow_IfInstanceTooLarge()
    {
        // Max instance is 4,194,303 (22 bits)
        uint maxInstance = BacnetObjectId.MaxInstance;
        
        // This should pass
        var valid = new BacnetObjectId(BacnetObjectType.Device, maxInstance);
        Assert.Equal(maxInstance, valid.Instance);

        // This should throw an ArgumentOutOfRangeException
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetObjectId(BacnetObjectType.Device, maxInstance + 1));
        Assert.Contains("4194303", ex.Message);
    }

    [Fact]
    public void Equality_ShouldWorkCorrectly()
    {
        var id1 = new BacnetObjectId(BacnetObjectType.AnalogValue, 10);
        var id2 = new BacnetObjectId(BacnetObjectType.AnalogValue, 10);
        var id3 = new BacnetObjectId(BacnetObjectType.BinaryValue, 10);

        Assert.True(id1 == id2);
        Assert.False(id1 == id3);
        Assert.True(id1.Equals(id2));
        Assert.Equal(id1.GetHashCode(), id2.GetHashCode());
    }

    [Fact]
    public void ToString_ShouldFormatProperly()
    {
        var id = new BacnetObjectId(BacnetObjectType.AnalogInput, 5);
        Assert.Equal("AnalogInput:5", id.ToString());
    }
}
