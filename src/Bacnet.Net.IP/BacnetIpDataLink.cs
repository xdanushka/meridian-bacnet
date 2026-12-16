using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;

namespace Bacnet.Net.IP;

/// <summary>
/// BACnet/IP (Annex J) over UDP: BVLC encoding, local broadcast, Forwarded-NPDU from BBMDs,
/// foreign device registration with re-registration (S4), BVLC-Result reporting (S7), and
/// exclusive port binding by default (S5).
/// </summary>
public sealed class BacnetIpDataLink : IBacnetDataLink, IAsyncDisposable
{
    private readonly BacnetIpDataLinkOptions _options;
    private readonly UdpClient _udpClient;
    private readonly UdpClient? _broadcastUdpClient;
    private readonly IPAddress _broadcastAddress;
    private readonly ConcurrentDictionary<IPEndPoint, ForeignDeviceRegistrationState> _registrations = new();
    private CancellationTokenSource? _listeningCts;
    private List<Task>? _listenerTasks;
    private int _disposed;

    /// <summary>Binds <paramref name="address"/>:<paramref name="port"/> exclusively.</summary>
    public BacnetIpDataLink(IPAddress address, int port = 47808)
        : this(new BacnetIpDataLinkOptions { LocalAddress = address, Port = port })
    {
    }

