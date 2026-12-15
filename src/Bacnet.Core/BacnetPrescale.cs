using System;

namespace Bacnet.Core;

/// <summary>
/// BACnetPrescale ::= SEQUENCE { multiplier [0] Unsigned, modulo-divide [1] Unsigned }
/// Converts input pulses into Present_Value increments.
/// </summary>
public readonly struct BacnetPrescale : IEquatable<BacnetPrescale>
{
    public uint Multiplier { get; }
    public uint ModuloDivide { get; }

    public BacnetPrescale(uint multiplier, uint moduloDivide)
    {
        Multiplier = multiplier;
        ModuloDivide = moduloDivide == 0 ? 1 : moduloDivide;
    }

    public static BacnetPrescale OneToOne { get; } = new(1, 1);

    public bool Equals(BacnetPrescale other) =>
        Multiplier == other.Multiplier && ModuloDivide == other.ModuloDivide;

    public override bool Equals(object? obj) => obj is BacnetPrescale other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Multiplier, ModuloDivide);

    public override string ToString() => $"{Multiplier}/{ModuloDivide}";

    public static bool operator ==(BacnetPrescale left, BacnetPrescale right) => left.Equals(right);
    public static bool operator !=(BacnetPrescale left, BacnetPrescale right) => !left.Equals(right);
}
