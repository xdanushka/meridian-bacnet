using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.IO;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Client.Network;

/// <summary>
/// The BACnet network layer (Clause 6) over one or more data links ("ports"). It encodes and
/// decodes NPDUs, keeps the route table, picks the next hop, answers and processes network
/// layer messages, and hands APDUs up with the sender's final address (SNET/SADR when routed).
/// Handlers above it work with APDUs and final addresses only.
/// </summary>
/// <remarks>
/// The layer can host virtual networks (<see cref="BacnetVirtualNetwork"/>) and then acts as
/// their router: it answers Who-Is-Router-To-Network for them and delivers DNET traffic to them.
/// It does not forward traffic between its own ports.
/// </remarks>
public sealed class BacnetNetworkLayer : IAsyncDisposable, IDisposable
{
    private const int MaxRememberedPeers = 4096;
    private const byte DefaultHopCount = 255;

    private readonly ILogger _logger;
    private readonly object _gate = new();
    private Port[] _ports = Array.Empty<Port>();
    private readonly ConcurrentDictionary<ushort, BacnetRoute> _routes = new();
    private readonly ConcurrentDictionary<BacnetAddress, string> _peerPorts = new();
    private readonly ConcurrentDictionary<ushort, BacnetVirtualNetwork> _virtualNetworks = new();
    private readonly ConcurrentDictionary<ushort, TaskCompletionSource<BacnetRoute>> _routeSearches = new();
    private IBacnetFrameObserver[] _observers = Array.Empty<IBacnetFrameObserver>();
    private bool _disposed;

    /// <summary>Creates a network layer without ports; add them with <see cref="AddPort"/>.</summary>
    public BacnetNetworkLayer(ILogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
    }

    /// <summary>How long a send to a network without a route waits for an I-Am-Router-To-Network answer.</summary>
    public TimeSpan RouteDiscoveryTimeout { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>An APDU addressed to this node (local, global broadcast, or a port's own network).</summary>
    public event EventHandler<BacnetApduReceivedEventArgs>? ApduReceived;

    /// <summary>Every network layer message, after the network layer has processed it.</summary>
    public event EventHandler<BacnetNetworkMessageReceivedEventArgs>? NetworkMessageReceived;

    /// <summary>A router rejected a message to a network; its learned or announced route is removed.</summary>
    public event EventHandler<BacnetNetworkRejectedEventArgs>? NetworkRejected;

    /// <summary>A router reported that it is busy, or available again.</summary>
    public event EventHandler<BacnetRouterBusyEventArgs>? RouterBusy;

    /// <summary>The data links, in the order they were added.</summary>
    public IReadOnlyList<IBacnetDataLink> Ports => _ports.Select(p => p.Link).ToArray();

    /// <summary>The names of the ports whose data link is connected.</summary>
    public IReadOnlyList<string> ConnectedPorts => _ports.Where(p => p.Link.IsConnected).Select(p => p.Name).ToArray();

    /// <summary>The route table.</summary>
    public IReadOnlyList<BacnetRoute> Routes => _routes.Values.OrderBy(r => r.Network).ToArray();

    /// <summary>The virtual networks hosted behind this node.</summary>
    public IReadOnlyCollection<ushort> VirtualNetworks => _virtualNetworks.Keys.ToArray();

    /// <summary>Adds an observer that sees every frame sent and received on every port.</summary>
    public void AddObserver(IBacnetFrameObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        lock (_gate)
        {
            _observers = _observers.Append(observer).ToArray();
        }
    }

    /// <summary>Removes an observer.</summary>
    public void RemoveObserver(IBacnetFrameObserver observer)
    {
        lock (_gate)
        {
            _observers = _observers.Where(o => o != observer).ToArray();
        }
    }

    /// <summary>Finds a port by its data link name.</summary>
    public IBacnetDataLink? GetPort(string name) => FindPort(name)?.Link;

    /// <summary>
    /// Adds a data link as a port. <paramref name="networkNumber"/> is the number of the network
    /// it is attached to, or 0 when unknown (messages with that DNET are then treated as local).
    /// </summary>
    public void AddPort(IBacnetDataLink link, ushort networkNumber = 0)
    {
        ArgumentNullException.ThrowIfNull(link);
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_gate)
        {
            if (_ports.Any(p => p.Name == link.Name))
            {
                throw new InvalidOperationException($"A port named '{link.Name}' is already added.");
            }
            var port = new Port(this, link, networkNumber);
            link.MessageReceived += port.OnFrame;
            _ports = _ports.Append(port).ToArray();
        }
    }

    /// <summary>Stops, removes and disposes a port. Routes through it are removed.</summary>
    public async Task<bool> RemovePortAsync(string name, CancellationToken cancellationToken = default)
    {
        Port? port;
        lock (_gate)
        {
            port = _ports.FirstOrDefault(p => p.Name == name);
            if (port == null)
            {
                return false;
            }
            _ports = _ports.Where(p => p != port).ToArray();
        }
        port.Link.MessageReceived -= port.OnFrame;
        foreach (var route in _routes.Values.Where(r => r.Port == name).ToArray())
        {
            _routes.TryRemove(route.Network, out _);
        }
        try
        {
            await port.Link.StopAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            port.Link.Dispose();
        }
        return true;
    }

    /// <summary>Starts every port. A port that fails is reported, not removed.</summary>
    public async Task<IReadOnlyList<BacnetPortStartResult>> StartAsync(CancellationToken cancellationToken = default)
    {
        var results = new List<BacnetPortStartResult>();
        foreach (var port in _ports)
        {
            try
            {
                await port.Link.StartAsync(cancellationToken).ConfigureAwait(false);
                results.Add(new BacnetPortStartResult(port.Name, true, null));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Failed to start port {Port}", port.Name);
                results.Add(new BacnetPortStartResult(port.Name, false, ex));
            }
        }
        return results;
    }

    /// <summary>Stops every port.</summary>
    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        foreach (var port in _ports)
        {
            try
            {
                await port.Link.StopAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Failed to stop port {Port}", port.Name);
            }
        }
    }

