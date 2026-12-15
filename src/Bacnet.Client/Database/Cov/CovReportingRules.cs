using Bacnet.Core;

namespace Bacnet.Client.Database.Cov;

/// <summary>
/// COV reporting criteria from ASHRAE 135 Table 13-1 and Table 13-1a.
/// </summary>
public static class CovReportingRules
{
    public static bool SupportsSubscribeCov(BacnetObjectBase obj) =>
        obj.GetProperty(BacnetPropertyIdentifier.PresentValue) != null;

    public static bool PropertyExists(BacnetObjectBase obj, BacnetPropertyIdentifier propertyId, uint? arrayIndex)
    {
        if (arrayIndex.HasValue)
            return false;

        return obj.GetProperty(propertyId) != null;
    }

    public static CovReportingCriterion GetCriterion(BacnetObjectBase obj, BacnetPropertyIdentifier propertyId)
    {
        if (propertyId == BacnetPropertyIdentifier.PresentValue)
        {
            if (UsesPresentValueIncrement(obj.ObjectId.Type))
                return CovReportingCriterion.ByIncrement;

            if (UsesPresentValueAnyChange(obj.ObjectId.Type))
                return CovReportingCriterion.AnyChange;
        }

        var prop = obj.GetProperty(propertyId);
        if (prop == null)
            return CovReportingCriterion.AnyChange;

        return IsNumericTag(prop.ApplicationTag)
            ? CovReportingCriterion.ByIncrement
            : CovReportingCriterion.AnyChange;
    }

    public static float ResolveIncrement(
        BacnetCOVSubscription subscription,
        BacnetObjectBase obj,
        BacnetPropertyIdentifier propertyId)
    {
        if (subscription.CovIncrement.HasValue)
            return subscription.CovIncrement.Value;

        if (propertyId == BacnetPropertyIdentifier.PresentValue)
        {
            var covProp = obj.GetProperty(BacnetPropertyIdentifier.CovIncrement);
            if (covProp != null)
                return Convert.ToSingle(covProp.GetValue().RawValue);
        }

        return 0f;
    }

    private static bool UsesPresentValueIncrement(BacnetObjectType type) =>
        type is BacnetObjectType.AnalogInput
            or BacnetObjectType.AnalogOutput
            or BacnetObjectType.AnalogValue
            or BacnetObjectType.IntegerValue
            or BacnetObjectType.LargeAnalogValue
            or BacnetObjectType.PositiveIntegerValue
            or BacnetObjectType.LightingOutput
            or BacnetObjectType.Loop
            or BacnetObjectType.PulseConverter
            or BacnetObjectType.Staging;

    private static bool UsesPresentValueAnyChange(BacnetObjectType type) =>
        type is BacnetObjectType.Accumulator
            or BacnetObjectType.BinaryInput
            or BacnetObjectType.BinaryOutput
            or BacnetObjectType.BinaryValue
            or BacnetObjectType.BinaryLightingOutput
            or BacnetObjectType.MultiStateInput
            or BacnetObjectType.MultiStateOutput
            or BacnetObjectType.MultiStateValue
            or BacnetObjectType.CharacterstringValue
            or BacnetObjectType.DateValue
            or BacnetObjectType.DatePatternValue
            or BacnetObjectType.DatetimeValue
            or BacnetObjectType.DatetimePatternValue
            or BacnetObjectType.LifeSafetyPoint
            or BacnetObjectType.LifeSafetyZone
            or BacnetObjectType.OctetstringValue
            or BacnetObjectType.BitstringValue
            or BacnetObjectType.TimeValue
            or BacnetObjectType.TimePatternValue;

    private static bool IsNumericTag(BacnetApplicationTags tag) =>
        tag is BacnetApplicationTags.Real
            or BacnetApplicationTags.Double
            or BacnetApplicationTags.UnsignedInt
            or BacnetApplicationTags.SignedInt
            or BacnetApplicationTags.Enumerated;
}
