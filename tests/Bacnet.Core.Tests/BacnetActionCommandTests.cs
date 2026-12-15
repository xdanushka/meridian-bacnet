using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class BacnetActionCommandTests
{
    [Fact]
    public void Constructor_WithValidArguments_ShouldInitializeCorrectly()
    {
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogOutput, 1);
        var value = BacnetValue.FromReal(42.0f);

        var command = new BacnetActionCommand(
            objectIdentifier: objectId,
            propertyIdentifier: BacnetPropertyIdentifier.PresentValue,
            propertyValue: value,
            quitOnFailure: true,
            writeSuccessful: false,
            priority: BacnetPriority.ManualOperator
        );

        Assert.Equal(objectId, command.ObjectIdentifier);
        Assert.Equal(BacnetPropertyIdentifier.PresentValue, command.PropertyIdentifier);
        Assert.Equal(value, command.PropertyValue);
        Assert.True(command.QuitOnFailure);
        Assert.False(command.WriteSuccessful);
        Assert.Equal(BacnetPriority.ManualOperator, command.Priority);
    }

    [Fact]
    public void Constructor_WithInvalidDeviceIdentifier_ShouldThrow()
    {
        var invalidDeviceId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogOutput, 1);

        var ex = Assert.Throws<ArgumentException>(() => new BacnetActionCommand(
            objectIdentifier: objectId,
            propertyIdentifier: BacnetPropertyIdentifier.PresentValue,
            propertyValue: BacnetValue.Null,
            quitOnFailure: false,
            writeSuccessful: false,
            deviceIdentifier: invalidDeviceId
        ));

        Assert.Contains("must be of type 'Device'", ex.Message);
    }

    
}
