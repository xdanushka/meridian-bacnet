using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.EventEnrollment;

/// <summary>
/// Debounces event state transitions using deadline timestamps (same pattern as intrinsic reporting).
/// </summary>
public sealed class EventEnrollmentTransitionScheduler
{
    private BacnetEventState? _pendingState;
    private DateTime? _pendingDeadlineUtc;

    public bool HasPending => _pendingState.HasValue;

    public BacnetEventState? PendingState => _pendingState;

    public void Clear() => (_pendingState, _pendingDeadlineUtc) = (null, null);

    public void Schedule(BacnetEventState target, uint delaySeconds, DateTime utcNow)
    {
        if (_pendingState == target)
            return;

        _pendingState = target;
        _pendingDeadlineUtc = utcNow.AddSeconds(delaySeconds);
    }

    public bool TryCommitDue(DateTime utcNow, out BacnetEventState committedState)
    {
        committedState = BacnetEventState.Normal;
        if (_pendingState == null || _pendingDeadlineUtc == null || utcNow < _pendingDeadlineUtc.Value)
            return false;

        committedState = _pendingState.Value;
        Clear();
        return true;
    }
}
