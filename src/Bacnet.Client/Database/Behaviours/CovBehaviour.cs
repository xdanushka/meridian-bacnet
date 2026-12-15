using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;
using Bacnet.Client.Database.Cov;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Runtime;

namespace Bacnet.Client.Database.Behaviours;

public class CovBehaviour : IDeviceServiceCapability, ICovSubscriptionRegistry
{
    private DeviceObject? _owner;
    private BacnetObjectDatabase? _database;
    private ProtocolServicesSupportedProperty? _servicesProperty;
    private Action? _covTickAction;

    private ActiveCovSubscriptionsProperty? _activeCovSubscriptions;
    private readonly List<CovSubscriptionState> _covSubscriptions = new();
    private readonly object _covLock = new();

    public bool IsAvailable => _owner != null;

    public BacnetServicesSupported AdvertisedServices =>
        BacnetServicesSupported.SubscribeCov |
        BacnetServicesSupported.SubscribeCovProperty |
        BacnetServicesSupported.ConfirmedCovNotification |
        BacnetServicesSupported.UnconfirmedCovNotification;

    public void Register(DeviceObject owner, ProtocolServicesSupportedProperty servicesProperty)
    {
        _owner = owner;
        _database = owner.DatabaseRef;
        _servicesProperty = servicesProperty;

        _activeCovSubscriptions = new ActiveCovSubscriptionsProperty(owner);
        owner.AddPropertyInternal(_activeCovSubscriptions);

        _servicesProperty.EnableServices(AdvertisedServices);
        _covTickAction = ProcessCovLifetimes;
        _database.RuntimeScheduler?.RegisterSecondaryTick(_covTickAction);
    }

    public void Unregister()
    {
        if (_covTickAction != null && _database?.RuntimeScheduler != null)
        {
            _database.RuntimeScheduler.UnregisterSecondaryTick(_covTickAction);
        }

        _covTickAction = null;

        if (_owner != null)
        {
            if (_activeCovSubscriptions != null) _owner.RemovePropertyInternal(_activeCovSubscriptions.PropertyId);
        }

        _servicesProperty?.DisableServices(AdvertisedServices);
    }

    private void ProcessCovLifetimes()
    {
        lock (_covLock)
        {
            bool changed = false;
            for (int i = _covSubscriptions.Count - 1; i >= 0; i--)
            {
                var sub = _covSubscriptions[i].Subscription;
                if (sub.TimeRemaining > 0)
                {
                    sub.TimeRemaining--;
                    if (sub.TimeRemaining == 0)
                    {
                        _covSubscriptions.RemoveAt(i);
                        changed = true;
                    }
                }
            }

            if (changed)
                UpdateActiveCovSubscriptionsProperty();
        }
    }

    public void AddOrUpdate(BacnetCOVSubscription newSub)
    {
        lock (_covLock)
        {
            _covSubscriptions.RemoveAll(s => MatchesIdentity(s.Subscription, newSub));
            _covSubscriptions.Add(new CovSubscriptionState(newSub));
            UpdateActiveCovSubscriptionsProperty();
        }
    }

    public void AddOrUpdateCovSubscription(BacnetCOVSubscription newSub) => AddOrUpdate(newSub);

    public bool Cancel(
        uint processId,
        BacnetRecipient recipient,
        BacnetObjectPropertyReference monitoredReference)
    {
        lock (_covLock)
        {
            int removed = _covSubscriptions.RemoveAll(s =>
                s.Subscription.SubscriberProcessIdentifier == processId &&
                s.Subscription.Recipient == recipient &&
                s.Subscription.MonitoredPropertyReference == monitoredReference);

            if (removed > 0)
                UpdateActiveCovSubscriptionsProperty();

            return removed > 0;
        }
    }

    public void CancelCovSubscription(uint processId, BacnetRecipient recipient, BacnetObjectId monitoredId)
    {
        lock (_covLock)
        {
            int removed = _covSubscriptions.RemoveAll(s =>
                s.Subscription.SubscriberProcessIdentifier == processId &&
                s.Subscription.Recipient == recipient &&
                s.Subscription.MonitoredPropertyReference.ObjectIdentifier == monitoredId);

            if (removed > 0)
                UpdateActiveCovSubscriptionsProperty();
        }
    }

    public IReadOnlyList<CovSubscriptionState> GetActiveStates()
    {
        lock (_covLock)
        {
            return _covSubscriptions.ToArray();
        }
    }

    public IReadOnlyList<BacnetCOVSubscription> GetActiveCovSubscriptions()
    {
        lock (_covLock)
        {
            return _covSubscriptions.Select(s => s.Subscription).ToArray();
        }
    }

    private void UpdateActiveCovSubscriptionsProperty()
    {
        if (_activeCovSubscriptions != null)
        {
            _activeCovSubscriptions.Value = _covSubscriptions
                .Select(s => s.Subscription)
                .ToArray();
        }
    }

    private static bool MatchesIdentity(BacnetCOVSubscription left, BacnetCOVSubscription right) =>
        left.SubscriberProcessIdentifier == right.SubscriberProcessIdentifier &&
        left.Recipient == right.Recipient &&
        left.MonitoredPropertyReference == right.MonitoredPropertyReference;

    public void Dispose()
    {
        Unregister();
    }
}
