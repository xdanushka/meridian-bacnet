namespace Bacnet.Core;

// ─────────────────────────────────────────────────────────────────────────────
// Concrete BACnet CHOICE types: BACnetOptionalXxx ::= CHOICE { null NULL, ... }
// Each is a thin named wrapper over BacnetOptional<T> so that:
//   • code remains readable (BacnetOptionalUnsigned, not BacnetOptional<uint>)
//   • the ASHRAE type name appears in property class declarations and codec logs
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// BACnetOptionalUnsigned ::= CHOICE { null NULL, unsigned Unsigned }<br/>
/// Used by: Current_Command_Priority (prop 58).
/// </summary>
public readonly struct BacnetOptionalUnsigned : IEquatable<BacnetOptionalUnsigned>
{
    private readonly BacnetOptional<uint> _inner;

    public static BacnetOptionalUnsigned Null    { get; } = new(BacnetOptional<uint>.Null);
    public static BacnetOptionalUnsigned FromValue(uint v) => new(BacnetOptional<uint>.FromValue(v));
    public static implicit operator BacnetOptionalUnsigned(uint v)  => FromValue(v);
    public static implicit operator BacnetOptionalUnsigned(uint? v) => v.HasValue ? FromValue(v.Value) : Null;

    public bool IsNull  => _inner.IsNull;
    public uint Value   => _inner.Value;

    private BacnetOptionalUnsigned(BacnetOptional<uint> inner) => _inner = inner;

    public bool Equals(BacnetOptionalUnsigned other) => _inner.Equals(other._inner);
    public override bool Equals(object? obj) => obj is BacnetOptionalUnsigned o && Equals(o);
    public override int GetHashCode() => _inner.GetHashCode();
    public override string ToString() => _inner.ToString();
    public static bool operator ==(BacnetOptionalUnsigned l, BacnetOptionalUnsigned r) => l.Equals(r);
    public static bool operator !=(BacnetOptionalUnsigned l, BacnetOptionalUnsigned r) => !l.Equals(r);
}

/// <summary>
/// BACnetOptionalREAL ::= CHOICE { null NULL, real REAL }<br/>
/// Used by: High_Limit, Low_Limit, Deadband — when present-value checks are disabled.
/// </summary>
public readonly struct BacnetOptionalReal : IEquatable<BacnetOptionalReal>
{
    private readonly BacnetOptional<float> _inner;

    public static BacnetOptionalReal Null { get; } = new(BacnetOptional<float>.Null);
    public static BacnetOptionalReal FromValue(float v) => new(BacnetOptional<float>.FromValue(v));
    public static implicit operator BacnetOptionalReal(float v) => FromValue(v);

    public bool  IsNull => _inner.IsNull;
    public float Value  => _inner.Value;

    private BacnetOptionalReal(BacnetOptional<float> inner) => _inner = inner;

    public bool Equals(BacnetOptionalReal other) => _inner.Equals(other._inner);
    public override bool Equals(object? obj) => obj is BacnetOptionalReal o && Equals(o);
    public override int GetHashCode() => _inner.GetHashCode();
    public override string ToString() => _inner.ToString();
    public static bool operator ==(BacnetOptionalReal l, BacnetOptionalReal r) => l.Equals(r);
    public static bool operator !=(BacnetOptionalReal l, BacnetOptionalReal r) => !l.Equals(r);
}

/// <summary>
/// BACnetOptionalBinaryPV ::= CHOICE { null NULL, binary-pv BACnetBinaryPV }<br/>
/// Used by: Feedback_Value (prop 40) on Binary Output/Value objects.
/// </summary>
public readonly struct BacnetOptionalBinaryPV : IEquatable<BacnetOptionalBinaryPV>
{
    private readonly BacnetOptional<BacnetBinaryPV> _inner;

    public static BacnetOptionalBinaryPV Null { get; } = new(BacnetOptional<BacnetBinaryPV>.Null);
    public static BacnetOptionalBinaryPV FromValue(BacnetBinaryPV v) => new(BacnetOptional<BacnetBinaryPV>.FromValue(v));
    public static implicit operator BacnetOptionalBinaryPV(BacnetBinaryPV v) => FromValue(v);

    public bool          IsNull => _inner.IsNull;
    public BacnetBinaryPV Value => _inner.Value;

    private BacnetOptionalBinaryPV(BacnetOptional<BacnetBinaryPV> inner) => _inner = inner;

    public bool Equals(BacnetOptionalBinaryPV other) => _inner.Equals(other._inner);
    public override bool Equals(object? obj) => obj is BacnetOptionalBinaryPV o && Equals(o);
    public override int GetHashCode() => _inner.GetHashCode();
    public override string ToString() => _inner.ToString();
    public static bool operator ==(BacnetOptionalBinaryPV l, BacnetOptionalBinaryPV r) => l.Equals(r);
    public static bool operator !=(BacnetOptionalBinaryPV l, BacnetOptionalBinaryPV r) => !l.Equals(r);
}

/// <summary>
/// BACnetOptionalCharacterString ::= CHOICE { null NULL, characterstring CharacterString }<br/>
/// Used by: Profile_Name (prop 168), Device_Type (prop 31) optional variants.
/// </summary>
public readonly struct BacnetOptionalCharacterString : IEquatable<BacnetOptionalCharacterString>
{
    // CharacterString is a reference type so we can't use BacnetOptional<string?> directly
    // (BacnetOptional<T> requires T : struct). We hold it inline.
    private readonly string? _value;
    public bool IsNull => _value == null;
    public string Value => _value ?? throw new InvalidOperationException("BACnetOptionalCharacterString value is Null.");

    public static BacnetOptionalCharacterString Null { get; } = default;
    public static BacnetOptionalCharacterString FromValue(string value)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));
        return new BacnetOptionalCharacterString(value);
    }
    public static implicit operator BacnetOptionalCharacterString(string value) => FromValue(value);

    private BacnetOptionalCharacterString(string value) => _value = value;

    public bool Equals(BacnetOptionalCharacterString other) =>
        string.Equals(_value, other._value, StringComparison.Ordinal);
    public override bool Equals(object? obj) => obj is BacnetOptionalCharacterString o && Equals(o);
    public override int GetHashCode() => _value?.GetHashCode() ?? 0;
    public override string ToString() => _value ?? "Null";
    public static bool operator ==(BacnetOptionalCharacterString l, BacnetOptionalCharacterString r) => l.Equals(r);
    public static bool operator !=(BacnetOptionalCharacterString l, BacnetOptionalCharacterString r) => !l.Equals(r);
}
