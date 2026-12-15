// Test copy of the Meridian.Desktop fault-injection code, used to exercise the library's debug hooks.
using Bacnet.Core;

namespace Bacnet.Client.Debug;

public sealed record FaultRule(
    Guid Id,
    BacnetObjectId? ObjectId,
    BacnetPropertyIdentifier? PropertyId,
    uint? PropertyArrayIndex,
    FaultRuleScope Scope,
    BacnetErrorClass ErrorClass,
    BacnetErrorCode ErrorCode,
    TimeSpan? ResponseDelay,
    bool SuppressResponse);
