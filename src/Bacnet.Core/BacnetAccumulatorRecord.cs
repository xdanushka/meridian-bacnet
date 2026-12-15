using System;

namespace Bacnet.Core;

public enum BacnetAccumulatorStatus : uint
{
    Normal = 0,
    Starting = 1,
    Recovered = 2,
    Abnormal = 3,
    Failed = 4
}

/// <summary>
/// BACnetAccumulatorRecord ::= SEQUENCE {
///     timestamp [0] BACnetDateTime,
///     present-value [1] Unsigned,
///     accumulated-value [2] Unsigned,
///     accumulator-status [3] BACnetAccumulatorStatus
/// }
/// </summary>
public readonly struct BacnetAccumulatorRecord : IEquatable<BacnetAccumulatorRecord>
{
    public BacnetDateTime Timestamp { get; }
    public uint PresentValue { get; }
    public uint AccumulatedValue { get; }
    public BacnetAccumulatorStatus AccumulatorStatus { get; }

    public BacnetAccumulatorRecord(
        BacnetDateTime timestamp,
        uint presentValue,
        uint accumulatedValue,
        BacnetAccumulatorStatus accumulatorStatus)
    {
        Timestamp = timestamp;
        PresentValue = presentValue;
        AccumulatedValue = accumulatedValue;
        AccumulatorStatus = accumulatorStatus;
    }

    public static BacnetAccumulatorRecord StartingUninitialized { get; } = new(
        new BacnetDateTime(
            new BacnetDate(255, 255, 255, 255),
            new BacnetTime(255, 255, 255, 255)),
        0,
        0,
        BacnetAccumulatorStatus.Starting);

    public bool Equals(BacnetAccumulatorRecord other) =>
        Timestamp.Equals(other.Timestamp)
        && PresentValue == other.PresentValue
        && AccumulatedValue == other.AccumulatedValue
        && AccumulatorStatus == other.AccumulatorStatus;

    public override bool Equals(object? obj) => obj is BacnetAccumulatorRecord other && Equals(other);

    public override int GetHashCode() =>
        HashCode.Combine(Timestamp, PresentValue, AccumulatedValue, AccumulatorStatus);

    public override string ToString() =>
        $"{Timestamp} pv={PresentValue} acc={AccumulatedValue} {AccumulatorStatus}";

    public static bool operator ==(BacnetAccumulatorRecord left, BacnetAccumulatorRecord right) => left.Equals(right);
    public static bool operator !=(BacnetAccumulatorRecord left, BacnetAccumulatorRecord right) => !left.Equals(right);
}
