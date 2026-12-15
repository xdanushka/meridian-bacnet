using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class BacnetPropertyWriteValueTests
{
    [Fact]
    public void Constructor_SingleValue_ShouldInitializeCorrectly()
    {
        var reference = new BacnetPropertyReference(BacnetPropertyIdentifier.PresentValue);
        var pv = new BacnetPropertyValue(reference, BacnetValue.FromReal(42.0f));

        Assert.Equal(BacnetPropertyIdentifier.PresentValue, pv.PropertyIdentifier);
        Assert.Null(pv.PropertyArrayIndex);
        Assert.Equal(1, pv.Values.Length);
        Assert.Equal(BacnetApplicationTags.Real, pv.Values.Span[0].Tag);
        Assert.Null(pv.Priority);
    }

    [Fact]
    public void Constructor_MultipleValues_ShouldInitializeCorrectly()
    {
        var reference = new BacnetPropertyReference(BacnetPropertyIdentifier.PriorityArray);
        var values = new BacnetValue[]
        {
            BacnetValue.FromReal(1.0f),
            BacnetValue.FromReal(2.0f),
            BacnetValue.Null,
        };

        var pv = new BacnetPropertyValue(reference, values, priority: BacnetPriority.ManualOperator);

        Assert.Equal(3, pv.Values.Length);
        Assert.Equal(BacnetPriority.ManualOperator, pv.Priority);
    }


    [Fact]
    public void BacnetValue_TagRoundTrip_ShouldBeCorrect()
    {
        Assert.Equal(BacnetApplicationTags.Null,          BacnetValue.Null.Tag);
        Assert.Equal(BacnetApplicationTags.Boolean,       BacnetValue.FromBoolean(true).Tag);
        Assert.Equal(BacnetApplicationTags.UnsignedInt,   BacnetValue.FromUnsigned(42).Tag);
        Assert.Equal(BacnetApplicationTags.SignedInt,     BacnetValue.FromSigned(-5).Tag);
        Assert.Equal(BacnetApplicationTags.Real,          BacnetValue.FromReal(3.14f).Tag);
        Assert.Equal(BacnetApplicationTags.Double,        BacnetValue.FromDouble(3.14).Tag);
        Assert.Equal(BacnetApplicationTags.CharacterString, BacnetValue.FromString("hello").Tag);
        Assert.Equal(BacnetApplicationTags.Enumerated,    BacnetValue.FromEnumerated(5).Tag);
    }
}
