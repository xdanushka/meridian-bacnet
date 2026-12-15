using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class BacnetDateRangeTests
{
    [Fact]
    public void Constructor_ShouldInitializeCorrectly()
    {
        var start = new BacnetDate(125, 1, 1, 1);
        var end = new BacnetDate(125, 12, 31, 7);

        var range = new BacnetDateRange(start, end);

        Assert.Equal(start, range.StartDate);
        Assert.Equal(end, range.EndDate);
    }

    [Fact]
    public void Equality_ShouldWorkProperly()
    {
        var d1 = new BacnetDate(120, 5, 5, 2);
        var d2 = new BacnetDate(120, 6, 6, 3);
        
        var r1 = new BacnetDateRange(d1, d2);
        var r2 = new BacnetDateRange(d1, d2);
        var r3 = new BacnetDateRange(d2, d1);

        Assert.Equal(r1, r2);
        Assert.True(r1 == r2);
        Assert.NotEqual(r1, r3);
        Assert.True(r1 != r3);
    }
}
