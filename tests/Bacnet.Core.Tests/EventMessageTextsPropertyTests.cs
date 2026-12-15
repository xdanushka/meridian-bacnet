using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Core;

namespace Bacnet.Core.Tests;

public class EventMessageTextsPropertyTests
{
    [Fact]
    public void GetFormattedValue_ReturnsReadableArrayOfStrings()
    {
        var obj = new BacnetObjectBase(new BacnetObjectId(BacnetObjectType.Device, 1));
        var property = new EventMessageTextsProperty(obj);

        property.SetText(0, "Normal");
        property.SetText(1, "Fault");
        property.SetText(2, "OffNormal");

        var formatted = property.GetFormattedValue() as Bacnet.Client.Database.Properties.FormattedValueResult;

        Assert.NotNull(formatted);
        Assert.IsType<string[]>(formatted.Value);
        Assert.Equal(new[] { "Normal", "Fault", "OffNormal" }, (string[])formatted.Value);
    }
}
