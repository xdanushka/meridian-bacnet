using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnetNameValue construct consisting of a tag name and an optional value.
/// Used for object tagging as defined in ASHRAE 135-2020 Clause Y.1.4.
/// </summary>
public struct BacnetNameValue : IEquatable<BacnetNameValue>
{
    public string Name { get; set; }
    
    /// <summary>
    /// Optional tag value. If this represents a semantic tag, the value is null.
    /// </summary>
    public BacnetValue? Value { get; set; }

    public BacnetNameValue(string name, BacnetValue? value = null)
    {
        Name = name;
        Value = value;
    }

    public bool Equals(BacnetNameValue other) =>
        Name == other.Name && Nullable.Equals(Value, other.Value);

    public override bool Equals(object? obj) => obj is BacnetNameValue other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Name, Value);
    public override string ToString() => Value.HasValue ? $"{Name}={Value.Value.RawValue}" : Name;
}
