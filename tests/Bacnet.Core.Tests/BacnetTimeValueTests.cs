using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class BacnetTimeValueTests
{
    [Fact]
    public void Constructor_ShouldInitializeCorrectly()
    {
        var time = new BacnetTime(14, 30, 0, 0);
        var value = BacnetValue.FromReal(42.0f);

        var timeValue = new BacnetTimeValue(time, value);

        Assert.Equal(time, timeValue.Time);
        Assert.Equal(value, timeValue.Value);
        Assert.Equal(BacnetApplicationTags.Real, timeValue.Value.Tag);
    }

    [Fact]
    public void Equality_ShouldObeyTimeAndValue()
    {
        var t1 = new BacnetTime(10, 0, 0, 0);
        var t2 = new BacnetTime(11, 0, 0, 0);
        var v1 = BacnetValue.FromBoolean(true);
        var v2 = BacnetValue.FromBoolean(false);

        var tv1 = new BacnetTimeValue(t1, v1);
        var tv2 = new BacnetTimeValue(t1, v1);
        var tv3 = new BacnetTimeValue(t1, v2);
        var tv4 = new BacnetTimeValue(t2, v1);

        Assert.Equal(tv1, tv2);
        Assert.True(tv1 == tv2);
        Assert.NotEqual(tv1, tv3);
        Assert.True(tv1 != tv3);
        Assert.NotEqual(tv1, tv4);
    }
}
