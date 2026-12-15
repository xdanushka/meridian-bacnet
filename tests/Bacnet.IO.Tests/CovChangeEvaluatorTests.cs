using Bacnet.Core;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Cov;
using Bacnet.Client.Database.Properties;
using Xunit;

namespace Bacnet.IO.Tests;

public class CovChangeEvaluatorTests
{
    private readonly CovChangeEvaluator _evaluator = new();

    [Fact]
    public void ShouldNotify_WhenAnalogPresentValueExceedsIncrement()
    {
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        var obj = new AnalogInputObject(aiId);
        obj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(10f));

        var subscription = CreateState(aiId, BacnetPropertyIdentifier.PresentValue, covIncrement: null);
        _evaluator.RecordNotificationSent(subscription, obj);

        Assert.False(_evaluator.ShouldNotify(
            subscription,
            obj,
            BacnetPropertyIdentifier.PresentValue,
            BacnetValue.FromReal(10.2f)));

        Assert.True(_evaluator.ShouldNotify(
            subscription,
            obj,
            BacnetPropertyIdentifier.PresentValue,
            BacnetValue.FromReal(10.6f)));
    }

    [Fact]
    public void ShouldNotify_WhenMonitoredPropertyIsNotPresentValue()
    {
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        var obj = new AnalogInputObject(aiId);
        obj.SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString("Sensor A"));

        var subscription = CreateState(aiId, BacnetPropertyIdentifier.Description);
        _evaluator.RecordNotificationSent(subscription, obj);

        Assert.True(_evaluator.ShouldNotify(
            subscription,
            obj,
            BacnetPropertyIdentifier.Description,
            BacnetValue.FromString("Sensor B")));

        Assert.False(_evaluator.ShouldNotify(
            subscription,
            obj,
            BacnetPropertyIdentifier.PresentValue,
            BacnetValue.FromReal(99f)));
    }

    [Fact]
    public void ShouldNotify_WhenStatusFlagsChange()
    {
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        var obj = new AnalogInputObject(aiId);

        var subscription = CreateState(aiId, BacnetPropertyIdentifier.PresentValue);
        _evaluator.RecordNotificationSent(subscription, obj);

        var flags = BacnetBitString.FromBits(new[] { true, false, false, false });
        Assert.True(_evaluator.ShouldNotify(
            subscription,
            obj,
            BacnetPropertyIdentifier.StatusFlags,
            BacnetValue.FromBitString(flags)));
    }

    private static CovSubscriptionState CreateState(
        BacnetObjectId objectId,
        BacnetPropertyIdentifier propertyId,
        float? covIncrement = 0.1f)
    {
        var subscription = new BacnetCOVSubscription(
            1,
            new BacnetRecipient(new BacnetAddress(0, new byte[] { 192, 168, 0, 1 })),
            new BacnetObjectPropertyReference(objectId, propertyId),
            false,
            0,
            covIncrement);

        return new CovSubscriptionState(subscription);
    }
}
