using System;
using Bacnet.Core;

namespace Bacnet.Client;

/// <summary>How a confirmed request ended.</summary>
public enum BacnetResponseStatus
{
    /// <summary>The device answered with a Simple-ACK or Complex-ACK.</summary>
    Ok,
    /// <summary>No answer within the timeout.</summary>
    Timeout,
    /// <summary>The device answered with an Error PDU (<see cref="BacnetResponse.Error"/>).</summary>
    Error,
    /// <summary>The device rejected the request (<see cref="BacnetResponse.RejectReason"/>).</summary>
    Reject,
    /// <summary>The transaction was aborted (<see cref="BacnetResponse.AbortReason"/>).</summary>
    Abort,
    /// <summary>No router to the device's network is known or answered.</summary>
    NoRoute,
    /// <summary>The router to the device's network reported that it is busy (Router-Busy-To-Network).</summary>
    RouterBusy,
    /// <summary>The caller cancelled the request.</summary>
    Cancelled,
    /// <summary>All 256 invoke IDs for the device have a request open.</summary>
    TooManyRequests,
    /// <summary>The request does not fit in the device's Max_APDU_Length_Accepted (requests are not segmented).</summary>
    TooLarge,
    /// <summary>The answer could not be decoded.</summary>
    InvalidResponse
}

/// <summary>The outcome of a confirmed request that returns no data.</summary>
public readonly record struct BacnetResponse
{
    /// <summary>How the request ended.</summary>
    public BacnetResponseStatus Status { get; init; }
    /// <summary>Error class and code, for <see cref="BacnetResponseStatus.Error"/>.</summary>
    public BacnetError? Error { get; init; }
    /// <summary>The reject reason (BACnetRejectReason), for <see cref="BacnetResponseStatus.Reject"/>.</summary>
    public byte? RejectReason { get; init; }
    /// <summary>The abort reason (BACnetAbortReason), for <see cref="BacnetResponseStatus.Abort"/>.</summary>
    public byte? AbortReason { get; init; }
    /// <summary>A readable description of a failure.</summary>
    public string? Message { get; init; }

    /// <summary>True for <see cref="BacnetResponseStatus.Ok"/>.</summary>
    public bool IsOk => Status == BacnetResponseStatus.Ok;

    /// <summary>A successful response.</summary>
    public static BacnetResponse Ok() => new() { Status = BacnetResponseStatus.Ok };

    /// <summary>Throws <see cref="BacnetProtocolException"/> unless the request succeeded.</summary>
    public void ThrowIfFailed()
    {
        if (!IsOk)
        {
            throw BacnetResponseExtensions.ToException(Status, Error, Message);
        }
    }

    /// <inheritdoc />
    public override string ToString() => IsOk ? "Ok" : Message ?? Status.ToString();
}

/// <summary>The outcome of a confirmed request that returns a value.</summary>
public readonly record struct BacnetResponse<T>
{
    /// <summary>How the request ended.</summary>
    public BacnetResponseStatus Status { get; init; }
    /// <summary>The value, when <see cref="IsOk"/>.</summary>
    public T? Value { get; init; }
    /// <summary>Error class and code, for <see cref="BacnetResponseStatus.Error"/>.</summary>
    public BacnetError? Error { get; init; }
    /// <summary>The reject reason, for <see cref="BacnetResponseStatus.Reject"/>.</summary>
    public byte? RejectReason { get; init; }
    /// <summary>The abort reason, for <see cref="BacnetResponseStatus.Abort"/>.</summary>
    public byte? AbortReason { get; init; }
    /// <summary>A readable description of a failure.</summary>
    public string? Message { get; init; }

    /// <summary>True for <see cref="BacnetResponseStatus.Ok"/>.</summary>
    public bool IsOk => Status == BacnetResponseStatus.Ok;

    /// <summary>A successful response with a value.</summary>
    public static BacnetResponse<T> Ok(T value) => new() { Status = BacnetResponseStatus.Ok, Value = value };

    /// <summary>A failed response.</summary>
    public static BacnetResponse<T> Failed(BacnetResponseStatus status, string message) => new() { Status = status, Message = message };

    /// <summary>The value, or a <see cref="BacnetProtocolException"/> when the request failed.</summary>
    public T GetValueOrThrow() =>
        IsOk ? Value! : throw BacnetResponseExtensions.ToException(Status, Error, Message);

    /// <summary>The same failure with another value type.</summary>
    public BacnetResponse<TOther> As<TOther>() => new()
    {
        Status = Status,
        Error = Error,
        RejectReason = RejectReason,
        AbortReason = AbortReason,
        Message = Message
    };

    /// <summary>The same outcome without the value.</summary>
    public BacnetResponse WithoutValue() => new()
    {
        Status = Status,
        Error = Error,
        RejectReason = RejectReason,
        AbortReason = AbortReason,
        Message = Message
    };

    /// <inheritdoc />
    public override string ToString() => IsOk ? $"Ok: {Value}" : Message ?? Status.ToString();
}

/// <summary>Per-request options.</summary>
public sealed record BacnetRequestOptions
{
    /// <summary>
    /// How long to wait for the answer. Null uses the local device's APDU_Timeout when the client
    /// belongs to one, else <see cref="BacnetDriverConfig.TimeoutMs"/>.
    /// </summary>
    public TimeSpan? Timeout { get; init; }
}

internal static class BacnetResponseExtensions
{
    public static BacnetProtocolException ToException(BacnetResponseStatus status, BacnetError? error, string? message) =>
        error is { } e
            ? new BacnetProtocolException(message ?? $"{status}", e)
            : new BacnetProtocolException(message ?? $"{status}");
}