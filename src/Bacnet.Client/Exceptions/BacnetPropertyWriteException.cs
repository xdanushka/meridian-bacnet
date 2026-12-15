using Bacnet.Core;

namespace Bacnet.Client.Exceptions;

/// <summary>
/// Thrown when a WriteProperty operation fails with a specific BACnet error.
/// </summary>
public sealed class BacnetPropertyWriteException : Exception
{
    public BacnetErrorClass ErrorClass { get; }
    public BacnetErrorCode ErrorCode { get; }

    public BacnetPropertyWriteException(BacnetErrorClass errorClass, BacnetErrorCode errorCode, string? message = null)
        : base(message ?? $"{errorClass}/{errorCode}")
    {
        ErrorClass = errorClass;
        ErrorCode = errorCode;
    }
}
