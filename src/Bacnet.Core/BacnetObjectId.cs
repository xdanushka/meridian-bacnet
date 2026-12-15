using System;

namespace Bacnet.Core;


/// <summary>
/// Represents a 32-bit BACnet Object Identifier.
/// The standard defines this as a 32-bit bit-string packed structure:
/// - Bits 22-31 (10 bits): Object Type
/// - Bits 0-21 (22 bits): Instance Number
/// </summary>
public readonly struct BacnetObjectId : IEquatable<BacnetObjectId>
{
    /// <summary>
    /// The maximum allowed instance number (22 bits, 4,194,303).
    /// </summary>
    public const uint MaxInstance = 0x3FFFFF;

    /// <summary>
    /// The maximum allowed object type (10 bits, 1023). Values 128–1023 are proprietary.
    /// </summary>
    public const uint MaxObjectType = 0x3FF;

    /// <summary>
    /// The raw 32-bit packed BACnet Object Identifier.
    /// </summary>
    public uint Id { get; }

    /// <summary>
    /// Gets the BACnet Object Type extracted from the upper 10 bits of the identifier.
    /// </summary>
    public BacnetObjectType Type => (BacnetObjectType)(Id >> 22);

    /// <summary>
    /// Gets the instance number extracted from the lower 22 bits of the identifier.
    /// </summary>
    public uint Instance => Id & MaxInstance;

    /// <summary>
    /// Initializes a new instance of <see cref="BacnetObjectId"/> from a raw 32-bit identifier.
    /// </summary>
    /// <param name="rawId">The raw packed 32-bit identifier.</param>
    public BacnetObjectId(uint rawId)
    {
        Id = rawId;
    }

    /// <summary>
    /// Initializes a new instance of <see cref="BacnetObjectId"/> by packing an Object Type and an Instance Number.
    /// </summary>
    /// <param name="type">The standard object type.</param>
    /// <param name="instance">The instance number (cannot exceed <see cref="MaxInstance"/>).</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown if the instance number exceeds 22 bits.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown if the object type exceeds 10 bits (<see cref="MaxObjectType"/>).</exception>
    public BacnetObjectId(BacnetObjectType type, uint instance)
    {
        if ((uint)type > MaxObjectType)
        {
            throw new ArgumentOutOfRangeException(nameof(type), $"BACnet object type cannot exceed {MaxObjectType}");
        }

        if (instance > MaxInstance)
        {
            throw new ArgumentOutOfRangeException(nameof(instance), $"BACnet instance number cannot exceed {MaxInstance}");
        }

        // Object Type takes the upper 10 bits.
        // Instance number takes the lower 22 bits.
        Id = ((uint)type << 22) | instance;
    }

    /// <summary>
    /// Determines whether the specified <see cref="BacnetObjectId"/> is equal to the current <see cref="BacnetObjectId"/>.
    /// </summary>
    public bool Equals(BacnetObjectId other) => Id == other.Id;

    /// <summary>
    /// Determines whether the specified object is equal to the current <see cref="BacnetObjectId"/>.
    /// </summary>
    public override bool Equals(object? obj) => obj is BacnetObjectId other && Equals(other);

    /// <summary>
    /// Serves as the default hash function.
    /// </summary>
    public override int GetHashCode() => Id.GetHashCode();

    /// <summary>
    /// Returns a formatted string representing the BACnet Object Identifier (e.g. "AnalogInput:5").
    /// </summary>
    public override string ToString() => $"{Type}:{Instance}";

    /// <summary>
    /// Parses the <see cref="ToString"/> form <c>Type:Instance</c>, e.g. <c>AnalogInput:5</c> or <c>130:5</c>
    /// for a proprietary type. The type name is case-insensitive.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when <paramref name="value"/> is null or blank.</exception>
    /// <exception cref="FormatException">Thrown when the text is not in <c>Type:Instance</c> form.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the type or instance is out of range.</exception>
    public static BacnetObjectId Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Value cannot be null or empty", nameof(value));

        var parts = value.Split(':');
        if (parts.Length != 2)
            throw new FormatException($"Invalid BacnetObjectId format: {value}. Expected Type:Instance");

        if (!Enum.TryParse<BacnetObjectType>(parts[0].Trim(), true, out var type))
            throw new FormatException($"Invalid BACnet object type '{parts[0]}' in '{value}'.");

        if (!uint.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out var instance))
            throw new FormatException($"Invalid BACnet instance number '{parts[1]}' in '{value}'.");

        return new BacnetObjectId(type, instance);
    }

    /// <summary>
    /// Determines if two identifiers are equal.
    /// </summary>
    public static bool operator ==(BacnetObjectId left, BacnetObjectId right) => left.Equals(right);

    /// <summary>
    /// Determines if two identifiers are not equal.
    /// </summary>
    public static bool operator !=(BacnetObjectId left, BacnetObjectId right) => !left.Equals(right);
}

