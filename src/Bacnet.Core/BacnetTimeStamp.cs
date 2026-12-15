using System;
using System.Runtime.InteropServices;

namespace Bacnet.Core;

/// <summary>
/// Specifies the active choice for a BACnetTimeStamp.
/// </summary>
public enum BacnetTimeStampChoice : byte
{
    Time = 0,
    SequenceNumber = 1,
    DateTime = 2
}

/// <summary>
/// Represents a BACnet TimeStamp CHOICE.
/// Mapped natively as a memory-optimized C-style union structure using Explicit Layout.
/// </summary>
[StructLayout(LayoutKind.Explicit)]
public readonly struct BacnetTimeStamp : IEquatable<BacnetTimeStamp>
{
    [FieldOffset(0)]
    public readonly BacnetTimeStampChoice Choice;

    // Overlapping payloads starting at offset 4 to avoid unaligned access faults
    [FieldOffset(4)]
    private readonly BacnetTime _time;

    [FieldOffset(4)]
    private readonly ushort _sequenceNumber;

    [FieldOffset(4)]
    private readonly BacnetDateTime _dateTime;

    /// <summary>
    /// Gets the Time value. Throws if the active choice is not Time.
    /// Note: This form was deprecated in version 1 revision 21 mapping.
    /// </summary>
    public BacnetTime Time => Choice == BacnetTimeStampChoice.Time ? _time : throw new InvalidOperationException("Timestamp choice is not Time.");

    /// <summary>
    /// Gets the Sequence Number value. Throws if the active choice is not SequenceNumber.
    /// </summary>
    public ushort SequenceNumber => Choice == BacnetTimeStampChoice.SequenceNumber ? _sequenceNumber : throw new InvalidOperationException("Timestamp choice is not SequenceNumber.");

    /// <summary>
    /// Gets the DateTime value. Throws if the active choice is not DateTime.
    /// </summary>
    public BacnetDateTime DateTime => Choice == BacnetTimeStampChoice.DateTime ? _dateTime : throw new InvalidOperationException("Timestamp choice is not DateTime.");

    public BacnetTimeStamp(BacnetTime time) : this()
    {
        Choice = BacnetTimeStampChoice.Time;
        _time = time;
    }

    public BacnetTimeStamp(ushort sequenceNumber) : this()
    {
        Choice = BacnetTimeStampChoice.SequenceNumber;
        _sequenceNumber = sequenceNumber;
    }

    public BacnetTimeStamp(BacnetDateTime dateTime) : this()
    {
        Choice = BacnetTimeStampChoice.DateTime;
        _dateTime = dateTime;
    }

    public bool Equals(BacnetTimeStamp other)
    {
        if (Choice != other.Choice) return false;

        return Choice switch
        {
            BacnetTimeStampChoice.Time => _time.Equals(other._time),
            BacnetTimeStampChoice.SequenceNumber => _sequenceNumber == other._sequenceNumber,
            BacnetTimeStampChoice.DateTime => _dateTime.Equals(other._dateTime),
            _ => false
        };
    }

    public override bool Equals(object? obj) => obj is BacnetTimeStamp other && Equals(other);

    public override int GetHashCode()
    {
        return Choice switch
        {
            BacnetTimeStampChoice.Time => HashCode.Combine(Choice, _time),
            BacnetTimeStampChoice.SequenceNumber => HashCode.Combine(Choice, _sequenceNumber),
            BacnetTimeStampChoice.DateTime => HashCode.Combine(Choice, _dateTime),
            _ => Choice.GetHashCode()
        };
    }

    public override string ToString()
    {
        return Choice switch
        {
            BacnetTimeStampChoice.Time => $"[Time] {_time}",
            BacnetTimeStampChoice.SequenceNumber => $"[Seq] {_sequenceNumber}",
            BacnetTimeStampChoice.DateTime => $"[DateTime] {_dateTime}",
            _ => "[Unknown]"
        };
    }

    public static bool operator ==(BacnetTimeStamp left, BacnetTimeStamp right) => left.Equals(right);
    public static bool operator !=(BacnetTimeStamp left, BacnetTimeStamp right) => !left.Equals(right);
}
