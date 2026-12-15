using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Net.Mstp;

/// <summary>
/// An in-process MS/TP segment. Every attached station runs the real node state machine; the bus
/// delivers each frame to all other stations after its wire time at the configured baud rate
/// and corrupts frames that overlap (collisions). All stations run on one thread.
/// </summary>
public sealed class VirtualMstpBus : IDisposable
{
    private readonly MstpEventLoop _loop;
    private readonly List<VirtualMstpStation> _stations = [];
    private readonly ILogger _logger;
    private readonly object _observerLock = new();
    private IMstpFrameObserver[] _observers = [];
    private TimeSpan _busyUntil;
    private PendingTransmission? _inFlight;
    private long _collisions;
    private long _frames;

    /// <param name="baudRate">Line speed used for frame timing; 0 delivers frames without delay.</param>
    public VirtualMstpBus(int baudRate = MstpConstants.DefaultBaudRate, ILogger? logger = null, string name = "MS/TP virtual bus")
    {
        BaudRate = baudRate;
        _logger = logger ?? NullLogger.Instance;
        _loop = new MstpEventLoop(name, _logger);
        _loop.Start();
    }

    public int BaudRate { get; }

    public long Collisions => Interlocked.Read(ref _collisions);

    public long Frames => Interlocked.Read(ref _frames);

    public int StationCount
    {
        get
        {
            lock (_stations)
            {
                return _stations.Count;
            }
        }
    }

    internal MstpEventLoop Loop => _loop;

    private TimeSpan OctetTime => BaudRate <= 0 ? TimeSpan.Zero : TimeSpan.FromTicks(TimeSpan.TicksPerSecond * 10 / BaudRate);

    private TimeSpan Turnaround => BaudRate <= 0 ? TimeSpan.Zero : TimeSpan.FromTicks(TimeSpan.TicksPerSecond * 40 / BaudRate);

    public void AddObserver(IMstpFrameObserver observer)
    {
        lock (_observerLock)
        {
            _observers = [.. _observers, observer];
        }
    }

    public void RemoveObserver(IMstpFrameObserver observer)
    {
        lock (_observerLock)
        {
            _observers = _observers.Where(o => !ReferenceEquals(o, observer)).ToArray();
        }
    }

    /// <summary>Creates a station on this bus. Start it with <see cref="IMstpPort.Start"/>.</summary>
    internal VirtualMstpStation CreateStation(MstpOptions options, ILogger? logger)
    {
        var station = new VirtualMstpStation(this, options, logger ?? _logger);
        return station;
    }

    internal void Attach(VirtualMstpStation station)
    {
        _loop.Invoke(() =>
        {
            lock (_stations)
            {
                if (_stations.Any(s => s.Node.MacAddress == station.Node.MacAddress))
                {
                    throw new InvalidOperationException($"MAC address {station.Node.MacAddress} is already used on this bus.");
                }

                _stations.Add(station);
            }

            _loop.Add(station);
            station.Node.Start(MstpClock.Now);
        });
    }

    internal void Detach(VirtualMstpStation station)
    {
        _loop.Invoke(() =>
        {
            station.Node.Stop();
            _loop.Remove(station);
            lock (_stations)
            {
                _stations.Remove(station);
            }
        });
    }

    /// <summary>Called by a station's node on the loop thread.</summary>
    internal TimeSpan Transmit(VirtualMstpStation sender, byte[] encoded, TimeSpan now)
    {
        Interlocked.Increment(ref _frames);
        if (now < _busyUntil && _inFlight != null && ReferenceEquals(_inFlight.Sender, sender))
        {
            // The same station sends frames back to back (e.g. data then token): queued, no collision.
            var queuedEnd = _busyUntil + OctetTime * encoded.Length;
            var queued = new PendingTransmission(sender, encoded);
            ScheduleLineActivity(queued, _busyUntil);
            _busyUntil = queuedEnd;
            _inFlight = queued;
            _loop.Schedule(queuedEnd, () => Deliver(queued, queuedEnd));
            return queuedEnd;
        }

        if (now < _busyUntil && _inFlight != null)
        {
            // Two stations on the line at once: both frames are lost.
            Interlocked.Increment(ref _collisions);
            _inFlight.Corrupted = true;
            var collisionEnd = now + OctetTime * encoded.Length;
            if (collisionEnd > _busyUntil)
            {
                _busyUntil = collisionEnd;
            }

            Publish(new MstpCapturedFrame(DateTime.UtcNow, MstpCaptureDirection.Sent, encoded, false));
            return collisionEnd;
        }

        var start = now < _busyUntil + Turnaround ? _busyUntil + Turnaround : now;
        if (start < now)
        {
            start = now;
        }

        var end = start + OctetTime * encoded.Length;
        _busyUntil = end;
        var pending = new PendingTransmission(sender, encoded);
        _inFlight = pending;
        ScheduleLineActivity(pending, start);
        _loop.Schedule(end, () => Deliver(pending, end));
        return end;
    }

