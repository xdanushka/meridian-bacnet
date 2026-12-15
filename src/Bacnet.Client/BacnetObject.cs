using System.Collections.Concurrent;
using Bacnet.Core;

namespace Bacnet.Client;

/// <summary>
/// Represents a BACnet Object (e.g., Analog Value 1, Device 66).
/// </summary>
public class BacnetObject
{
    public BacnetObjectId ObjectId { get; }
    
    // Optional, can be resolved from Object_Name property
    public string Name { get; set; } = "Unknown";
    
    // Optional, can be resolved from Description property
    public string Description { get; set; } = "";

    private readonly ConcurrentDictionary<BacnetPropertyIdentifier, BacnetProperty> _properties = new();

    public BacnetObject(BacnetObjectId objectId)
    {
        ObjectId = objectId;
    }

    public void AddOrUpdateProperty(BacnetProperty property)
    {
        _properties[property.PropertyIdentifier] = property;
    }

    public BacnetProperty? GetProperty(BacnetPropertyIdentifier propertyId)
    {
        return _properties.TryGetValue(propertyId, out var prop) ? prop : null;
    }

    public IReadOnlyList<BacnetProperty> Properties => _properties.Values.ToList();
}

/// <summary>
/// Represents a single property within a BACnet Object, storing its current value and data type.
/// In the future, this class will implement INotifyPropertyChanged to bind cleanly to the UI.
/// </summary>
public class BacnetProperty
{
    public BacnetPropertyIdentifier PropertyIdentifier { get; }

    /// <summary>
    /// The string representation of the value (e.g. "True", "72.4", "Active").
    /// </summary>
    public string Value { get; set; }

    /// <summary>
    /// The string representation of the underlying ASN.1 BACnet DataType (e.g. "Real", "Boolean").
    /// </summary>
    public string DataType { get; set; }

    public System.Collections.Generic.IReadOnlyDictionary<string, object>? Meta { get; set; }

    public BacnetProperty(BacnetPropertyIdentifier propertyIdentifier, string value, string dataType, System.Collections.Generic.IReadOnlyDictionary<string, object>? meta = null)
    {
        PropertyIdentifier = propertyIdentifier;
        Value = value;
        DataType = dataType;
        Meta = meta;
    }
}
