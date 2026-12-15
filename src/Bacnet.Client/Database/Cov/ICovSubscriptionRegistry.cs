using Bacnet.Core;

namespace Bacnet.Client.Database.Cov;

/// <summary>
/// Stores active COV subscriptions and manages subscription lifetimes.
/// </summary>
public interface ICovSubscriptionRegistry
{
    bool IsAvailable { get; }

    void AddOrUpdate(BacnetCOVSubscription subscription);

    bool Cancel(uint processId, BacnetRecipient recipient, BacnetObjectPropertyReference monitoredReference);

    IReadOnlyList<CovSubscriptionState> GetActiveStates();
}
