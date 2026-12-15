using System;

namespace Bacnet.Core;

/// <summary>
/// Error body for WritePropertyMultiple (ASHRAE 135 Clause 15.11.2).
/// <c>WritePropertyMultiple-Error ::= SEQUENCE { error-type [0] Error, first-failed-write-attempt [1] BACnetObjectPropertyReference }</c>
/// </summary>
public readonly struct WritePropertyMultipleError : IEquatable<WritePropertyMultipleError>
{
    /// <summary>[0] The error class and code.</summary>
    public BacnetError Error { get; }

    /// <summary>[1] The first write that failed.</summary>
    public BacnetObjectPropertyReference FirstFailedWriteAttempt { get; }

    /// <summary>Initializes a WritePropertyMultiple error body.</summary>
    public WritePropertyMultipleError(BacnetError error, BacnetObjectPropertyReference firstFailedWriteAttempt)
    {
        Error = error;
        FirstFailedWriteAttempt = firstFailedWriteAttempt;
    }

    /// <inheritdoc/>
    public bool Equals(WritePropertyMultipleError other) =>
        Error.Equals(other.Error) && FirstFailedWriteAttempt.Equals(other.FirstFailedWriteAttempt);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is WritePropertyMultipleError other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Error, FirstFailedWriteAttempt);

    /// <summary>Determines if two error bodies are equal.</summary>
    public static bool operator ==(WritePropertyMultipleError left, WritePropertyMultipleError right) => left.Equals(right);

    /// <summary>Determines if two error bodies are not equal.</summary>
    public static bool operator !=(WritePropertyMultipleError left, WritePropertyMultipleError right) => !left.Equals(right);
}

/// <summary>
/// Error body shared by CreateObject (Clause 15.3.1.3.1) and by AddListElement / RemoveListElement
/// (ChangeList-Error, Clause 15.1.1.3.1):
/// <c>SEQUENCE { error-type [0] Error, first-failed-element-number [1] Unsigned }</c>.
/// </summary>
/// <remarks>
/// <see cref="FirstFailedElementNumber"/> is 1-based. It is 0 when the error is not tied to a
/// specific element (for CreateObject: not tied to an initial value).
/// </remarks>
public readonly struct BacnetElementError : IEquatable<BacnetElementError>
{
    /// <summary>[0] The error class and code.</summary>
    public BacnetError Error { get; }

    /// <summary>[1] The 1-based position of the first element that failed, or 0 if none applies.</summary>
    public uint FirstFailedElementNumber { get; }

    /// <summary>Initializes an element error body.</summary>
    public BacnetElementError(BacnetError error, uint firstFailedElementNumber = 0)
    {
        Error = error;
        FirstFailedElementNumber = firstFailedElementNumber;
    }

    /// <summary>
    /// Returns true when <paramref name="service"/> reports errors with this body
    /// (CreateObject, AddListElement, RemoveListElement).
    /// </summary>
    public static bool AppliesTo(BacnetConfirmedServiceChoice service) =>
        service is BacnetConfirmedServiceChoice.CreateObject
            or BacnetConfirmedServiceChoice.AddListElement
            or BacnetConfirmedServiceChoice.RemoveListElement;

    /// <inheritdoc/>
    public bool Equals(BacnetElementError other) =>
        Error.Equals(other.Error) && FirstFailedElementNumber == other.FirstFailedElementNumber;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetElementError other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Error, FirstFailedElementNumber);

    /// <inheritdoc/>
    public override string ToString() => $"{Error} (first failed element {FirstFailedElementNumber})";

    /// <summary>Determines if two error bodies are equal.</summary>
    public static bool operator ==(BacnetElementError left, BacnetElementError right) => left.Equals(right);

    /// <summary>Determines if two error bodies are not equal.</summary>
    public static bool operator !=(BacnetElementError left, BacnetElementError right) => !left.Equals(right);
}
