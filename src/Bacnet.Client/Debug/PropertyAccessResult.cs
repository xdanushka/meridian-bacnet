using Bacnet.Core;

namespace Bacnet.Client.Debug;

public sealed class PropertyAccessResult
{
    public PropertyAccessVerdict Verdict { get; init; } = PropertyAccessVerdict.Continue;
    public BacnetError? Error { get; init; }
    public BacnetRejectReason? RejectReason { get; init; }
    public BacnetAbortReason? AbortReason { get; init; }
    public TimeSpan? Delay { get; init; }

    public static PropertyAccessResult Continue { get; } = new();

    public static PropertyAccessResult FromError(BacnetErrorClass errorClass, BacnetErrorCode errorCode) =>
        new()
        {
            Verdict = PropertyAccessVerdict.Error,
            Error = new BacnetError((ushort)errorClass, (ushort)errorCode)
        };

    public static PropertyAccessResult FromError(BacnetError error) =>
        new()
        {
            Verdict = PropertyAccessVerdict.Error,
            Error = error
        };

    public static PropertyAccessResult Suppressed(TimeSpan? delay = null) =>
        new()
        {
            Verdict = PropertyAccessVerdict.SuppressResponse,
            Delay = delay
        };
}
