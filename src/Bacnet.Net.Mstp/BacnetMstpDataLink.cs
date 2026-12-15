using System.Threading;
using System.Threading.Channels;
using Bacnet.Core;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Net.Mstp;

/// <summary>
/// BACnet MS/TP data link (ASHRAE 135 Clause 9) for a serial RS-485 port or a virtual bus.
/// Addresses are one octet; a <see cref="BacnetAddress"/> with an empty MAC is the broadcast 255.
/// Outgoing NPDUs wait for the token; the frame type (expecting reply or not) follows the NPDU's
/// expecting-reply bit. Received messages are raised on a dispatcher task, never on the timing thread.
/// </summary>
public sealed class BacnetMstpDataLink : IBacnetDataLink, IAsyncDisposable
{
    public const string DefaultName = "BACnet/MSTP";

    private readonly IMstpPort _port;
    private readonly ILogger _logger;
    private readonly Channel<BacnetMessageReceivedEventArgs> _inbound =
        Channel.CreateBounded<BacnetMessageReceivedEventArgs>(new BoundedChannelOptions(4096)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });
    private CancellationTokenSource? _cts;
    private Task? _dispatcher;
    private bool _started;

    private BacnetMstpDataLink(IMstpPort port, string name, ILogger logger)
    {
        _port = port;
        _logger = logger;
        Name = name;
        LocalAddress = new BacnetAddress(0, [port.Node.MacAddress]);
        port.Node.DataReceived += OnDataReceived;
    }

    /// <summary>Creates a link on a serial port (RS-485 adapter).</summary>
    public static BacnetMstpDataLink CreateSerial(MstpSerialOptions serial, MstpOptions options, ILogger? logger = null, string name = DefaultName)
    {
        ArgumentNullException.ThrowIfNull(serial);
        ArgumentNullException.ThrowIfNull(options);
        logger ??= NullLogger.Instance;
        return new BacnetMstpDataLink(new SerialMstpPort(serial, options, logger), name, logger);
    }

    /// <summary>Creates a link attached to an in-process <see cref="VirtualMstpBus"/>.</summary>
    public static BacnetMstpDataLink CreateVirtual(VirtualMstpBus bus, MstpOptions options, ILogger? logger = null, string name = DefaultName)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(options);
        logger ??= NullLogger.Instance;
        return new BacnetMstpDataLink(bus.CreateStation(options, logger), name, logger);
    }

    public string Name { get; }

    public BacnetAddress LocalAddress { get; }

    public bool IsConnected => _started && _port.IsOpen;

    public MstpOptions Options => _port.Node.Options;

    public byte MacAddress => _port.Node.MacAddress;

    public MstpRole Role => _port.Node.Role;

    /// <summary>"COM3 @ 38400" or "virtual bus @ 38400".</summary>
    public string Medium => _port.Description;

    /// <summary>Max_APDU_Length_Accepted for devices on this link: 480, or 1476 with extended frames.</summary>
    public int MaxApduLength => _port.Node.Options.MaxApduLength;

    public event EventHandler<BacnetMessageReceivedEventArgs>? MessageReceived;

    public MstpNodeStatus GetStatus() => _port.Node.GetStatus();

    /// <summary>Receives every frame on the line (tokens, polls, data) for capture.</summary>
    public void AddObserver(IMstpFrameObserver observer) => _port.AddObserver(observer);

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_started)
        {
            return Task.CompletedTask;
        }

        _port.Start();
        _cts = new CancellationTokenSource();
        _dispatcher = Task.Run(() => DispatchAsync(_cts.Token), CancellationToken.None);
        _started = true;
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (!_started)
        {
            return;
        }

        _started = false;
        _port.Stop();
        if (_cts != null)
        {
            await _cts.CancelAsync().ConfigureAwait(false);
        }

        if (_dispatcher != null)
        {
            try
            {
                await _dispatcher.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or TimeoutException)
            {
            }
        }

        _cts?.Dispose();
        _cts = null;
    }

    public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        byte mac;
        if (destination.IsMacBroadcast)
        {
            mac = MstpConstants.Broadcast;
        }
        else if (destination.MacLength == 1)
        {
            Span<byte> buffer = stackalloc byte[1];
            destination.CopyMacTo(buffer);
            mac = buffer[0];
        }
        else
        {
            throw new ArgumentException($"MS/TP addresses have one octet; {destination} has {destination.MacLength}.", nameof(destination));
        }

        return Enqueue(mac, payload);
    }

    public Task BroadcastAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default) =>
        Enqueue(MstpConstants.Broadcast, payload);

    /// <summary>Stops the link and releases it.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposeState, 1) != 0)
        {
            return;
        }
        await StopAsync().ConfigureAwait(false);
        _port.Node.DataReceived -= OnDataReceived;
        _port.Dispose();
    }
    private int _disposeState;
    /// <summary>Starts stopping the link and returns at once (S8: does not block); use <see cref="DisposeAsync"/> to wait.</summary>
    public void Dispose() => _ = DisposeAsync().AsTask();

    private Task Enqueue(byte mac, ReadOnlyMemory<byte> payload)
    {
        if (!_started)
        {
            throw new InvalidOperationException("The MS/TP data link is not started.");
        }

        if (payload.Length > _port.Node.Options.MaxNpduLength)
        {
            throw new ArgumentException(
                $"NPDU of {payload.Length} octets is longer than {_port.Node.Options.MaxNpduLength}, the maximum for this MS/TP link.",
                nameof(payload));
        }

        var expectingReply = MstpReplyMatcher.ExpectsReply(payload.Span);
        if (!_port.Node.Enqueue(mac, payload, expectingReply, MstpClock.Now))
        {
            _logger.LogWarning("MS/TP {Name}: send queue full; frame to {Mac} dropped.", Name, mac);
        }

        return Task.CompletedTask;
    }

    private void OnDataReceived(MstpFrame frame)
    {
        var source = new BacnetAddress(0, [frame.Source]);
        _inbound.Writer.TryWrite(new BacnetMessageReceivedEventArgs(source, frame.Data));
    }

    private async Task DispatchAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var message in _inbound.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                try
                {
                    MessageReceived?.Invoke(this, message);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "MS/TP {Name}: message handler failed.", Name);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
