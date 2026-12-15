using System;

namespace Bacnet.Core;

/// <summary>
/// Specifies an object and the properties to be read from it.
/// Defined in ASHRAE 135-2020 as BACnetReadAccessSpecification.
/// </summary>
public readonly struct ReadAccessSpecification
{
    public BacnetObjectId ObjectIdentifier { get; }
    public ReadOnlyMemory<BacnetPropertyReference> ListOfPropertyReferences { get; }

    public ReadAccessSpecification(BacnetObjectId objectIdentifier, BacnetPropertyReference[] listOfPropertyReferences)
    {
        ObjectIdentifier = objectIdentifier;
        ListOfPropertyReferences = listOfPropertyReferences;
    }
}

/// <summary>
/// Specifies an object and the properties/values to be written to it.
/// Defined in ASHRAE 135-2020 as BACnetWriteAccessSpecification.
/// </summary>
public readonly struct WriteAccessSpecification
{
    public BacnetObjectId ObjectIdentifier { get; }
    public ReadOnlyMemory<BacnetPropertyValue> ListOfProperties { get; }

    public WriteAccessSpecification(BacnetObjectId objectIdentifier, BacnetPropertyValue[] listOfProperties)
    {
        ObjectIdentifier = objectIdentifier;
        ListOfProperties = listOfProperties;
    }
}
