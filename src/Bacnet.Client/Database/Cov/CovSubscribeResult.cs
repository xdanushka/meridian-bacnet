using Bacnet.Core;

namespace Bacnet.Client.Database.Cov;

public sealed class CovSubscribeResult
{
    public static CovSubscribeResult Cancelled { get; } = new(true, null, null, null);

    public static CovSubscribeResult Success(CovSubscriptionState state) =>
        new(false, null, null, state);

    public static CovSubscribeResult Error(BacnetErrorClass errorClass, BacnetErrorCode errorCode) =>
        new(false, errorClass, errorCode, null);

    private CovSubscribeResult(
        bool isCancellation,
        BacnetErrorClass? errorClass,
        BacnetErrorCode? errorCode,
        CovSubscriptionState? subscription)
    {
        IsCancellation = isCancellation;
        ErrorClass = errorClass;
        ErrorCode = errorCode;
        Subscription = subscription;
    }

    public bool IsCancellation { get; }

    public BacnetErrorClass? ErrorClass { get; }

    public BacnetErrorCode? ErrorCode { get; }

    public CovSubscriptionState? Subscription { get; }

    public bool IsSuccess => ErrorClass == null;
}
