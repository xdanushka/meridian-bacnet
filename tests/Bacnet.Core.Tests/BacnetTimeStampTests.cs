using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class BacnetTimeStampTests
{
    [Fact]
    public void Constructor_Time_ShouldSetCorrectly()
    {
        var time = new BacnetTime(14, 30, 0, 0);
        var ts = new BacnetTimeStamp(time);

        Assert.Equal(BacnetTimeStampChoice.Time, ts.Choice);
        Assert.Equal(time, ts.Time);
        
        // Assert throws when accessing invalid fields
        Assert.Throws<InvalidOperationException>(() => ts.SequenceNumber);
        Assert.Throws<InvalidOperationException>(() => ts.DateTime);
    }

    [Fact]
    public void Constructor_SequenceNumber_ShouldSetCorrectly()
    {
        ushort seq = 42;
        var ts = new BacnetTimeStamp(seq);

        Assert.Equal(BacnetTimeStampChoice.SequenceNumber, ts.Choice);
        Assert.Equal(seq, ts.SequenceNumber);
        
        Assert.Throws<InvalidOperationException>(() => ts.Time);
    }

    [Fact]
    public void Constructor_DateTime_ShouldSetCorrectly()
    {
        var date = new BacnetDate(125, 4, 15, 2);
        var time = new BacnetTime(14, 30, 0, 0);
        var dateTime = new BacnetDateTime(date, time);
        
        var ts = new BacnetTimeStamp(dateTime);

        Assert.Equal(BacnetTimeStampChoice.DateTime, ts.Choice);
        Assert.Equal(dateTime, ts.DateTime);
        
        Assert.Throws<InvalidOperationException>(() => ts.SequenceNumber);
    }

    [Fact]
    public void Equality_ShouldObeyChoiceType()
    {
        var ts1 = new BacnetTimeStamp((ushort)42);
        var ts2 = new BacnetTimeStamp((ushort)42);
        var ts3 = new BacnetTimeStamp(new BacnetTime(10, 0, 0, 0)); 

        Assert.Equal(ts1, ts2);
        Assert.True(ts1 == ts2);
        Assert.NotEqual(ts1, ts3);
        Assert.True(ts1 != ts3);
    }
}
