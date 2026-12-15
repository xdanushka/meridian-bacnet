namespace Bacnet.Net.SC.Hub;

internal enum ScAdmitResult
{
    Admitted,
    Replaced,
    DuplicateVmac,
    ConnectionLimit
}

/// <summary>
/// Connected sessions indexed by VMAC and device UUID. Changes happen under one lock;
/// lookups and the broadcast snapshot are lock-free.
/// </summary>
internal sealed class ScHubSessionRegistry
{
    private readonly object _gate = new();
    private readonly Dictionary<ScVmac, ScHubSession> _byVmac = new();
    private readonly Dictionary<Guid, ScHubSession> _byUuid = new();
    private volatile ScHubSession[] _snapshot = [];
    private volatile Dictionary<ScVmac, ScHubSession> _vmacSnapshot = new();

    public int Count => _snapshot.Length;

    /// <summary>Connected sessions at the time of the last change. Safe to iterate without locking.</summary>
    public ScHubSession[] Snapshot => _snapshot;

    /// <summary>
    /// Admits a session after a valid Connect-Request.
    /// A VMAC already used by a different device UUID is refused. A device UUID that is already
    /// connected replaces the old session (returned in <paramref name="replaced"/>).
    /// <paramref name="onAdmitted"/> runs under the registry lock, before the session becomes
    /// visible to other sessions, so the Connect-Accept is queued ahead of any forwarded frame.
    /// </summary>
    public ScAdmitResult TryAdmit(
        ScHubSession session,
        ScVmac vmac,
        Guid deviceUuid,
        int maxConnections,
        Action onAdmitted,
        out ScHubSession? replaced)
    {
        replaced = null;
        lock (_gate)
        {
            if (_byVmac.TryGetValue(vmac, out var vmacOwner) &&
                !ReferenceEquals(vmacOwner, session) &&
                vmacOwner.PeerDeviceUuid != deviceUuid)
            {
                return ScAdmitResult.DuplicateVmac;
            }

            _byUuid.TryGetValue(deviceUuid, out var uuidOwner);
            if (uuidOwner != null && ReferenceEquals(uuidOwner, session))
            {
                uuidOwner = null;
            }

            if (uuidOwner == null && vmacOwner != null && !ReferenceEquals(vmacOwner, session))
            {
                // Same UUID through the VMAC path (UUID entry already gone): treat as replacement.
                uuidOwner = vmacOwner;
            }

            if (uuidOwner == null && _byUuid.Count >= maxConnections)
            {
                return ScAdmitResult.ConnectionLimit;
            }

            if (uuidOwner != null)
            {
                RemoveLocked(uuidOwner);
                replaced = uuidOwner;
            }

            onAdmitted();
            _byVmac[vmac] = session;
            _byUuid[deviceUuid] = session;
            PublishLocked();
            return replaced == null ? ScAdmitResult.Admitted : ScAdmitResult.Replaced;
        }
    }

    /// <summary>Removes the session only if the registry entries still point to it.</summary>
    public bool Remove(ScHubSession session)
    {
        lock (_gate)
        {
            return RemoveLocked(session);
        }
    }

    public bool TryGetByVmac(ScVmac vmac, out ScHubSession? session)
    {
        // The forwarding path reads a copy-on-write dictionary, so it never takes the lock.
        return _vmacSnapshot.TryGetValue(vmac, out session);
    }

    public bool TryGetByUuid(Guid deviceUuid, out ScHubSession? session)
    {
        lock (_gate)
        {
            return _byUuid.TryGetValue(deviceUuid, out session);
        }
    }

    private bool RemoveLocked(ScHubSession session)
    {
        var removed = false;
        if (session.PeerVmac is { } vmac &&
            _byVmac.TryGetValue(vmac, out var byVmac) &&
            ReferenceEquals(byVmac, session))
        {
            _byVmac.Remove(vmac);
            removed = true;
        }

        if (session.PeerDeviceUuid is { } uuid &&
            _byUuid.TryGetValue(uuid, out var byUuid) &&
            ReferenceEquals(byUuid, session))
        {
            _byUuid.Remove(uuid);
            removed = true;
        }

        if (removed)
        {
            PublishLocked();
        }

        return removed;
    }

    private void PublishLocked()
    {
        _snapshot = [.. _byUuid.Values];
        _vmacSnapshot = new Dictionary<ScVmac, ScHubSession>(_byVmac);
    }
}
