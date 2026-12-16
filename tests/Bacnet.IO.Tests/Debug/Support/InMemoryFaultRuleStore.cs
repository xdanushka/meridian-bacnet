// Test copy of the Meridian.Desktop fault-injection code, used to exercise the library's debug hooks.
using System.Collections.Concurrent;
using Bacnet.Core;

namespace Bacnet.Client.Debug;

public sealed class InMemoryFaultRuleStore : IFaultRuleStore
{
    private readonly ConcurrentDictionary<Guid, FaultRule> _rules = new();

    public IReadOnlyList<FaultRule> GetRules(BacnetObjectId? objectId = null)
    {
        var all = _rules.Values.ToList();
        if (objectId == null)
            return all;

        return all
            .Where(r => r.ObjectId == null || r.ObjectId.Value == objectId.Value)
            .ToList();
    }

    public void Upsert(FaultRule rule) => _rules[rule.Id] = rule;

    public bool Remove(Guid id) => _rules.TryRemove(id, out _);

    public void Clear(BacnetObjectId? objectId = null)
    {
        if (objectId == null)
        {
            _rules.Clear();
            return;
        }

        foreach (var pair in _rules)
        {
            if (pair.Value.ObjectId == objectId)
                _rules.TryRemove(pair.Key, out _);
        }
    }
}
