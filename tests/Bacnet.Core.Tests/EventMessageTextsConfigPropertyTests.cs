using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Core;

namespace Bacnet.Core.Tests;

public class EventMessageTextsConfigPropertyTests
{
    [Fact]
    public void GetFormattedValue_ReturnsReadableArrayOfStrings()
    {
        var obj = new BacnetObjectBase(new BacnetObjectId(BacnetObjectType.Device, 1));
        var property = new EventMessageTextsConfigProperty(obj);

        var formatted = property.GetFormattedValue() as Bacnet.Client.Database.Properties.FormattedValueResult;

        Assert.NotNull(formatted);
        Assert.IsType<string[]>(formatted.Value);
        Assert.Equal(new[] { "off-normal", "fault", "normal" }, (string[])formatted.Value);
    }
}
