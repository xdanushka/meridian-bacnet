using System;

namespace Bacnet.Core;

/// <summary>
/// BACnetScale ::= CHOICE { float-scale [0] REAL, integer-scale [1] INTEGER }
/// Converts Accumulator Present_Value into Units.
/// </summary>
public enum BacnetScaleChoice : byte
{
    FloatScale = 0,
    IntegerScale = 1
}

public readonly struct BacnetScale : IEquatable<BacnetScale>
{
    public BacnetScaleChoice Choice { get; }
    public float FloatScale { get; }
    public int IntegerScale { get; }

    private BacnetScale(BacnetScaleChoice choice, float floatScale, int integerScale)
    {
        Choice = choice;
        FloatScale = floatScale;
        IntegerScale = integerScale;
    }

    public static BacnetScale FromFloat(float value) =>
        new(BacnetScaleChoice.FloatScale, value, 0);

    public static BacnetScale FromInteger(int value) =>
        new(BacnetScaleChoice.IntegerScale, 0f, value);

    public bool Equals(BacnetScale other) =>
        Choice == other.Choice
        && FloatScale.Equals(other.FloatScale)
        && IntegerScale == other.IntegerScale;

    public override bool Equals(object? obj) => obj is BacnetScale other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Choice, FloatScale, IntegerScale);

    public override string ToString() =>
        Choice == BacnetScaleChoice.FloatScale
            ? $"float-scale {FloatScale}"
            : $"integer-scale {IntegerScale}";

    public static bool operator ==(BacnetScale left, BacnetScale right) => left.Equals(right);
    public static bool operator !=(BacnetScale left, BacnetScale right) => !left.Equals(right);
}
