using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class BacnetPropertyReferenceTests
{
    [Fact]
    public void Constructor_WholeProperty_ShouldHaveNullIndex()
    {
        var reference = new BacnetPropertyReference(BacnetPropertyIdentifier.PresentValue);

        Assert.Equal(BacnetPropertyIdentifier.PresentValue, reference.PropertyIdentifier);
        Assert.Null(reference.PropertyArrayIndex);
        Assert.Equal("PresentValue", reference.ToString());
    }

    [Fact]
    public void Constructor_ArrayElement_ShouldSetIndex()
    {
        var reference = new BacnetPropertyReference(BacnetPropertyIdentifier.PriorityArray, 3);

        Assert.Equal(BacnetPropertyIdentifier.PriorityArray, reference.PropertyIdentifier);
        Assert.Equal(3u, reference.PropertyArrayIndex);
        Assert.Equal("PriorityArray[3]", reference.ToString());
    }

    [Fact]
    public void Equality_ShouldDistinguishByIndexPresence()
    {
        var whole      = new BacnetPropertyReference(BacnetPropertyIdentifier.PresentValue);
        var indexed    = new BacnetPropertyReference(BacnetPropertyIdentifier.PresentValue, 0);
        var same       = new BacnetPropertyReference(BacnetPropertyIdentifier.PresentValue);

        Assert.Equal(whole, same);
        Assert.True(whole == same);
        Assert.NotEqual(whole, indexed);
        Assert.True(whole != indexed);
    }
}
