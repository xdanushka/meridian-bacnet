using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet application-layer error, consisting of a class and a code.
/// Defined in ASHRAE 135 Clause 18.
/// </summary>
public readonly struct BacnetError : IEquatable<BacnetError>
{
    /// <summary>
    /// The broad category of the error.
    /// </summary>
    public BacnetErrorClass ErrorClass { get; }

    /// <summary>
    /// The specific error code within the class.
    /// </summary>
    public BacnetErrorCode ErrorCode { get; }

    /// <summary>
    /// Initializes a new BACnet Error using strongly typed enums.
    /// </summary>
    /// <param name="errorClass">The error class.</param>
    /// <param name="errorCode">The error code.</param>
    public BacnetError(BacnetErrorClass errorClass, BacnetErrorCode errorCode)
    {
        ErrorClass = errorClass;
        ErrorCode = errorCode;
    }

    /// <summary>
    /// Initializes a new BACnet Error from raw wire-decoded unsigned values
    /// to support proprietary or unknown error codes received over the network.
    /// </summary>
    /// <param name="errorClass">The raw error class value.</param>
    /// <param name="errorCode">The raw error code value.</param>
    public BacnetError(ushort errorClass, ushort errorCode)
    {
        ErrorClass = (BacnetErrorClass)errorClass;
        ErrorCode = (BacnetErrorCode)errorCode;
    }

    /// <inheritdoc/>
    public bool Equals(BacnetError other)
    {
        return ErrorClass == other.ErrorClass && ErrorCode == other.ErrorCode;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetError other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(ErrorClass, ErrorCode);

    /// <summary>
    /// Returns a human-readable description of the error.
    /// </summary>
    public override string ToString() => $"{ErrorClass}: {ErrorCode}";

    /// <summary>Determines if two errors are equal.</summary>
    public static bool operator ==(BacnetError left, BacnetError right) => left.Equals(right);

    /// <summary>Determines if two errors are not equal.</summary>
    public static bool operator !=(BacnetError left, BacnetError right) => !left.Equals(right);
}