    // ===== Routes =====

    /// <summary>Adds or replaces a configured route: <paramref name="network"/> is reached through <paramref name="router"/> on <paramref name="port"/>.</summary>
    public void AddRoute(ushort network, string port, BacnetAddress router)
    {
        ValidateRemoteNetwork(network);
        if (FindPort(port) == null)
        {
            throw new ArgumentException($"Unknown port '{port}'.", nameof(port));
        }
        SetRoute(new BacnetRoute(network, port, LocalMac(router), BacnetRouteSource.Configured, DateTimeOffset.UtcNow));
    }

    /// <summary>Removes the route to a network, whatever its source.</summary>
    public bool RemoveRoute(ushort network) => _routes.TryRemove(network, out _);

    /// <summary>Looks up the route to a network.</summary>
    public bool TryGetRoute(ushort network, out BacnetRoute route) => _routes.TryGetValue(network, out route!);

    /// <summary>Broadcasts Who-Is-Router-To-Network, for one network or all, on one port or every port.</summary>
    public Task WhoIsRouterToNetworkAsync(ushort? network = null, string? port = null, CancellationToken cancellationToken = default)
    {
        var data = network is { } n ? Network(n) : Array.Empty<byte>();
        return BroadcastNetworkMessageAsync(BacnetNetworkMessageType.WhoIsRouterToNetwork, data, port, cancellationToken);
    }

    /// <summary>
    /// Broadcasts I-Am-Router-To-Network for the hosted virtual networks, on one port or every port.
    /// Does nothing when no virtual network with a network number is hosted.
    /// </summary>
    public Task AnnounceRoutesAsync(string? port = null, CancellationToken cancellationToken = default)
    {
        var networks = _virtualNetworks.Keys.OrderBy(n => n).ToArray();
        if (networks.Length == 0)
        {
            return Task.CompletedTask;
        }
        return BroadcastNetworkMessageAsync(BacnetNetworkMessageType.IAmRouterToNetwork, NetworkList(networks), port, cancellationToken);
    }

    // ===== Sending =====

