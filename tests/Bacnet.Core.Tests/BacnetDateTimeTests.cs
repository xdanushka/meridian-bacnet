using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class BacnetDateTimeTests
{
    [Fact]
    public void FromSystemDateTime_ShouldMapCorrectly()
    {
        // Create a specific instant
        var dt = new DateTime(2025, 4, 15, 14, 30, 45, 100);
        
        // Convert
        var bacnetDt = BacnetDateTime.FromDateTime(dt);

        // Assert Date Mappings
        Assert.Equal(125, bacnetDt.Date.YearOffset); // 2025 - 1900
        Assert.Equal(4, bacnetDt.Date.Month);
        Assert.Equal(15, bacnetDt.Date.Day);
        Assert.Equal(2, bacnetDt.Date.DayOfWeek); // April 15 2025 is Tuesday (2)

        // Assert Time Mappings
        Assert.Equal(14, bacnetDt.Time.Hour);
        Assert.Equal(30, bacnetDt.Time.Minute);
        Assert.Equal(45, bacnetDt.Time.Second);
        Assert.Equal(10, bacnetDt.Time.Hundredths); // 100ms / 10 = 10 hundredths
    }

    [Fact]
    public void Constructor_WithWildcards_ShouldValidateProperly()
    {
        // Wildcard for "Any day in January"
        var anyJanuary = new BacnetDate(BacnetDate.Unspecified, 1, BacnetDate.Unspecified, BacnetDate.Unspecified);
        
        // Exact time 5:00:00.00
        var fiveAm = new BacnetTime(5, 0, 0, 0);

        var bacnetDt = new BacnetDateTime(anyJanuary, fiveAm);

        Assert.Equal(BacnetDate.Unspecified, bacnetDt.Date.YearOffset);
        Assert.Equal(1, bacnetDt.Date.Month);
        Assert.Equal(BacnetDate.Unspecified, bacnetDt.Date.Day);

        Assert.Equal(5, bacnetDt.Time.Hour);
    }

    [Fact]
    public void Date_Constructor_ValidationShouldThrow()
    {
        // Invalid month 15 (1-14 allowed, or 255)
        Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetDate(100, 15, 1, 1));
        
        // Invalid Day 35 (1-32 allowed, or 255)
        Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetDate(100, 1, 35, 1));
    }

    [Fact]
    public void Time_Constructor_ValidationShouldThrow()
    {
        // Invalid hour 25 (0-24 allowed, or 255)
        Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetTime(25, 0, 0, 0));
        
        // Invalid minute 60 (0-59 allowed, or 255)
        Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetTime(12, 60, 0, 0));
    }
}
