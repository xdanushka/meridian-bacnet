using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties.EventEnrollment;
using Bacnet.Core;

namespace Bacnet.Core.Tests;

public class EventTimeStampsPropertyTests
{
    [Fact]
    public void GetFormattedValue_ReturnsReadableArrayOfDateTimeStrings()
    {
        var obj = new BacnetObjectBase(new BacnetObjectId(BacnetObjectType.EventEnrollment, 1));
        var property = new EventTimeStampsProperty(obj);

        Assert.Equal("Array of BACnetTimeStamp", property.PropertyType);

        var formatted = property.GetFormattedValue() as Bacnet.Client.Database.Properties.FormattedValueResult;

        Assert.NotNull(formatted);
        Assert.Equal("Array of BACnetTimeStamp", formatted.DataType);
        Assert.IsType<string[]>(formatted.Value);
        
        var stringArray = (string[])formatted.Value;
        Assert.Equal(3, stringArray.Length);
        
        // All should be string representations of unspecified datetimes
        foreach (var item in stringArray)
        {
            Assert.IsType<string>(item);
            Assert.NotEmpty(item);
        }
    }
}
