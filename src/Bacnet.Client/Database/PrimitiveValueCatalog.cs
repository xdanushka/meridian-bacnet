using Bacnet.Core;

namespace Bacnet.Client.Database;

/// <summary>
/// Per-type defaults and optional capabilities for primitive BACnet Value objects.
/// Adding a type is a catalog row — the commandable write path does not change.
/// </summary>
public sealed record PrimitiveValueSpec(
    BacnetObjectType Type,
    BacnetObjectTypesSupported SupportedFlag,
    BacnetApplicationTags Tag,
    BacnetValue DefaultValue,
    bool HasUnits,
    bool HasCovIncrement,
    bool SupportsNumericSimulation);

/// <summary>
/// Single source of truth for the nine primitive Value object types.
/// </summary>
public static class PrimitiveValueCatalog
{
    private static readonly IReadOnlyDictionary<BacnetObjectType, PrimitiveValueSpec> ByType;
    private static readonly PrimitiveValueSpec[] AllSpecs;

    static PrimitiveValueCatalog()
    {
        var unspecifiedDate = new BacnetDate(
            BacnetDate.Unspecified, BacnetDate.Unspecified, BacnetDate.Unspecified, BacnetDate.Unspecified);
        var unspecifiedTime = new BacnetTime(
            BacnetTime.Unspecified, BacnetTime.Unspecified, BacnetTime.Unspecified, BacnetTime.Unspecified);

        AllSpecs =
        [
            Numeric(
                BacnetObjectType.IntegerValue,
                BacnetObjectTypesSupported.IntegerValue,
                BacnetApplicationTags.SignedInt,
                BacnetValue.FromSigned(0)),
            Numeric(
                BacnetObjectType.PositiveIntegerValue,
                BacnetObjectTypesSupported.PositiveIntegerValue,
                BacnetApplicationTags.UnsignedInt,
                BacnetValue.FromUnsigned(0)),
            Numeric(
                BacnetObjectType.LargeAnalogValue,
                BacnetObjectTypesSupported.LargeAnalogValue,
                BacnetApplicationTags.Double,
                BacnetValue.FromDouble(0.0)),
            Scalar(
                BacnetObjectType.CharacterstringValue,
                BacnetObjectTypesSupported.CharacterstringValue,
                BacnetApplicationTags.CharacterString,
                BacnetValue.FromString("")),
            Scalar(
                BacnetObjectType.DateValue,
                BacnetObjectTypesSupported.DateValue,
                BacnetApplicationTags.Date,
                BacnetValue.FromDate(unspecifiedDate)),
            Scalar(
                BacnetObjectType.TimeValue,
                BacnetObjectTypesSupported.TimeValue,
                BacnetApplicationTags.Time,
                BacnetValue.FromTime(unspecifiedTime)),
            Scalar(
                BacnetObjectType.DatetimeValue,
                BacnetObjectTypesSupported.DatetimeValue,
                BacnetApplicationTags.DateTime,
                BacnetValue.FromDateTime(new BacnetDateTime(unspecifiedDate, unspecifiedTime))),
            Scalar(
                BacnetObjectType.BitstringValue,
                BacnetObjectTypesSupported.BitstringValue,
                BacnetApplicationTags.BitString,
                BacnetValue.FromBitString(BacnetBitString.FromBits([]))),
            Scalar(
                BacnetObjectType.OctetstringValue,
                BacnetObjectTypesSupported.OctetstringValue,
                BacnetApplicationTags.OctetString,
                new BacnetValue(BacnetApplicationTags.OctetString, Array.Empty<byte>())),
        ];

        ByType = AllSpecs.ToDictionary(s => s.Type);
    }

    public static IReadOnlyList<PrimitiveValueSpec> All => AllSpecs;

    public static bool TryGet(BacnetObjectType type, out PrimitiveValueSpec spec) =>
        ByType.TryGetValue(type, out spec!);

    private static PrimitiveValueSpec Numeric(
        BacnetObjectType type,
        BacnetObjectTypesSupported flag,
        BacnetApplicationTags tag,
        BacnetValue defaultValue) =>
        new(type, flag, tag, defaultValue, HasUnits: true, HasCovIncrement: true, SupportsNumericSimulation: true);

    private static PrimitiveValueSpec Scalar(
        BacnetObjectType type,
        BacnetObjectTypesSupported flag,
        BacnetApplicationTags tag,
        BacnetValue defaultValue) =>
        new(type, flag, tag, defaultValue, HasUnits: false, HasCovIncrement: false, SupportsNumericSimulation: false);
}