    /// <summary>Sends an APDU from this node to a final address. See <see cref="IBacnetSender.SendAsync"/>.</summary>
    public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> apdu, BacnetSendOptions options = default, CancellationToken cancellationToken = default) =>
        SendFromAsync(null, destination, apdu, options, cancellationToken);

    /// <summary>
    /// Sends an APDU with an explicit NPDU source (SNET/SADR), as a router does for the devices
    /// behind it. <paramref name="source"/> null sends from this node itself.
    /// </summary>
    public async Task SendFromAsync(
        BacnetAddress? source,
        BacnetAddress destination,
        ReadOnlyMemory<byte> apdu,
        BacnetSendOptions options = default,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var expectingReply = options.ExpectingReply ?? ExpectsReply(apdu.Span);
        var net = destination.NetworkNumber;

        if (net == 0 || IsPortNetwork(net, out _))
        {
            var local = Encode(new BacnetNpdu(false, expectingReply, options.Priority, destination: null, source: source), apdu.Span);
            if (destination.IsMacBroadcast)
            {
                var only = net == 0 ? options.Port : options.Port ?? PortOfNetwork(net);
                await BroadcastAsync(local, only, cancellationToken).ConfigureAwait(false);
                return;
            }
            var mac = LocalMac(destination);
            var port = ResolvePortFor(mac, net == 0 ? options.Port : options.Port ?? PortOfNetwork(net));
            await SendOnPortAsync(port, mac, local, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (net == 0xFFFF)
        {
            var global = Encode(new BacnetNpdu(false, expectingReply, options.Priority, destination: destination, source: source, hopCount: DefaultHopCount), apdu.Span);
            await BroadcastAsync(global, options.Port, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (_virtualNetworks.TryGetValue(net, out var hosted))
        {
            // To a device hosted behind this node: deliver in-process.
            var from = source ?? FirstLocalAddress();
            await hosted.DeliverFromNetworkAsync(
                destination.IsMacBroadcast ? null : destination.GetMacBytes(),
                from,
                options.Port,
                apdu.ToArray()).ConfigureAwait(false);
            return;
        }

        string portName;
        BacnetAddress nextHop;
        if (options.NextHop is { } explicitHop)
        {
            portName = options.Port ?? ResolvePortFor(LocalMac(explicitHop), null).Name;
            nextHop = LocalMac(explicitHop);
        }
        else
        {
            var route = _routes.TryGetValue(net, out var known)
                ? known
                : await FindRouteAsync(net, cancellationToken).ConfigureAwait(false);
            portName = route.Port;
            nextHop = route.Router;
        }
        var routed = Encode(new BacnetNpdu(false, expectingReply, options.Priority, destination: destination, source: source, hopCount: DefaultHopCount), apdu.Span);
        var routerPort = FindPort(portName) ?? throw new BacnetNoRouteException(net);
        await SendOnPortAsync(routerPort, nextHop, routed, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Clause 6.2.2: the data-expecting-reply bit is set for confirmed requests and for segmented
    /// ComplexACKs (which expect a Segment-ACK).
    /// </summary>
    public static bool ExpectsReply(ReadOnlySpan<byte> apdu) =>
        apdu.Length > 0 && ((apdu[0] >> 4) == 0 || ((apdu[0] >> 4) == 3 && (apdu[0] & 0x08) != 0));

    // ===== Virtual networks =====

    internal void Attach(BacnetVirtualNetwork network)
    {
        if (network.NetworkNumber is 0 or 0xFFFF)
        {
            return;
        }
        if (!_virtualNetworks.TryAdd(network.NetworkNumber, network))
        {
            throw new InvalidOperationException($"Virtual network {network.NetworkNumber} is already hosted.");
        }
        _routes.TryRemove(network.NetworkNumber, out _);
    }

    internal void Detach(BacnetVirtualNetwork network)
    {
        if (_virtualNetworks.TryGetValue(network.NetworkNumber, out var current) && current == network)
        {
            _virtualNetworks.TryRemove(network.NetworkNumber, out _);
        }
    }

    // ===== Receiving =====

    private void OnFrame(Port port, BacnetMessageReceivedEventArgs e)
    {
        try
        {
            if (!BacnetNpduCodec.TryDecode(e.Payload.Span, out var npdu, out var consumed))
            {
                return;
            }
            var linkSource = LocalMac(e.SourceAddress);
            Observe(BacnetFrameDirection.Received, port.Name, linkSource, e.Payload);
            var body = e.Payload.Slice(consumed).ToArray();

            BacnetAddress source;
            if (npdu.Source is { } routedSource && routedSource.NetworkNumber != 0)
            {
                source = routedSource;
                Learn(routedSource.NetworkNumber, port.Name, linkSource);
            }
            else
            {
                source = linkSource;
                RememberPeer(linkSource, port.Name);
            }

            if (npdu.IsNetworkMessage)
            {
                HandleNetworkMessage(port, linkSource, npdu, body);
                return;
            }
            if (!BacnetApduCodec.TryDecodeHeader(body, out var pduType, out _, out _, out _))
            {
                return;
            }

            if (npdu.Destination is { } destination)
            {
                var dnet = destination.NetworkNumber;
                if (dnet == 0xFFFF)
                {
                    RaiseApdu(source, destination, port, linkSource, pduType, body, npdu);
                    foreach (var hosted in _virtualNetworks.Values)
                    {
                        _ = hosted.DeliverFromNetworkAsync(null, source, port.Name, body);
                    }
                    return;
                }
                if (_virtualNetworks.TryGetValue(dnet, out var target))
                {
                    _ = target.DeliverFromNetworkAsync(destination.IsMacBroadcast ? null : destination.GetMacBytes(), source, port.Name, body);
                    return;
                }
                if (port.NetworkNumber != 0 && dnet == port.NetworkNumber)
                {
                    RaiseApdu(source, null, port, linkSource, pduType, body, npdu);
                    return;
                }
                // Not for this node, and this node does not route between its ports.
                return;
            }
            RaiseApdu(source, null, port, linkSource, pduType, body, npdu);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Network layer: failed to process a frame from port {Port}", port.Name);
        }
    }

    private void RaiseApdu(BacnetAddress source, BacnetAddress? destination, Port port, BacnetAddress linkSource, BacnetPduType pduType, byte[] apdu, BacnetNpdu npdu) =>
        ApduReceived?.Invoke(this, new BacnetApduReceivedEventArgs(source, destination, port.Name, linkSource, pduType, apdu, npdu.ExpectingReply, npdu.Priority));

    private void HandleNetworkMessage(Port port, BacnetAddress linkSource, BacnetNpdu npdu, byte[] data)
    {
        var type = npdu.NetworkMessageType ?? 0;
        var span = data.AsSpan();
        switch ((BacnetNetworkMessageType)type)
        {
            case BacnetNetworkMessageType.WhoIsRouterToNetwork:
                AnswerWhoIsRouter(port, span);
                break;
            case BacnetNetworkMessageType.IAmRouterToNetwork:
                foreach (var network in ReadNetworks(span))
                {
                    if (!_virtualNetworks.ContainsKey(network) && !IsPortNetwork(network, out _))
                    {
                        SetRoute(new BacnetRoute(network, port.Name, linkSource, BacnetRouteSource.Announced, DateTimeOffset.UtcNow));
                    }
                }
                break;
            case BacnetNetworkMessageType.RejectMessageToNetwork:
                if (span.Length >= 3)
                {
                    var reason = (BacnetRejectMessageReason)span[0];
                    var network = BinaryPrimitives.ReadUInt16BigEndian(span.Slice(1, 2));
                    if (_routes.TryGetValue(network, out var route) && route.Source != BacnetRouteSource.Configured)
                    {
                        _routes.TryRemove(network, out _);
                    }
                    _logger.LogWarning("Router {Router} on {Port} rejected a message to network {Network}: {Reason}", linkSource, port.Name, network, reason);
                    NetworkRejected?.Invoke(this, new BacnetNetworkRejectedEventArgs(network, reason, port.Name, linkSource));
                }
                break;
            case BacnetNetworkMessageType.RouterBusyToNetwork:
            case BacnetNetworkMessageType.RouterAvailableToNetwork:
                var busy = (BacnetNetworkMessageType)type == BacnetNetworkMessageType.RouterBusyToNetwork;
                var concerned = ReadNetworks(span);
                if (concerned.Count == 0)
                {
                    concerned = _routes.Values.Where(r => r.Port == port.Name && r.Router == linkSource).Select(r => r.Network).ToList();
                }
                RouterBusy?.Invoke(this, new BacnetRouterBusyEventArgs(concerned, busy, port.Name, linkSource));
                break;
        }
        NetworkMessageReceived?.Invoke(this, new BacnetNetworkMessageReceivedEventArgs(port.Name, linkSource, npdu.Source, type, npdu.VendorId, data));
    }

    private void AnswerWhoIsRouter(Port port, ReadOnlySpan<byte> data)
    {
        if (_virtualNetworks.IsEmpty)
        {
            return;
        }
        ushort[] networks;
        if (data.Length >= 2)
        {
            var requested = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(0, 2));
            if (!_virtualNetworks.ContainsKey(requested))
            {
                return;
            }
            networks = new[] { requested };
        }
        else
        {
            networks = _virtualNetworks.Keys.OrderBy(n => n).ToArray();
        }
        _ = BroadcastNetworkMessageAsync(BacnetNetworkMessageType.IAmRouterToNetwork, NetworkList(networks), port.Name, CancellationToken.None);
    }

    // ===== Helpers =====

    private async Task<BacnetRoute> FindRouteAsync(ushort network, CancellationToken cancellationToken)
    {
        var search = _routeSearches.GetOrAdd(network, _ => new TaskCompletionSource<BacnetRoute>(TaskCreationOptions.RunContinuationsAsynchronously));
        if (_routes.TryGetValue(network, out var found))
        {
            return found;
        }
        try
        {
            await WhoIsRouterToNetworkAsync(network, null, cancellationToken).ConfigureAwait(false);
            var winner = await Task.WhenAny(search.Task, Task.Delay(RouteDiscoveryTimeout, cancellationToken)).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (winner == search.Task)
            {
                return await search.Task.ConfigureAwait(false);
            }
            throw new BacnetNoRouteException(network);
        }
        finally
        {
            _routeSearches.TryRemove(new KeyValuePair<ushort, TaskCompletionSource<BacnetRoute>>(network, search));
        }
    }

    private void SetRoute(BacnetRoute route)
    {
        _routes.AddOrUpdate(route.Network, route, (_, existing) =>
            existing.Source == BacnetRouteSource.Configured && route.Source != BacnetRouteSource.Configured ? existing : route);
        if (_routeSearches.TryGetValue(route.Network, out var search) && _routes.TryGetValue(route.Network, out var current))
        {
            search.TrySetResult(current);
        }
    }

    private void Learn(ushort network, string port, BacnetAddress router)
    {
        if (network == 0xFFFF || _virtualNetworks.ContainsKey(network) || IsPortNetwork(network, out _))
        {
            return;
        }
        if (_routes.TryGetValue(network, out var existing) && existing.Port == port && existing.Router == router)
        {
            return;
        }
        SetRoute(new BacnetRoute(network, port, router, BacnetRouteSource.Learned, DateTimeOffset.UtcNow));
    }

    private void RememberPeer(BacnetAddress peer, string port)
    {
        if (peer.IsMacBroadcast)
        {
            return;
        }
        if (_peerPorts.Count >= MaxRememberedPeers && !_peerPorts.ContainsKey(peer))
        {
            _peerPorts.Clear();
        }
        _peerPorts[peer] = port;
    }

    private Port ResolvePortFor(BacnetAddress mac, string? preferred)
    {
        var ports = _ports;
        if (ports.Length == 0)
        {
            throw new InvalidOperationException("The network layer has no ports.");
        }
        if (preferred != null)
        {
            return FindPort(preferred) ?? throw new ArgumentException($"Unknown port '{preferred}'.");
        }
        if (_peerPorts.TryGetValue(mac, out var heardOn) && FindPort(heardOn) is { } heard)
        {
            return heard;
        }
        return ports.FirstOrDefault(p => p.Link.IsConnected && p.Link.LocalAddress.MacLength == mac.MacLength)
            ?? ports.FirstOrDefault(p => p.Link.IsConnected)
            ?? ports[0];
    }

    private async Task BroadcastAsync(byte[] frame, string? portName, CancellationToken cancellationToken)
    {
        if (portName != null)
        {
            var port = FindPort(portName) ?? throw new ArgumentException($"Unknown port '{portName}'.");
            await BroadcastOnPortAsync(port, frame, cancellationToken).ConfigureAwait(false);
            return;
        }
        foreach (var port in _ports.Where(p => p.Link.IsConnected))
        {
            try
            {
                await BroadcastOnPortAsync(port, frame, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Broadcast failed on port {Port}", port.Name);
            }
        }
    }

    private Task BroadcastNetworkMessageAsync(BacnetNetworkMessageType type, byte[] data, string? port, CancellationToken cancellationToken)
    {
        var npdu = new BacnetNpdu(isNetworkMessage: true, expectingReply: false, priority: 0, networkMessageType: (byte)type);
        return BroadcastAsync(Encode(npdu, data), port, cancellationToken);
    }

    private Task SendOnPortAsync(Port port, BacnetAddress mac, byte[] frame, CancellationToken cancellationToken)
    {
        Observe(BacnetFrameDirection.Sent, port.Name, mac, frame);
        return port.Link.SendAsync(mac, frame, cancellationToken);
    }

    private Task BroadcastOnPortAsync(Port port, byte[] frame, CancellationToken cancellationToken)
    {
        Observe(BacnetFrameDirection.Sent, port.Name, BacnetAddress.CreateBroadcast(0xFFFF), frame);
        return port.Link.BroadcastAsync(frame, cancellationToken);
    }

    private void Observe(BacnetFrameDirection direction, string port, BacnetAddress peer, ReadOnlyMemory<byte> frame)
    {
        foreach (var observer in _observers)
        {
            try
            {
                observer.OnFrame(direction, port, peer, frame);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Frame observer failed");
            }
        }
    }

    private BacnetAddress FirstLocalAddress()
    {
        var port = _ports.FirstOrDefault() ?? throw new InvalidOperationException("The network layer has no ports.");
        return LocalMac(port.Link.LocalAddress);
    }

    private string? PortOfNetwork(ushort network) => _ports.FirstOrDefault(p => p.NetworkNumber == network)?.Name;

    private bool IsPortNetwork(ushort network, out string? port)
    {
        port = network == 0 ? null : PortOfNetwork(network);
        return port != null;
    }

    private Port? FindPort(string name) => _ports.FirstOrDefault(p => p.Name == name);

    private static BacnetAddress LocalMac(BacnetAddress address) =>
        address.NetworkNumber == 0 ? address : new BacnetAddress(0, address.GetMacBytes());

    private static void ValidateRemoteNetwork(ushort network)
    {
        if (network is 0 or 0xFFFF)
        {
            throw new ArgumentOutOfRangeException(nameof(network), "A remote network number is 1 to 65534.");
        }
    }

    private static byte[] Encode(BacnetNpdu npdu, ReadOnlySpan<byte> body)
    {
        Span<byte> header = stackalloc byte[64];
        if (!BacnetNpduCodec.TryEncode(header, npdu, out var written))
        {
            throw new InvalidOperationException("The NPDU could not be encoded.");
        }
        var frame = new byte[written + body.Length];
        header[..written].CopyTo(frame);
        body.CopyTo(frame.AsSpan(written));
        return frame;
    }

    private static byte[] Network(ushort network)
    {
        var data = new byte[2];
        BinaryPrimitives.WriteUInt16BigEndian(data, network);
        return data;
    }

    private static byte[] NetworkList(IReadOnlyList<ushort> networks)
    {
        var data = new byte[networks.Count * 2];
        for (var i = 0; i < networks.Count; i++)
        {
            BinaryPrimitives.WriteUInt16BigEndian(data.AsSpan(i * 2, 2), networks[i]);
        }
        return data;
    }

    private static List<ushort> ReadNetworks(ReadOnlySpan<byte> data)
    {
        var networks = new List<ushort>(data.Length / 2);
        for (var i = 0; i + 1 < data.Length; i += 2)
        {
            networks.Add(BinaryPrimitives.ReadUInt16BigEndian(data.Slice(i, 2)));
        }
        return networks;
    }

    /// <summary>Stops and disposes every port.</summary>
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }
        await StopAsync().ConfigureAwait(false);
        Dispose();
    }

    /// <summary>Disposes every port's data link.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        Port[] ports;
        lock (_gate)
        {
            ports = _ports;
            _ports = Array.Empty<Port>();
        }
        foreach (var port in ports)
        {
            port.Link.MessageReceived -= port.OnFrame;
            port.Link.Dispose();
        }
        foreach (var search in _routeSearches.Values)
        {
            search.TrySetCanceled();
        }
    }

    private sealed class Port
    {
        private readonly BacnetNetworkLayer _owner;

        public Port(BacnetNetworkLayer owner, IBacnetDataLink link, ushort networkNumber)
        {
            _owner = owner;
            Link = link;
            NetworkNumber = networkNumber;
        }

        public IBacnetDataLink Link { get; }
        public ushort NetworkNumber { get; }
        public string Name => Link.Name;

        public void OnFrame(object? sender, BacnetMessageReceivedEventArgs e) => _owner.OnFrame(this, e);
    }
}