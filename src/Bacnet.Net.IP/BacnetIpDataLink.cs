using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;

namespace Bacnet.Net.IP;

/// <summary>
/// Implements the core IBacnetDataLink for standard BACnet/IP (BVLC) UDP traffic.
/// </summary>
public sealed class BacnetIpDataLink : IBacnetDataLink
{
    private readonly UdpClient _udpClient;
    private readonly UdpClient? _broadcastUdpClient;
    private readonly int _port;
    private readonly IPAddress _broadcastAddress;
    private CancellationTokenSource? _listeningCts;
    private List<Task>? _listenerTasks;

    public string Name => "BACnet/IP";

    public BacnetAddress LocalAddress { get; }

    public bool IsConnected => _listeningCts != null && !_listeningCts.IsCancellationRequested;

    public event EventHandler<BacnetMessageReceivedEventArgs>? MessageReceived;

    /// <summary>
    /// Initializes a new BACnet/IP Data Link binding to the specified port.
    /// </summary>
    public BacnetIpDataLink(IPAddress address, int port = 47808)
    {
        _port = port;

        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        socket.ExclusiveAddressUse = false;
        socket.Bind(new IPEndPoint(address, port));

        _udpClient = new UdpClient();
        _udpClient.Client = socket;
        _udpClient.EnableBroadcast = true;

        _broadcastAddress = GetBroadcastAddress(address);
        _broadcastUdpClient = TryCreateBroadcastListener(address, port, _broadcastAddress);

        Span<byte> mac = stackalloc byte[6];
        address.GetAddressBytes().CopyTo(mac);
        BinaryPrimitives.WriteUInt16BigEndian(mac.Slice(4), (ushort)port);
        LocalAddress = new BacnetAddress(0, mac);
    }

