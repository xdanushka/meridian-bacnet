// Test copy of the Meridian.Desktop fault-injection code, used to exercise the library's debug hooks.
using Bacnet.Core;

namespace Bacnet.Client.Debug;

public interface IFaultRuleStore
{
    IReadOnlyList<FaultRule> GetRules(BacnetObjectId? objectId = null);

    void Upsert(FaultRule rule);

    bool Remove(Guid id);

    void Clear(BacnetObjectId? objectId = null);
}
