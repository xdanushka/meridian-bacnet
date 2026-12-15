using System.Collections.Concurrent;
using Bacnet.Core;

namespace Bacnet.Client.Runtime;

public sealed class PropertySubscriptionRegistry : IPropertySubscriptionRegistry
{
    private readonly ConcurrentDictionary<(BacnetObjectId ObjectId, BacnetPropertyIdentifier Property), List<IPropertyChangeSubscriber>> _subscribers = new();

    public void Subscribe(BacnetObjectId target, BacnetPropertyIdentifier property, IPropertyChangeSubscriber subscriber)
    {
        var key = (target, property);
        var list = _subscribers.GetOrAdd(key, _ => new List<IPropertyChangeSubscriber>());
        lock (list)
        {
            if (!list.Contains(subscriber))
            {
                list.Add(subscriber);
            }
        }
    }

    public void Unsubscribe(BacnetObjectId target, BacnetPropertyIdentifier property, IPropertyChangeSubscriber subscriber)
    {
        var key = (target, property);
        if (!_subscribers.TryGetValue(key, out var list))
        {
            return;
        }

        lock (list)
        {
            list.Remove(subscriber);
            if (list.Count == 0)
            {
                _subscribers.TryRemove(key, out _);
            }
        }
    }

    public void Notify(BacnetObjectId source, BacnetPropertyIdentifier property, BacnetValue value)
    {
        var key = (source, property);
        if (!_subscribers.TryGetValue(key, out var list))
        {
            return;
        }

        IPropertyChangeSubscriber[] snapshot;
        lock (list)
        {
            snapshot = list.ToArray();
        }

        foreach (var subscriber in snapshot)
        {
            try
            {
                subscriber.OnPropertyChanged(value);
            }
            catch
            {
                // Suppress subscriber exceptions to protect write path
            }
        }
    }
}
