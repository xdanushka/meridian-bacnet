using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;

namespace Bacnet.Client;

/// <summary>The state of one COV subscription.</summary>
/// <param name="Subscribed">True while the device accepted the subscription.</param>
/// <param name="Values">The latest value of each property the device reported.</param>
/// <param name="Updated">When the last notification arrived, or null.</param>
/// <param name="LastResponse">The answer to the last SubscribeCOV.</param>
public sealed record BacnetCovSubscriptionState(
    bool Subscribed,
    IReadOnlyDictionary<BacnetPropertyIdentifier, BacnetValue> Values,
    DateTimeOffset? Updated,
    BacnetResponse LastResponse);

/// <summary>
/// Keeps COV subscriptions for one subscriber process ID (P6): subscribes, renews before the
/// lifetime ends, retries after a refusal, cancels, and collects the values from notifications.
/// Callers call <see cref="EnsureAsync"/> as often as they read; it only sends when a renewal or a
/// retry is due. Falling back to polling while not subscribed stays with the caller.
/// </summary>
public sealed class BacnetCovSubscriptionManager : IDisposable
{
    private readonly ClientTransactionHandler _client;
    private readonly BacnetNotificationHandler _notifications;
    private readonly TimeProvider _time;
    private readonly object _gate = new();
    private readonly Dictionary<(BacnetAddress Address, uint Instance, BacnetObjectId Object), Entry> _entries = new();

    /// <summary>Creates the manager.</summary>
    /// <param name="client">The client to subscribe with.</param>
    /// <param name="notifications">The notification handler registered on the same node.</param>
    /// <param name="processId">Subscriber process identifier used for every subscription of this manager.</param>
    /// <param name="lifetime">Subscription lifetime; renewed at half of it. Default 300 s.</param>
    /// <param name="retryAfter">Wait after a refused subscription. Default 60 s.</param>
    /// <param name="confirmedNotifications">Ask for confirmed notifications.</param>
    /// <param name="timeProvider">Clock (tests use a fake one).</param>
    public BacnetCovSubscriptionManager(
        ClientTransactionHandler client,
        BacnetNotificationHandler notifications,
        uint processId,
        TimeSpan? lifetime = null,
        TimeSpan? retryAfter = null,
        bool confirmedNotifications = false,
        TimeProvider? timeProvider = null)
    {
        _client = client;
        _notifications = notifications;
        ProcessId = processId;
        Lifetime = lifetime ?? TimeSpan.FromSeconds(300);
        RetryAfter = retryAfter ?? TimeSpan.FromSeconds(60);
        ConfirmedNotifications = confirmedNotifications;
        _time = timeProvider ?? TimeProvider.System;
        _notifications.CovNotificationReceived += OnNotification;
    }

    /// <summary>The subscriber process identifier.</summary>
    public uint ProcessId { get; }
    /// <summary>The subscription lifetime.</summary>
    public TimeSpan Lifetime { get; }
    /// <summary>How long to wait before trying again after a refusal.</summary>
    public TimeSpan RetryAfter { get; }
    /// <summary>True when confirmed notifications are requested.</summary>
    public bool ConfirmedNotifications { get; }

    /// <summary>A notification updated a subscription.</summary>
    public event EventHandler<(BacnetDevice Device, BacnetObjectId Object)>? Changed;

    /// <summary>Subscribes, or renews when due, and returns the subscription's state.</summary>
    public async Task<BacnetCovSubscriptionState> EnsureAsync(BacnetDevice device, BacnetObjectId objectId, CancellationToken cancellationToken = default)
    {
        Entry entry;
        lock (_gate)
        {
            var key = (device.Address, device.Instance, objectId);
            if (!_entries.TryGetValue(key, out entry!))
            {
                entry = _entries[key] = new Entry(device);
            }
        }
        if (_time.GetUtcNow() >= entry.RenewAt)
        {
            var response = await _client.SubscribeCovAsync(device, objectId, ProcessId, (uint)Lifetime.TotalSeconds, ConfirmedNotifications,
                cancellationToken: cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                entry.LastResponse = response;
                entry.Subscribed = response.IsOk;
                entry.RenewAt = _time.GetUtcNow() + (response.IsOk ? Lifetime / 2 : RetryAfter);
            }
        }
        lock (_gate)
        {
            return new BacnetCovSubscriptionState(entry.Subscribed, new Dictionary<BacnetPropertyIdentifier, BacnetValue>(entry.Values), entry.Updated, entry.LastResponse);
        }
    }

    /// <summary>Cancels one subscription.</summary>
    public async Task RemoveAsync(BacnetDevice device, BacnetObjectId objectId, CancellationToken cancellationToken = default)
    {
        Entry? entry;
        lock (_gate)
        {
            var key = (device.Address, device.Instance, objectId);
            if (!_entries.Remove(key, out entry))
            {
                return;
            }
        }
        if (entry.Subscribed)
        {
            await _client.CancelCovSubscriptionAsync(device, objectId, ProcessId, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Cancels every subscription except the ones in <paramref name="keep"/>.</summary>
    public async Task RetainAsync(IReadOnlyCollection<(BacnetDevice Device, BacnetObjectId Object)> keep, CancellationToken cancellationToken = default)
    {
        var wanted = keep.Select(k => (k.Device.Address, k.Device.Instance, k.Object)).ToHashSet();
        List<(BacnetDevice Device, BacnetObjectId Object)> removed;
        lock (_gate)
        {
            removed = _entries.Where(e => !wanted.Contains(e.Key)).Select(e => (e.Value.Device, e.Key.Object)).ToList();
        }
        foreach (var (device, obj) in removed)
        {
            await RemoveAsync(device, obj, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Cancels every subscription.</summary>
    public Task StopAllAsync(CancellationToken cancellationToken = default) => RetainAsync(Array.Empty<(BacnetDevice, BacnetObjectId)>(), cancellationToken);

    private void OnNotification(object? sender, BacnetCovNotification notification)
    {
        if (notification.ProcessId != ProcessId)
        {
            return;
        }
        BacnetDevice? device = null;
        lock (_gate)
        {
            if (_entries.TryGetValue((notification.Source, notification.InitiatingDevice.Instance, notification.MonitoredObject), out var entry))
            {
                foreach (var value in notification.Values)
                {
                    if (value.Values.Length > 0)
                    {
                        entry.Values[value.PropertyIdentifier] = value.Values.Span[0];
                    }
                }
                entry.Updated = _time.GetUtcNow();
                device = entry.Device;
            }
        }
        if (device != null)
        {
            Changed?.Invoke(this, (device, notification.MonitoredObject));
        }
    }

    /// <summary>Stops listening for notifications (does not cancel subscriptions; see <see cref="StopAllAsync"/>).</summary>
    public void Dispose() => _notifications.CovNotificationReceived -= OnNotification;

    private sealed class Entry(BacnetDevice device)
    {
        public BacnetDevice Device { get; } = device;
        public bool Subscribed { get; set; }
        public DateTimeOffset RenewAt { get; set; } = DateTimeOffset.MinValue;
        public BacnetResponse LastResponse { get; set; }
        public Dictionary<BacnetPropertyIdentifier, BacnetValue> Values { get; } = new();
        public DateTimeOffset? Updated { get; set; }
    }
}