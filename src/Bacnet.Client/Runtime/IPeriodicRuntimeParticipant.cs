using Bacnet.Core;

namespace Bacnet.Client.Runtime;

public interface IPeriodicRuntimeParticipant
{
    BacnetObjectId ObjectId { get; }
    bool IsRuntimeActive { get; }
    DateTime? NextDueUtc { get; }

    /// <summary>
    /// When true, the runtime scheduler evaluates every tick instead of waiting for <see cref="NextDueUtc"/>.
    /// Used by schedules so a missed transition does not leave Present_Value stale until the next due time.
    /// </summary>
    bool EvaluateEveryTick => false;

    void Evaluate(DateTime deviceNow);
}