    /// <summary>
    /// On Linux/macOS, binding to a specific interface IP does not receive directed subnet
    /// broadcasts on that socket. Open an additional listener on the broadcast address (YABE pattern).
    /// </summary>
    private static UdpClient? TryCreateBroadcastListener(IPAddress localAddress, int port, IPAddress broadcastAddress)
    {
        if (!NeedsExplicitBroadcastListener(localAddress))
        {
            return null;
        }

        try
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.ExclusiveAddressUse = false;
            socket.Bind(new IPEndPoint(broadcastAddress, port));

            var client = new UdpClient();
            client.Client = socket;
            return client;
        }
        catch (SocketException)
        {
            return null;
        }
    }

    private static bool NeedsExplicitBroadcastListener(IPAddress address) =>
        (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ||
         RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) &&
        !address.Equals(IPAddress.Any) &&
        address.AddressFamily == AddressFamily.InterNetwork;

    private static IPAddress GetBroadcastAddress(IPAddress address)
    {
        if (address.Equals(IPAddress.Any) || address.AddressFamily != AddressFamily.InterNetwork)
        {
            return IPAddress.Broadcast;
        }

        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up) continue;

            foreach (var ip in ni.GetIPProperties().UnicastAddresses)
            {
                if (ip.Address.Equals(address))
                {
                    if (ip.IPv4Mask == null) return IPAddress.Broadcast;

                    byte[] ipBytes = address.GetAddressBytes();
                    byte[] maskBytes = ip.IPv4Mask.GetAddressBytes();

                    if (ipBytes.Length != maskBytes.Length) return IPAddress.Broadcast;

                    byte[] broadcastBytes = new byte[ipBytes.Length];
                    for (int i = 0; i < ipBytes.Length; i++)
                    {
                        broadcastBytes[i] = (byte)(ipBytes[i] | ~maskBytes[i]);
                    }

                    return new IPAddress(broadcastBytes);
                }
            }
        }

        return IPAddress.Broadcast;
    }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_listeningCts != null)
        {
            return Task.CompletedTask;
        }

        _listeningCts = new CancellationTokenSource();
        var linkedToken = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _listeningCts.Token).Token;

        var tasks = new List<Task>
        {
            Task.Run(() => ReceiveLoopAsync(_udpClient, linkedToken), linkedToken)
        };

        if (_broadcastUdpClient != null)
        {
            tasks.Add(Task.Run(() => ReceiveLoopAsync(_broadcastUdpClient, linkedToken), linkedToken));
        }

        _listenerTasks = tasks;
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (_listeningCts == null)
        {
            return;
        }

        var listenerTasks = _listenerTasks;
        await _listeningCts.CancelAsync().ConfigureAwait(false);

        CloseUdpClient(_udpClient);
        if (_broadcastUdpClient != null)
        {
            CloseUdpClient(_broadcastUdpClient);
        }

        if (listenerTasks != null)
        {
            foreach (var task in listenerTasks)
            {
                try
                {
                    await task.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
                catch (ObjectDisposedException)
                {
                }
                catch (SocketException)
                {
                }
            }
        }

        _listeningCts.Dispose();
        _listeningCts = null;
        _listenerTasks = null;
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

    public async Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        if (destination.MacLength != 6) throw new ArgumentException("BACnet/IP requires a 6-byte MAC address (IPv4 + Port).");

        byte[] destBytes = destination.GetMacBytes();
        var ip = new IPAddress(new ReadOnlySpan<byte>(destBytes, 0, 4));
        var port = BinaryPrimitives.ReadUInt16BigEndian(destBytes.AsSpan(4, 2));
        var endpoint = new IPEndPoint(ip, port);

        byte[] buffer = new byte[BvlcCodec.BvlcHeaderLength + payload.Length];
        BvlcCodec.TryEncode(buffer, BvlcFunction.OriginalUnicastNpdu, payload.Length);
        payload.Span.CopyTo(buffer.AsSpan(BvlcCodec.BvlcHeaderLength));

        await _udpClient.SendAsync(buffer, buffer.Length, endpoint).ConfigureAwait(false);
    }

    public async Task BroadcastAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        var endpoint = new IPEndPoint(_broadcastAddress, _port);

        byte[] buffer = new byte[BvlcCodec.BvlcHeaderLength + payload.Length];
        BvlcCodec.TryEncode(buffer, BvlcFunction.OriginalBroadcastNpdu, payload.Length);
        payload.Span.CopyTo(buffer.AsSpan(BvlcCodec.BvlcHeaderLength));

        await _udpClient.SendAsync(buffer, buffer.Length, endpoint).ConfigureAwait(false);
    }

    private async Task ReceiveLoopAsync(UdpClient udpClient, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                UdpReceiveResult result = await udpClient.ReceiveAsync().ConfigureAwait(false);

                if (result.Buffer.Length == 0) continue;

                if (!TryBuildMessage(result, out var sourceAddress, out var payload))
                {
                    continue;
                }

                MessageReceived?.Invoke(this, new BacnetMessageReceivedEventArgs(sourceAddress, payload));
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

    private static bool TryBuildMessage(
        UdpReceiveResult result,
        out BacnetAddress sourceAddress,
        out ReadOnlyMemory<byte> payload)
    {
        sourceAddress = default;
        payload = default;

        if (!BvlcCodec.TryDecode(result.Buffer, out BvlcFunction function, out int payloadLength))
        {
            return false;
        }

        byte[] mac = new byte[6];

        if (function == BvlcFunction.ForwardedNpdu)
        {
            if (result.Buffer.Length < 10) return false;

            Array.Copy(result.Buffer, 4, mac, 0, 6);

            payloadLength -= 6;
            if (payloadLength < 0) return false;
            payload = new ReadOnlyMemory<byte>(result.Buffer, 10, payloadLength);
        }
        else
        {
            payload = new ReadOnlyMemory<byte>(result.Buffer, BvlcCodec.BvlcHeaderLength, payloadLength);

            result.RemoteEndPoint.Address.GetAddressBytes().CopyTo(mac, 0);
            BinaryPrimitives.WriteUInt16BigEndian(mac.AsSpan(4, 2), (ushort)result.RemoteEndPoint.Port);
        }

        sourceAddress = new BacnetAddress(0, mac);
        return true;
    }

    public void Dispose()
    {
        StopAsync().Wait();
        _udpClient.Dispose();
        _broadcastUdpClient?.Dispose();
    }
}
