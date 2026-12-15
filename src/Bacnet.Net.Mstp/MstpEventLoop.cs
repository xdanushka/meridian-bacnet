using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Net.Mstp;

/// <summary>Monotonic clock shared by all MS/TP components.</summary>
public static class MstpClock
{
    private static readonly long Start = Stopwatch.GetTimestamp();

    public static TimeSpan Now => Stopwatch.GetElapsedTime(Start);
}

/// <summary>Something the event loop runs: a node, a receiver, a medium.</summary>
internal interface IMstpLoopParticipant
{
    void Process(TimeSpan now);

    TimeSpan NextDeadline { get; }
}

/// <summary>
/// Dedicated thread that drives MS/TP state machines with millisecond timing. Node logic never
/// runs on the thread pool, so token passing is not delayed by other work in the process.
/// On Windows the system timer resolution is raised to 1 ms while a loop runs.
/// </summary>
internal sealed class MstpEventLoop : IDisposable
{
    private readonly ILogger _logger;
    private readonly List<IMstpLoopParticipant> _participants = [];
    private readonly ConcurrentQueue<Action> _actions = new();
    private readonly PriorityQueue<Action, TimeSpan> _timers = new();
    private readonly object _timerLock = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _thread;
    private volatile bool _running;

    public MstpEventLoop(string name, ILogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
        _thread = new Thread(Loop)
        {
            IsBackground = true,
            Name = name,
            Priority = ThreadPriority.AboveNormal
        };
    }

    public bool IsRunning => _running;

    public int ThreadId => _thread.ManagedThreadId;

    public void Start()
    {
        _running = true;
        _thread.Start();
    }

    public void Stop()
    {
        if (!_running)
        {
            return;
        }

        _running = false;
        _wake.Set();
        if (Environment.CurrentManagedThreadId != _thread.ManagedThreadId)
        {
            _thread.Join(TimeSpan.FromSeconds(2));
        }
    }

    /// <summary>Runs an action on the loop thread as soon as possible.</summary>
    public void Post(Action action)
    {
        _actions.Enqueue(action);
        _wake.Set();
    }

    /// <summary>Runs an action on the loop thread at <paramref name="due"/>.</summary>
    public void Schedule(TimeSpan due, Action action)
    {
        lock (_timerLock)
        {
            _timers.Enqueue(action, due);
        }

        _wake.Set();
    }

    /// <summary>Runs on the loop thread and waits for completion.</summary>
    public void Invoke(Action action)
    {
        if (!_running || Environment.CurrentManagedThreadId == _thread.ManagedThreadId)
        {
            action();
            return;
        }

        using var done = new ManualResetEventSlim(false);
        Exception? error = null;
        Post(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ex;
            }
            finally
            {
                done.Set();
            }
        });

        if (!done.Wait(TimeSpan.FromSeconds(5)))
        {
            throw new TimeoutException("MS/TP loop did not respond.");
        }

        if (error != null)
        {
            throw new InvalidOperationException(error.Message, error);
        }
    }

    public void Wake() => _wake.Set();

    /// <summary>Adds a participant; call on the loop thread (via <see cref="Invoke"/>) once running.</summary>
    public void Add(IMstpLoopParticipant participant) => _participants.Add(participant);

    public void Remove(IMstpLoopParticipant participant) => _participants.Remove(participant);

    public void Dispose()
    {
        Stop();
        _wake.Dispose();
    }

    private void Loop()
    {
        using var resolution = TimerResolution.Raise();
        while (_running)
        {
            try
            {
                var now = MstpClock.Now;
                while (_actions.TryDequeue(out var action))
                {
                    action();
                }

                RunDueTimers(now);

                foreach (var participant in _participants.ToArray())
                {
                    participant.Process(MstpClock.Now);
                }

                RunDueTimers(MstpClock.Now);

                var next = TimeSpan.MaxValue;
                foreach (var participant in _participants)
                {
                    var deadline = participant.NextDeadline;
                    if (deadline < next)
                    {
                        next = deadline;
                    }
                }

                lock (_timerLock)
                {
                    if (_timers.TryPeek(out _, out var due) && due < next)
                    {
                        next = due;
                    }
                }

                if (!_actions.IsEmpty)
                {
                    continue;
                }

                now = MstpClock.Now;
                if (next == TimeSpan.MaxValue)
                {
                    _wake.WaitOne(250);
                }
                else if (next > now)
                {
                    var wait = next - now;
                    _wake.WaitOne(wait > TimeSpan.FromMilliseconds(250) ? TimeSpan.FromMilliseconds(250) : wait);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "MS/TP loop error.");
                Thread.Sleep(10);
            }
        }
    }

    private void RunDueTimers(TimeSpan now)
    {
        while (true)
        {
            Action? action = null;
            lock (_timerLock)
            {
                if (_timers.TryPeek(out var next, out var due) && due <= now)
                {
                    _timers.Dequeue();
                    action = next;
                }
            }

            if (action == null)
            {
                return;
            }

            action();
        }
    }
}

/// <summary>Raises the Windows timer resolution to 1 ms for the lifetime of the handle.</summary>
internal static partial class TimerResolution
{
    private static int _users;

    public static IDisposable Raise()
    {
        if (!OperatingSystem.IsWindows())
        {
            return Handle.None;
        }

        if (Interlocked.Increment(ref _users) == 1)
        {
            try
            {
                _ = TimeBeginPeriod(1);
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                // Not available: timing falls back to the default 15.6 ms resolution.
            }
        }

        return new Handle(true);
    }

    [LibraryImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static partial uint TimeBeginPeriod(uint period);

    [LibraryImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    private static partial uint TimeEndPeriod(uint period);

    private sealed class Handle(bool active) : IDisposable
    {
        public static readonly Handle None = new(false);
        private int _disposed;

        public void Dispose()
        {
            if (!active || Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            if (Interlocked.Decrement(ref _users) == 0)
            {
                try
                {
                    _ = TimeEndPeriod(1);
                }
                catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
                {
                }
            }
        }
    }
}
