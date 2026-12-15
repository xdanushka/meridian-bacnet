using System.Linq;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.Core;

namespace Bacnet.IO.Tests;

public class PrimitiveValueObjectTests
{
    public static IEnumerable<object[]> CatalogTypes() =>
        PrimitiveValueCatalog.All.Select(s => new object[] { s.Type });

    [Fact]
    public void Catalog_HasNineTypes()
    {
        Assert.Equal(9, PrimitiveValueCatalog.All.Count);
    }

    [Theory]
    [MemberData(nameof(CatalogTypes))]
    public void Factory_CreatesCommandablePresentValueWithExpectedTag(BacnetObjectType type)
    {
        Assert.True(PrimitiveValueCatalog.TryGet(type, out var spec));
        var obj = Create(type);

        Assert.IsType<PrimitiveValueObject>(obj);

        var pv = obj.GetProperty(BacnetPropertyIdentifier.PresentValue);
        Assert.NotNull(pv);
        Assert.Equal(spec.Tag, pv.ApplicationTag);
        Assert.Equal(BacnetPropertyAccess.Commandable, pv.AccessType);
        AssertEqualValue(spec.DefaultValue, pv.GetValue());

        Assert.Equal(spec.HasUnits, obj.GetProperty(BacnetPropertyIdentifier.Units) != null);
        Assert.Equal(spec.HasCovIncrement, obj.GetProperty(BacnetPropertyIdentifier.CovIncrement) != null);
        Assert.NotNull(obj.GetProperty(BacnetPropertyIdentifier.PriorityArray));
        Assert.NotNull(obj.GetProperty(BacnetPropertyIdentifier.RelinquishDefault));
    }

    [Theory]
    [MemberData(nameof(CatalogTypes))]
    public void PriorityWrite_ThenRelinquish_RestoresDefault(BacnetObjectType type)
    {
        Assert.True(PrimitiveValueCatalog.TryGet(type, out var spec));
        var obj = Create(type);
        var written = AlternateValue(spec);

        obj.WriteProperty(BacnetPropertyIdentifier.PresentValue, written, 8);
        AssertEqualValue(written, obj.GetPropertyValue(BacnetPropertyIdentifier.PresentValue)!.Value);

        var ccp = obj.GetPropertyValue(BacnetPropertyIdentifier.CurrentCommandPriority)!.Value;
        Assert.Equal(BacnetApplicationTags.UnsignedInt, ccp.Tag);
        Assert.Equal(8u, Convert.ToUInt32(ccp.RawValue));

        obj.WriteProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.Null, 8);
        AssertEqualValue(spec.DefaultValue, obj.GetPropertyValue(BacnetPropertyIdentifier.PresentValue)!.Value);

        var after = obj.GetPropertyValue(BacnetPropertyIdentifier.CurrentCommandPriority)!.Value;
        Assert.Equal(BacnetApplicationTags.Null, after.Tag);
    }

    [Fact]
    public void ProtocolObjectTypesSupported_IncludesCatalogFlags()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        database.AddOrUpdateObject(deviceId, "Test Device");

        var raw = database.GetObject(deviceId)!
            .GetPropertyValue(BacnetPropertyIdentifier.ProtocolObjectTypesSupported)!.Value.RawValue;
        var flags = ((BacnetBitString)raw!).ToFlags<BacnetObjectTypesSupported>();

        foreach (var spec in PrimitiveValueCatalog.All)
        {
            Assert.True(flags.HasFlag(spec.SupportedFlag), spec.Type.ToString());
        }
    }

    [Theory]
    [MemberData(nameof(CatalogTypes))]
    public void SimulatorSupportedObjectTypes_IncludesCatalog(BacnetObjectType type)
    {
        Assert.True(SimulatorSupportedObjectTypes.IsSupported(type));
        Assert.True(SimulatorSupportedObjectTypes.IsDynamicallyCreatable(type));
    }

    private static BacnetObjectBase Create(BacnetObjectType type)
    {
        var factory = new BacnetObjectFactory();
        var database = new BacnetObjectDatabase(factory);
        return factory.CreateObject(new BacnetObjectId(type, 1), database);
    }

    private static BacnetValue AlternateValue(PrimitiveValueSpec spec) => spec.Tag switch
    {
        BacnetApplicationTags.SignedInt => BacnetValue.FromSigned(42),
        BacnetApplicationTags.UnsignedInt => BacnetValue.FromUnsigned(42),
        BacnetApplicationTags.Double => BacnetValue.FromDouble(42.5),
        BacnetApplicationTags.CharacterString => BacnetValue.FromString("hello"),
        BacnetApplicationTags.Date => BacnetValue.FromDate(BacnetDate.FromDateTime(new DateTime(2026, 9, 11))),
        BacnetApplicationTags.Time => BacnetValue.FromTime(new BacnetTime(12, 0, 0, 0)),
        BacnetApplicationTags.DateTime => BacnetValue.FromDateTime(
            BacnetDateTime.FromDateTime(new DateTime(2026, 9, 11, 12, 0, 0))),
        BacnetApplicationTags.BitString => BacnetValue.FromBitString(
            BacnetBitString.FromBits(new[] { true, false, true })),
        BacnetApplicationTags.OctetString => new BacnetValue(
            BacnetApplicationTags.OctetString, new byte[] { 1, 2, 3 }),
        _ => throw new InvalidOperationException($"Unexpected tag {spec.Tag}")
    };

    private static void AssertEqualValue(BacnetValue expected, BacnetValue actual)
    {
        Assert.Equal(expected.Tag, actual.Tag);
        if (expected.RawValue is byte[] expectedBytes && actual.RawValue is byte[] actualBytes)
        {
            Assert.Equal(expectedBytes, actualBytes);
            return;
        }

        Assert.Equal(expected, actual);
    }
}
