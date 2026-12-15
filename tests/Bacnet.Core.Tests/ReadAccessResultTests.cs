using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class ReadAccessResultTests
{
    [Fact]
    public void PropertyResult_WithSuccessValue_ShouldInitializeCorrectly()
    {
        var reference = new BacnetPropertyReference(BacnetPropertyIdentifier.PresentValue);
        var result = new BacnetReadResult(BacnetValue.FromReal(100.0f));
        var propResult = new BacnetPropertyResult(reference, result);

        Assert.True(propResult.ReadResult.IsSuccess);
        Assert.Equal(BacnetApplicationTags.Real, propResult.ReadResult.PropertyValue.Tag);
        Assert.Equal(BacnetPropertyIdentifier.PresentValue, propResult.PropertyIdentifier);
        Assert.Null(propResult.PropertyArrayIndex);
    }

    [Fact]
    public void PropertyResult_WithError_ShouldInitializeCorrectly()
    {
        var reference = new BacnetPropertyReference(BacnetPropertyIdentifier.Description);
        var error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.UnknownProperty);
        var propResult = new BacnetPropertyResult(reference, new BacnetReadResult(error));

        Assert.False(propResult.ReadResult.IsSuccess);
        Assert.Equal(error, propResult.ReadResult.PropertyAccessError);
    }

    [Fact]
    public void ReadResult_AccessingWrongChoice_ShouldThrow()
    {
        var resultAsValue = new BacnetReadResult(BacnetValue.FromBoolean(true));
        Assert.Throws<InvalidOperationException>(() => resultAsValue.PropertyAccessError);

        var resultAsError = new BacnetReadResult(new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.UnknownObject));
        Assert.Throws<InvalidOperationException>(() => resultAsError.PropertyValue);
    }

    [Fact]
    public void ReadAccessResult_ShouldAggregateResults()
    {
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);

        var results = new[]
        {
            new BacnetPropertyResult(
                new BacnetPropertyReference(BacnetPropertyIdentifier.PresentValue),
                new BacnetReadResult(BacnetValue.FromReal(23.5f))),

            new BacnetPropertyResult(
                new BacnetPropertyReference(BacnetPropertyIdentifier.OutOfService),
                new BacnetReadResult(new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.ReadAccessDenied)))
        };

        var accessResult = new ReadAccessResult(objectId, results);

        Assert.Equal(2, accessResult.Results.Length);
        Assert.True(accessResult.Results.Span[0].ReadResult.IsSuccess);
        Assert.False(accessResult.Results.Span[1].ReadResult.IsSuccess);
    }

    [Fact]
    public void BacnetError_RoundTrip_FromRawValues()
    {
        var error = new BacnetError((ushort)2, (ushort)32);
        Assert.Equal(BacnetErrorClass.Property, error.ErrorClass);
        Assert.Equal(BacnetErrorCode.UnknownProperty, error.ErrorCode);
    }
}