    /// <summary>
    /// Listeners see octets arrive while a frame is on the wire, not only when it ends. Without this a
    /// long frame at a low baud rate looks like silence: the station that passed the token would
    /// time out (Tusage_timeout) and transmit over it, and Treply_timeout / Tno_token could expire
    /// mid-frame. Reports progress every ~5 ms (at least Nmin_octets + 1 octets per step).
    /// </summary>
    private void ScheduleLineActivity(PendingTransmission pending, TimeSpan start)
    {
        var octet = OctetTime;
        if (octet <= TimeSpan.Zero)
        {
            return;
        }

        var length = pending.Encoded.Length;
        var chunk = Math.Max(MstpConstants.NminOctets + 1, (int)Math.Ceiling(TimeSpan.FromMilliseconds(5) / octet));
        for (var sent = chunk; sent < length; sent += chunk)
        {
            var at = start + octet * sent;
            var count = chunk;
            _loop.Schedule(at, () => ReportOctets(pending, count, at));
        }
    }

    private void ReportOctets(PendingTransmission pending, int count, TimeSpan at)
    {
        VirtualMstpStation[] stations;
        lock (_stations)
        {
            stations = [.. _stations];
        }

        foreach (var station in stations)
        {
            if (!ReferenceEquals(station, pending.Sender))
            {
                station.Node.ReceiveOctets(count, at);
            }
        }
    }

    private void Deliver(PendingTransmission pending, TimeSpan end)
    {
        if (ReferenceEquals(_inFlight, pending))
        {
            _inFlight = null;
        }

        MstpFrame frame = default;
        var valid = !pending.Corrupted && MstpFrameCodec.TryDecode(pending.Encoded, out frame);

        Publish(new MstpCapturedFrame(DateTime.UtcNow, MstpCaptureDirection.Sent, pending.Encoded, valid));

        VirtualMstpStation[] stations;
        lock (_stations)
        {
            stations = [.. _stations];
        }

        foreach (var station in stations)
        {
            if (ReferenceEquals(station, pending.Sender))
            {
                continue;
            }

            station.Node.ReceiveOctets(pending.Encoded.Length, end);
            if (valid)
            {
                station.Node.ReceiveFrame(frame, end);
            }
            else
            {
                station.Node.ReceiveInvalidFrame(end);
            }
        }
    }

    private void Publish(MstpCapturedFrame frame)
    {
        foreach (var observer in _observers)
        {
            try
            {
                observer.OnFrame(frame);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "MS/TP frame observer failed.");
            }
        }
    }

    public void Dispose()
    {
        _loop.Dispose();
    }

    private sealed class PendingTransmission(VirtualMstpStation sender, byte[] encoded)
    {
        public VirtualMstpStation Sender { get; } = sender;
        public byte[] Encoded { get; } = encoded;
        public bool Corrupted { get; set; }
    }
}

/// <summary>Medium-side view of a node, implemented by the virtual bus and the serial port.</summary>
public interface IMstpPort : IDisposable
{
    MstpNode Node { get; }

    bool IsOpen { get; }

    /// <summary>Human-readable medium, e.g. "COM3 @ 38400" or "virtual bus @ 38400".</summary>
    string Description { get; }

    void Start();

    void Stop();

    void AddObserver(IMstpFrameObserver observer);
}

internal sealed class VirtualMstpStation : IMstpPort, IMstpTransmitter, IMstpLoopParticipant
{
    private readonly VirtualMstpBus _bus;
    private bool _attached;

    public VirtualMstpStation(VirtualMstpBus bus, MstpOptions options, ILogger logger)
    {
        _bus = bus;
        var effective = options.Clone();
        effective.BaudRate = bus.BaudRate;
        Node = new MstpNode(effective, this, logger)
        {
            WorkSignal = bus.Loop.Wake
        };
    }

    public MstpNode Node { get; }

    public bool IsOpen => _attached;

    public string Description => _bus.BaudRate > 0 ? $"virtual bus @ {_bus.BaudRate}" : "virtual bus";

    public TimeSpan NextDeadline => Node.NextDeadline;

    public void Start()
    {
        if (_attached)
        {
            return;
        }

        _bus.Attach(this);
        _attached = true;
    }

    public void Stop()
    {
        if (!_attached)
        {
            return;
        }

        _attached = false;
        _bus.Detach(this);
    }

    public void AddObserver(IMstpFrameObserver observer) => _bus.AddObserver(observer);

    public void Process(TimeSpan now) => Node.Run(now);

    public TimeSpan Transmit(byte[] encoded, in MstpFrame frame, TimeSpan now) => _bus.Transmit(this, encoded, now);

    public void Dispose() => Stop();
}
