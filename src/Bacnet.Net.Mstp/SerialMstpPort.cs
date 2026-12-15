using System.Collections.Concurrent;
using System.IO.Ports;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Net.Mstp;

/// <summary>Serial-port specific settings. The baud rate is taken from <see cref="MstpOptions.BaudRate"/>.</summary>
public sealed class MstpSerialOptions
{
    /// <summary>Port name: COM3 on Windows, /dev/ttyUSB0 on Linux, /dev/cu.usbserial-XXXX on macOS.</summary>
    public string PortName { get; set; } = OperatingSystem.IsWindows() ? "COM1" : "/dev/ttyUSB0";

    /// <summary>
    /// Discard bytes the adapter echoes back from our own transmission. Adapters that echo are
    /// detected automatically; set to true to always expect an echo.
    /// </summary>
    public bool AlwaysExpectEcho { get; set; }

    /// <summary>On Linux, try to set the USB adapter latency timer to 1 ms (needs write access to sysfs).</summary>
    public bool TrySetUsbLatency { get; set; } = true;

    public MstpSerialOptions Clone() => (MstpSerialOptions)MemberwiseClone();
}

/// <summary>Information about a serial port that can be used for MS/TP.</summary>
public sealed record MstpSerialPortInfo(string Name, int? LatencyTimerMs);

/// <summary>Platform helpers for serial ports.</summary>
public static class MstpSerialPorts
{
    /// <summary>Serial ports on this machine (COMx on Windows, /dev/tty* on Linux, /dev/cu.* on macOS).</summary>
    public static IReadOnlyList<MstpSerialPortInfo> List()
    {
        string[] names;
        try
        {
            names = SerialPort.GetPortNames();
        }
        catch (Exception)
        {
            names = [];
        }

        if (OperatingSystem.IsMacOS())
        {
            // Prefer call-out devices: opening tty.* blocks until carrier detect.
            names = names.Where(n => !n.StartsWith("/dev/tty.", StringComparison.Ordinal)).ToArray();
        }

        return names.Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .Select(n => new MstpSerialPortInfo(n, ReadLinuxLatencyTimer(n)))
            .ToArray();
    }

