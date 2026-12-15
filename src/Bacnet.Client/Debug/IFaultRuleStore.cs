using Bacnet.Core;

namespace Bacnet.Client.Debug;

public interface IFaultRuleStore
{
    IReadOnlyList<FaultRule> GetRules(BacnetObjectId? objectId = null);

    void Upsert(FaultRule rule);

    bool Remove(Guid id);

    void Clear(BacnetObjectId? objectId = null);
}
