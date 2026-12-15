using Bacnet.Core;
using Bacnet.Client.Database.Properties;

namespace Bacnet.Client.Database;

/// <summary>
/// Catalog-composed commandable Value object. Identity is <see cref="BacnetObjectBase.ObjectId"/>.
/// </summary>
public class PrimitiveValueObject : CommandableValueObject
{
    public PrimitiveValueObject(BacnetObjectId objectId, PrimitiveValueSpec spec)
        : base(objectId, spec.DefaultValue, spec.Tag)
    {
        if (spec.HasUnits)
            AddProperty(new UnitsProperty(this, BacnetEngineeringUnits.NoUnits));

        if (spec.HasCovIncrement)
            AddProperty(new COVIncrementProperty(this, 0.5f));

        SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString($"{spec.Type} Parameter"));
    }
}