    /// <summary>Linux only: the USB serial latency timer in ms, or null when not applicable.</summary>
    public static int? ReadLinuxLatencyTimer(string portName)
    {
        if (!OperatingSystem.IsLinux())
        {
            return null;
        }

        var path = LatencyPath(portName);
        try
        {
            return path != null && File.Exists(path) && int.TryParse(File.ReadAllText(path).Trim(), out var ms) ? ms : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    internal static bool TrySetLinuxLatencyTimer(string portName, int milliseconds)
    {
        var path = LatencyPath(portName);
        if (path == null || !File.Exists(path))
        {
            return false;
        }

        try
        {
            File.WriteAllText(path, milliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return ReadLinuxLatencyTimer(portName) == milliseconds;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static string? LatencyPath(string portName)
    {
        var device = Path.GetFileName(portName);
        return string.IsNullOrEmpty(device) ? null : $"/sys/bus/usb-serial/devices/{device}/latency_timer";
    }
}

/// <summary>
/// MS/TP on a real serial port with an RS-485 adapter. A reader thread collects octets; the event
/// loop thread runs the receive and node state machines and transmits.
/// </summary>
internal sealed class SerialMstpPort : IMstpPort, IMstpTransmitter, IMstpLoopParticipant
{
    private readonly MstpSerialOptions _serial;
    private readonly ILogger _logger;
    private readonly MstpSerialReceivePath _receive;
    private readonly ConcurrentQueue<(byte[] Data, TimeSpan Time)> _incoming = new();
    private readonly object _observerLock = new();
    private IMstpFrameObserver[] _observers = [];
    private MstpEventLoop? _loop;
    private SerialPort? _port;
    private Thread? _reader;
    private volatile bool _open;
    private long _bytesReceived;
    private long _bytesSent;

    public SerialMstpPort(MstpSerialOptions serial, MstpOptions options, ILogger? logger)
    {
        _serial = serial.Clone();
        _logger = logger ?? NullLogger.Instance;
        Node = new MstpNode(options, this, _logger);
        _receive = new MstpSerialReceivePath(Node, options.FrameAbort, _serial.AlwaysExpectEcho);
        _receive.FrameReceived += frame =>
            Publish(new MstpCapturedFrame(DateTime.UtcNow, MstpCaptureDirection.Received, MstpFrameCodec.Encode(frame), true));
        _receive.InvalidFrame += error => _logger.LogDebug("MS/TP: invalid frame on {Port}: {Error}.", _serial.PortName, error);
        _receive.EchoDetected += () =>
            _logger.LogInformation("MS/TP: {Port} echoes transmitted data; echoes are discarded.", _serial.PortName);
    }

    public MstpNode Node { get; }

    public bool IsOpen => _open;

    public string Description => $"{_serial.PortName} @ {Node.Options.BaudRate}";

    public long BytesReceived => Interlocked.Read(ref _bytesReceived);

    public long BytesSent => Interlocked.Read(ref _bytesSent);

    public bool AdapterEchoes => _receive.AdapterEchoes;

    public TimeSpan NextDeadline
    {
        get
        {
            var deadline = Node.NextDeadline;
            var receive = _receive.NextDeadline;
            return receive < deadline ? receive : deadline;
        }
    }

    public void AddObserver(IMstpFrameObserver observer)
    {
        lock (_observerLock)
        {
            _observers = [.. _observers, observer];
        }
    }

    public void Start()
    {
        if (_open)
        {
            return;
        }

        var baud = Node.Options.BaudRate;
        if (!MstpConstants.StandardBaudRates.Contains(baud))
        {
            _logger.LogWarning("MS/TP: {Baud} baud is not a standard MS/TP rate ({Rates}).", baud, string.Join(", ", MstpConstants.StandardBaudRates));
        }

        CheckLatency();

        var port = new SerialPort(_serial.PortName, baud, Parity.None, 8, StopBits.One)
        {
            Handshake = Handshake.None,
            ReadTimeout = 100,
            WriteTimeout = 2000,
            ReadBufferSize = 8192,
            WriteBufferSize = 8192,
            DtrEnable = false,
            RtsEnable = false
        };

        try
        {
            port.Open();
        }
        catch (Exception ex)
        {
            port.Dispose();
            throw new IOException($"Cannot open serial port {_serial.PortName}: {ex.Message}", ex);
        }

        _port = port;
        port.DiscardInBuffer();
        _open = true;

        _loop = new MstpEventLoop($"MS/TP {_serial.PortName}", _logger);
        Node.WorkSignal = _loop.Wake;
        _loop.Add(this);
        _loop.Start();
        _loop.Invoke(() => Node.Start(MstpClock.Now));

        _reader = new Thread(ReadLoop)
        {
            IsBackground = true,
            Name = $"MS/TP reader {_serial.PortName}",
            Priority = ThreadPriority.AboveNormal
        };
        _reader.Start();

        _logger.LogInformation(
            "MS/TP: opened {Port} at {Baud} baud as {Role} MAC {Mac} (Max_Master {MaxMaster}, Max_Info_Frames {MaxInfo}).",
            _serial.PortName, baud, Node.Role, Node.MacAddress, Node.Options.MaxMaster, Node.Options.MaxInfoFrames);
    }

    public void Stop()
    {
        if (!_open && _port == null)
        {
            return;
        }

        _open = false;
        try
        {
            _loop?.Invoke(() => Node.Stop());
        }
        catch (Exception)
        {
            // Loop already gone.
        }

        _loop?.Dispose();
        _loop = null;
        try
        {
            _port?.Close();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "MS/TP: error closing {Port}.", _serial.PortName);
        }

        _reader?.Join(TimeSpan.FromSeconds(1));
        _port?.Dispose();
        _port = null;
    }

    public void Dispose() => Stop();

    public void Process(TimeSpan now)
    {
        while (_incoming.TryDequeue(out var chunk))
        {
            _receive.Receive(chunk.Data, chunk.Time);
        }

        _receive.Poll(now);
        Node.Run(now);
    }

    public TimeSpan Transmit(byte[] encoded, in MstpFrame frame, TimeSpan now)
    {
        var port = _port;
        if (port == null || !_open)
        {
            return now;
        }

        // Tturnaround: 40 bit times after the last received octet.
        var earliest = _receive.LastReceived + Node.Options.Turnaround;
        while (MstpClock.Now < earliest)
        {
            Thread.SpinWait(50);
        }

        try
        {
            port.Write(encoded, 0, encoded.Length);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or InvalidOperationException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "MS/TP: write to {Port} failed.", _serial.PortName);
            return MstpClock.Now;
        }

        Interlocked.Add(ref _bytesSent, encoded.Length);
        var written = MstpClock.Now;
        var end = written + Node.Options.OctetTime * encoded.Length;
        _receive.Transmitted(encoded, end, written);
        Publish(new MstpCapturedFrame(DateTime.UtcNow, MstpCaptureDirection.Sent, encoded, true));
        return end;
    }

    private void ReadLoop()
    {
        var buffer = new byte[4096];
        while (_open)
        {
            int count;
            try
            {
                count = _port!.Read(buffer, 0, buffer.Length);
            }
            catch (TimeoutException)
            {
                continue;
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or OperationCanceledException or NullReferenceException or ObjectDisposedException)
            {
                if (_open)
                {
                    _logger.LogWarning(ex, "MS/TP: read from {Port} failed; port closed.", _serial.PortName);
                    _open = false;
                }

                return;
            }

            if (count <= 0)
            {
                continue;
            }

            Interlocked.Add(ref _bytesReceived, count);
            _incoming.Enqueue((buffer.AsSpan(0, count).ToArray(), MstpClock.Now));
            _loop?.Wake();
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

    private void CheckLatency()
    {
        var latency = MstpSerialPorts.ReadLinuxLatencyTimer(_serial.PortName);
        if (latency is not > 1)
        {
            if (OperatingSystem.IsWindows())
            {
                _logger.LogInformation(
                    "MS/TP: for USB adapters set the latency timer to 1 ms (Device Manager > Ports > {Port} > Port Settings > Advanced). The default 16 ms causes token timeouts.",
                    _serial.PortName);
            }

            return;
        }

        if (_serial.TrySetUsbLatency && MstpSerialPorts.TrySetLinuxLatencyTimer(_serial.PortName, 1))
        {
            _logger.LogInformation("MS/TP: set the USB latency timer of {Port} from {Old} ms to 1 ms.", _serial.PortName, latency);
            return;
        }

        _logger.LogWarning(
            "MS/TP: the USB latency timer of {Port} is {Latency} ms; token passing needs 1 ms. Run: echo 1 | sudo tee /sys/bus/usb-serial/devices/{Device}/latency_timer",
            _serial.PortName, latency, Path.GetFileName(_serial.PortName));
    }
}
