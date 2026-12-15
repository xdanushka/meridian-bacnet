using System.Collections.Concurrent;
using Bacnet.Client.Database;
using Bacnet.Core;

namespace Bacnet.Client.Runtime;

public sealed class ObjectRuntimeScheduler : IObjectRuntimeScheduler, IAsyncDisposable
{
    private readonly BacnetObjectDatabase _database;
    private readonly TimeSpan _tickInterval;
    private readonly int _maxEvaluationsPerTick;
    private readonly ConcurrentDictionary<BacnetObjectId, IPeriodicRuntimeParticipant> _participants = new();
    private readonly ConcurrentDictionary<BacnetObjectId, ITickable> _tickables = new();
    private readonly List<Action> _secondaryTicks = new();
    private readonly object _secondaryLock = new();
    private CancellationTokenSource? _cts;
    private Task? _loop;

    public ObjectRuntimeScheduler(
        BacnetObjectDatabase database,
        TimeSpan? tickInterval = null,
        int maxEvaluationsPerTick = 500)
    {
        _database = database;
        _tickInterval = tickInterval ?? TimeSpan.FromSeconds(1);
        _maxEvaluationsPerTick = maxEvaluationsPerTick;
    }

    public void Register(IPeriodicRuntimeParticipant participant) =>
        _participants[participant.ObjectId] = participant;

    public void Unregister(BacnetObjectId objectId) =>
        _participants.TryRemove(objectId, out _);

    public void RegisterTickable(ITickable tickable, BacnetObjectId objectId) =>
        _tickables[objectId] = tickable;

    public void UnregisterTickable(BacnetObjectId objectId) =>
        _tickables.TryRemove(objectId, out _);

    public void RegisterSecondaryTick(Action tick)
    {
        lock (_secondaryLock)
        {
            if (!_secondaryTicks.Contains(tick))
            {
                _secondaryTicks.Add(tick);
            }
        }
    }

    public void UnregisterSecondaryTick(Action tick)
    {
        lock (_secondaryLock)
        {
            _secondaryTicks.Remove(tick);
        }
    }

    public void Start()
    {
        if (_loop != null)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _loop = Task.Run(() => RunLoopAsync(_cts.Token));
    }

    public async Task StopAsync()
    {
        if (_cts == null)
        {
            return;
        }

        _cts.Cancel();
        if (_loop != null)
        {
            try
            {
                await _loop.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected on shutdown
            }
        }

        _cts.Dispose();
        _cts = null;
        _loop = null;
        _participants.Clear();
        _tickables.Clear();
        lock (_secondaryLock)
        {
            _secondaryTicks.Clear();
        }
    }

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_tickInterval);
        while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
        {
            var deviceNow = GetDeviceNow();
            EvaluateParticipants(deviceNow);
            EvaluateTickables();
            RunSecondaryTicks();
        }
    }

    private DateTime GetDeviceNow()
    {
        var devObj = _database.GetAllObjects().OfType<DeviceObject>().FirstOrDefault();
        return devObj?.GetCurrentDeviceDateTime() ?? DateTime.Now;
    }

    private void EvaluateParticipants(DateTime deviceNow)
    {
        var evaluated = 0;
        foreach (var participant in _participants.Values)
        {
            if (evaluated >= _maxEvaluationsPerTick)
            {
                break;
            }

            if (!participant.IsRuntimeActive)
            {
                continue;
            }

            if (!participant.EvaluateEveryTick
                && participant.NextDueUtc is DateTime nextDue
                && nextDue > deviceNow.ToUniversalTime())
            {
                continue;
            }

            try
            {
                participant.Evaluate(deviceNow);
            }
            catch
            {
                // Suppress participant exceptions
            }

            evaluated++;
        }
    }

    private void EvaluateTickables()
    {
        foreach (var tickable in _tickables.Values)
        {
            try
            {
                tickable.Tick();
            }
            catch
            {
                // Suppress tick exceptions
            }
        }
    }

    private void RunSecondaryTicks()
    {
        Action[] snapshot;
        lock (_secondaryLock)
        {
            snapshot = _secondaryTicks.ToArray();
        }

        foreach (var tick in snapshot)
        {
            try
            {
                tick();
            }
            catch
            {
                // Suppress secondary tick exceptions
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }
}