    /// <summary>Binds the address and port of <paramref name="options"/>.</summary>
    /// <exception cref="InvalidOperationException">The port is in use by another program (exclusive binding).</exception>
    public BacnetIpDataLink(BacnetIpDataLinkOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.LocalAddress.AddressFamily != AddressFamily.InterNetwork)
        {
            throw new ArgumentException("BACnet/IP needs an IPv4 address.", nameof(options));
        }
        if (options.Port is < 1 or > 65535)
        {
            throw new ArgumentOutOfRangeException(nameof(options), "The UDP port must be between 1 and 65535.");
        }
        _options = options;
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            if (options.PortSharing == BacnetIpPortSharing.Shared)
            {
                socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                if (OperatingSystem.IsWindows())
                {
                    socket.ExclusiveAddressUse = false;
                }
            }
            else if (OperatingSystem.IsWindows())
            {
                socket.ExclusiveAddressUse = true;
            }
            socket.Bind(new IPEndPoint(options.LocalAddress, options.Port));
        }
        catch (SocketException ex) when (ex.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied)
        {
            socket.Dispose();
            throw new InvalidOperationException(
                $"UDP port {options.Port} on {options.LocalAddress} is already in use by another program. " +
                "Choose another address or port, or stop the other program (or use PortSharing = Shared).", ex);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
        _udpClient = new UdpClient { Client = socket, EnableBroadcast = true };
        BoundEndPoint = (IPEndPoint)socket.LocalEndPoint!;
        _broadcastAddress = BacnetIpInterfaces.GetBroadcastAddress(options.LocalAddress);
        _broadcastUdpClient = TryCreateBroadcastListener(options.LocalAddress, options.Port, _broadcastAddress);
        Span<byte> mac = stackalloc byte[6];
        options.LocalAddress.GetAddressBytes().CopyTo(mac);
        BinaryPrimitives.WriteUInt16BigEndian(mac.Slice(4), (ushort)BoundEndPoint.Port);
        LocalAddress = new BacnetAddress(0, mac);
        foreach (var bbmd in options.ForeignDeviceBbmds)
        {
            _registrations[bbmd] = new ForeignDeviceRegistrationState(bbmd, false, null, null);
        }
    }

    /// <inheritdoc />
    public string Name => _options.Name;
    /// <inheritdoc />
    public BacnetAddress LocalAddress { get; }
    /// <summary>The address and port actually bound.</summary>
    public IPEndPoint BoundEndPoint { get; }
    /// <summary>The broadcast address used for local broadcasts.</summary>
    public IPAddress BroadcastAddress => _broadcastAddress;
    /// <inheritdoc />
    public bool IsConnected => _listeningCts != null && !_listeningCts.IsCancellationRequested;
    /// <summary>The foreign device registrations, one per configured BBMD.</summary>
    public IReadOnlyList<ForeignDeviceRegistrationState> ForeignDeviceRegistrations => _registrations.Values.ToArray();
    /// <inheritdoc />
    public event EventHandler<BacnetMessageReceivedEventArgs>? MessageReceived;
    /// <summary>A BVLC-Result arrived (registration answers and NAKs).</summary>
    public event EventHandler<BvlcResult>? BvlcResultReceived;

    /// <summary>
    /// On Linux/macOS, a socket bound to an interface address does not receive directed subnet
    /// broadcasts; a second socket on the broadcast address does.
    /// </summary>
    private static UdpClient? TryCreateBroadcastListener(IPAddress localAddress, int port, IPAddress broadcastAddress)
    {
        var needed = (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) || RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            && !localAddress.Equals(IPAddress.Any);
        if (!needed)
        {
            return null;
        }
        try
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.Bind(new IPEndPoint(broadcastAddress, port));
            return new UdpClient { Client = socket };
        }
        catch (SocketException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_listeningCts != null)
        {
            return Task.CompletedTask;
        }
        _listeningCts = new CancellationTokenSource();
        var token = _listeningCts.Token;
        var tasks = new List<Task> { Task.Run(() => ReceiveLoopAsync(_udpClient, token), CancellationToken.None) };
        if (_broadcastUdpClient != null)
        {
            tasks.Add(Task.Run(() => ReceiveLoopAsync(_broadcastUdpClient, token), CancellationToken.None));
        }
        if (_registrations.Count > 0)
        {
            tasks.Add(Task.Run(() => RegistrationLoopAsync(token), CancellationToken.None));
        }
        _listenerTasks = tasks;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        var cts = _listeningCts;
        if (cts == null)
        {
            return;
        }
        _listeningCts = null;
        var tasks = _listenerTasks;
        _listenerTasks = null;
        await cts.CancelAsync().ConfigureAwait(false);
        CloseUdpClient(_udpClient);
        if (_broadcastUdpClient != null)
        {
            CloseUdpClient(_broadcastUdpClient);
        }
        if (tasks != null)
        {
            try
            {
                await Task.WhenAll(tasks).WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
            }
        }
        cts.Dispose();
    }

    /// <summary>Registers with every configured BBMD now (it also happens at start and at half the TTL).</summary>
    public async Task RegisterForeignDeviceAsync(CancellationToken cancellationToken = default)
    {
        var ttl = (ushort)Math.Clamp(_options.ForeignDeviceTimeToLive.TotalSeconds, 1, ushort.MaxValue);
        var frame = new byte[BvlcCodec.BvlcHeaderLength + 2];
        BvlcCodec.TryEncode(frame, BvlcFunction.RegisterForeignDevice, 2);
        BinaryPrimitives.WriteUInt16BigEndian(frame.AsSpan(BvlcCodec.BvlcHeaderLength), ttl);
        foreach (var bbmd in _registrations.Keys)
        {
            await SendFrameAsync(frame, bbmd, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        if (destination.MacLength != 6)
        {
            throw new ArgumentException("BACnet/IP requires a 6-byte MAC address (IPv4 + port).");
        }
        var mac = destination.GetMacBytes();
        var endpoint = new IPEndPoint(new IPAddress(mac.AsSpan(0, 4)), BinaryPrimitives.ReadUInt16BigEndian(mac.AsSpan(4, 2)));
        await SendFrameAsync(Frame(BvlcFunction.OriginalUnicastNpdu, payload), endpoint, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>
    /// With BBMDs configured (foreign device), the broadcast goes to each BBMD as
    /// Distribute-Broadcast-To-Network; else it is an Original-Broadcast-NPDU on the local subnet.
    /// </remarks>
    public async Task BroadcastAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        if (_registrations.Count > 0)
        {
            var distribute = Frame(BvlcFunction.DistributeBroadcastToNetwork, payload);
            foreach (var bbmd in _registrations.Keys)
            {
                await SendFrameAsync(distribute, bbmd, cancellationToken).ConfigureAwait(false);
            }
            return;
        }
        await SendFrameAsync(Frame(BvlcFunction.OriginalBroadcastNpdu, payload), new IPEndPoint(_broadcastAddress, _options.Port), cancellationToken).ConfigureAwait(false);
    }

    private static byte[] Frame(BvlcFunction function, ReadOnlyMemory<byte> payload)
    {
        var buffer = new byte[BvlcCodec.BvlcHeaderLength + payload.Length];
        BvlcCodec.TryEncode(buffer, function, payload.Length);
        payload.Span.CopyTo(buffer.AsSpan(BvlcCodec.BvlcHeaderLength));
        return buffer;
    }

    private async Task SendFrameAsync(byte[] frame, IPEndPoint endpoint, CancellationToken cancellationToken)
    {
        await _udpClient.Client.SendToAsync(frame, SocketFlags.None, endpoint, cancellationToken).ConfigureAwait(false);
    }

    private async Task RegistrationLoopAsync(CancellationToken token)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, _options.ForeignDeviceTimeToLive.TotalSeconds / 2));
        while (!token.IsCancellationRequested)
        {
            try
            {
                await RegisterForeignDeviceAsync(token).ConfigureAwait(false);
                await Task.Delay(interval, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
            {
                try { await Task.Delay(TimeSpan.FromSeconds(5), token).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    private async Task ReceiveLoopAsync(UdpClient udpClient, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var result = await udpClient.ReceiveAsync(cancellationToken).ConfigureAwait(false);
                if (result.Buffer.Length == 0)
                {
                    continue;
                }
                Process(result);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    private void Process(UdpReceiveResult result)
    {
        if (!BvlcCodec.TryDecode(result.Buffer, out var function, out var payloadLength))
        {
            return;
        }
        switch (function)
        {
            case BvlcFunction.BvlcResult when payloadLength >= 2:
                var code = BinaryPrimitives.ReadUInt16BigEndian(result.Buffer.AsSpan(BvlcCodec.BvlcHeaderLength, 2));
                var bvlcResult = new BvlcResult(result.RemoteEndPoint, code);
                if (_registrations.ContainsKey(result.RemoteEndPoint) && (code == 0 || code == 0x0030))
                {
                    _registrations[result.RemoteEndPoint] = new ForeignDeviceRegistrationState(
                        result.RemoteEndPoint, code == 0, bvlcResult, code == 0 ? DateTimeOffset.UtcNow : _registrations[result.RemoteEndPoint].RegisteredAt);
                }
                BvlcResultReceived?.Invoke(this, bvlcResult);
                return;
            case BvlcFunction.ForwardedNpdu:
                if (payloadLength < 6)
                {
                    return;
                }
                Raise(result.Buffer.AsSpan(BvlcCodec.BvlcHeaderLength, 6).ToArray(), new ReadOnlyMemory<byte>(result.Buffer, BvlcCodec.BvlcHeaderLength + 6, payloadLength - 6));
                return;
            case BvlcFunction.OriginalUnicastNpdu:
            case BvlcFunction.OriginalBroadcastNpdu:
            case BvlcFunction.DistributeBroadcastToNetwork:
                var mac = new byte[6];
                result.RemoteEndPoint.Address.GetAddressBytes().CopyTo(mac, 0);
                BinaryPrimitives.WriteUInt16BigEndian(mac.AsSpan(4, 2), (ushort)result.RemoteEndPoint.Port);
                Raise(mac, new ReadOnlyMemory<byte>(result.Buffer, BvlcCodec.BvlcHeaderLength, payloadLength));
                return;
            default:
                // BDT and FDT management messages are for BBMDs.
                return;
        }
    }

    private void Raise(byte[] mac, ReadOnlyMemory<byte> payload)
    {
        if (new BacnetAddress(0, mac) == LocalAddress)
        {
            // Our own broadcast, looped back.
            return;
        }
        MessageReceived?.Invoke(this, new BacnetMessageReceivedEventArgs(new BacnetAddress(0, mac), payload, Name));
    }

    private static void CloseUdpClient(UdpClient client)
    {
        try
        {
            client.Close();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    /// <summary>Stops listening and closes the sockets.</summary>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }
        await StopAsync().ConfigureAwait(false);
        _udpClient.Dispose();
        _broadcastUdpClient?.Dispose();
    }

    /// <summary>Closes the sockets without waiting for the receive loops (S8: does not block).</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }
        _listeningCts?.Cancel();
        _udpClient.Dispose();
        _broadcastUdpClient?.Dispose();
    }
}