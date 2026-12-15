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
