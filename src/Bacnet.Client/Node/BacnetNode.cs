using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Client.Network;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.IO;
using Microsoft.Extensions.Logging;

namespace Bacnet.Client;

/// <summary>
/// A BACnet application entity: service handlers on top of a <see cref="BacnetNetworkLayer"/>.
/// Handlers receive APDUs with the sender's final address and send replies through the node.
/// </summary>
public class BacnetNode : IBacnetSender, IAsyncDisposable, IDisposable
{
    private readonly ILogger<BacnetNode> _logger;
    private readonly bool _ownsNetwork;
    private readonly List<IBacnetServiceHandler> _handlers = new();
    private readonly Dictionary<BacnetConfirmedServiceChoice, IBacnetServiceHandler> _serviceOwners = new();
    private readonly Dictionary<BacnetAddress, Task> _peerTails = new();
    private readonly object _lock = new();

    /// <summary>Creates a node with its own network layer over one data link (which it owns).</summary>
    public BacnetNode(ILogger<BacnetNode> logger, IBacnetDataLink dataLink)
        : this(logger, SinglePort(dataLink), ownsNetwork: true)
    {
    }

    /// <summary>Creates a node on a shared network layer. The caller starts, stops and disposes the network layer.</summary>
    public BacnetNode(ILogger<BacnetNode> logger, BacnetNetworkLayer network)
        : this(logger, network, ownsNetwork: false)
    {
    }

    private BacnetNode(ILogger<BacnetNode> logger, BacnetNetworkLayer network, bool ownsNetwork)
    {
        ArgumentNullException.ThrowIfNull(network);
        _logger = logger;
        Network = network;
        _ownsNetwork = ownsNetwork;
        Network.ApduReceived += OnApduReceived;
        Network.NetworkRejected += OnNetworkRejected;
        Network.RouterBusy += OnRouterBusy;
    }

    private void OnNetworkRejected(object? sender, BacnetNetworkRejectedEventArgs e)
    {
        foreach (var client in Snapshot().OfType<ClientTransactionHandler>())
        {
            client.FailTransactionsToNetwork(e.Network, BacnetResponseStatus.NoRoute, $"Router {e.Router} rejected the message to network {e.Network}: {e.Reason}");
        }
    }

    private void OnRouterBusy(object? sender, BacnetRouterBusyEventArgs e)
    {
        if (!e.Busy)
        {
            return;
        }
        foreach (var client in Snapshot().OfType<ClientTransactionHandler>())
        {
            foreach (var network in e.Networks)
            {
                client.FailTransactionsToNetwork(network, BacnetResponseStatus.RouterBusy, $"Router {e.Router} to network {network} is busy");
            }
        }
    }

    /// <summary>The network layer the node sends and receives through.</summary>
    public BacnetNetworkLayer Network { get; }

    /// <summary>Adds a service handler.</summary>
    public void RegisterHandler(IBacnetServiceHandler handler)
    {
        lock (_lock)
        {
            _handlers.Add(handler);
        }
        _logger.LogInformation("Registered service handler: {Name}", handler.Name);
    }

    /// <summary>
    /// Makes <paramref name="handler"/> the only handler that receives (and answers) confirmed
    /// requests for <paramref name="service"/>. Registers the handler when needed.
    /// </summary>
    public void RegisterConfirmedServiceHandler(BacnetConfirmedServiceChoice service, IBacnetServiceHandler handler)
    {
        ArgumentNullException.ThrowIfNull(handler);
        lock (_lock)
        {
            if (_serviceOwners.TryGetValue(service, out var owner) && owner != handler)
            {
                throw new InvalidOperationException($"{service} is already handled by {owner.Name}.");
            }
            _serviceOwners[service] = handler;
            if (!_handlers.Contains(handler))
            {
                _handlers.Add(handler);
            }
        }
    }
    /// <summary>Removes a service handler.</summary>
    public void UnregisterHandler(IBacnetServiceHandler handler)
    {
        lock (_lock)
        {
            _handlers.Remove(handler);
            foreach (var service in _serviceOwners.Where(p => p.Value == handler).Select(p => p.Key).ToArray())
            {
                _serviceOwners.Remove(service);
            }
        }
        _logger.LogInformation("Unregistered service handler: {Name}", handler.Name);
    }

    /// <summary>
    /// Starts the node's own network layer (created from a data link). Throws when its port fails
    /// to start. A shared network layer is started by its owner, so this does nothing then.
    /// </summary>
    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (!_ownsNetwork)
        {
            return;
        }
        _logger.LogInformation("Starting BACnet Node on: {Ports}", string.Join(", ", Network.Ports.Select(p => p.Name)));
        var results = await Network.StartAsync(cancellationToken).ConfigureAwait(false);
        if (results.FirstOrDefault(r => !r.Connected)?.Error is { } error)
        {
            ExceptionDispatchInfo.Capture(error).Throw();
        }
    }

    /// <summary>Stops the node's own network layer.</summary>
    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (!_ownsNetwork)
        {
            return;
        }
        _logger.LogInformation("Stopping BACnet Node...");
        await Network.StopAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> apdu, BacnetSendOptions options = default, CancellationToken cancellationToken = default) =>
        Network.SendAsync(destination, apdu, options, cancellationToken);

    /// <summary>
    /// Dispatch rules (M18, M19):
    /// <list type="bullet">
    /// <item>Replies (Simple-ACK, Complex-ACK, Segment-ACK, Error, Reject, Abort) go to the first
    /// handler that claims them. They are not queued, so a handler waiting for a Segment-ACK or an
    /// acknowledgement from the same peer is never blocked by itself.</item>
    /// <item>A confirmed request goes to the handler registered for its service, or else to the
    /// first handler that claims it. Exactly one handler answers it; when none does, the node
    /// answers with Reject (unrecognized service).</item>
    /// <item>Unconfirmed requests go to every handler.</item>
    /// <item>Requests from one peer are handled one at a time, in the order they arrived; different
    /// peers are handled in parallel.</item>
    /// </list>
    /// </summary>
    private void OnApduReceived(object? sender, BacnetApduReceivedEventArgs e)
    {
        if (e.PduType is BacnetPduType.ConfirmedRequest or BacnetPduType.UnconfirmedRequest)
        {
            EnqueueForPeer(e);
        }
        else
        {
            _ = Task.Run(() => DispatchReplyAsync(e));
        }
    }

    private void EnqueueForPeer(BacnetApduReceivedEventArgs e)
    {
        lock (_lock)
        {
            var previous = _peerTails.TryGetValue(e.Source, out var tail) ? tail : Task.CompletedTask;
            var next = previous.ContinueWith(_ => DispatchRequestAsync(e), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
            _peerTails[e.Source] = next;
            _ = next.ContinueWith(_ =>
            {
                lock (_lock)
                {
                    if (_peerTails.TryGetValue(e.Source, out var current) && current == next)
                    {
                        _peerTails.Remove(e.Source);
                    }
                }
            }, TaskScheduler.Default);
        }
    }

    private async Task DispatchReplyAsync(BacnetApduReceivedEventArgs e)
    {
        foreach (var handler in Snapshot())
        {
            if (await TryHandleAsync(handler, e).ConfigureAwait(false))
            {
                return;
            }
        }
    }

    private async Task DispatchRequestAsync(BacnetApduReceivedEventArgs e)
    {
        if (e.PduType == BacnetPduType.UnconfirmedRequest)
        {
            foreach (var handler in Snapshot())
            {
                await TryHandleAsync(handler, e).ConfigureAwait(false);
            }
            return;
        }
        if (!BacnetApduCodec.TryDecodeConfirmedRequestHeader(e.Apdu.Span, out var invokeId, out _, out _, out var service, out _, out _, out _, out _))
        {
            return;
        }
        IBacnetServiceHandler? owner;
        lock (_lock)
        {
            _serviceOwners.TryGetValue(service, out owner);
        }
        if (owner != null)
        {
            await TryHandleAsync(owner, e).ConfigureAwait(false);
            return;
        }
        foreach (var handler in Snapshot())
        {
            if (await TryHandleAsync(handler, e).ConfigureAwait(false))
            {
                return;
            }
        }
        if (BacnetMessageBuilder.BuildRejectPayload(invokeId, BacnetRejectReason.UnrecognizedService) is { } reject)
        {
            await SendAsync(e.Source, reject).ConfigureAwait(false);
        }
    }

    private List<IBacnetServiceHandler> Snapshot()
    {
        lock (_lock)
        {
            return new List<IBacnetServiceHandler>(_handlers);
        }
    }

    private async Task<bool> TryHandleAsync(IBacnetServiceHandler handler, BacnetApduReceivedEventArgs e)
    {
        try
        {
            return await handler.HandleIncomingMessageAsync(this, e.Source, e.PduType, e.Apdu).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing handler {HandlerName} for incoming packet", handler.Name);
            return false;
        }
    }
    private static BacnetNetworkLayer SinglePort(IBacnetDataLink dataLink)
    {
        ArgumentNullException.ThrowIfNull(dataLink);
        var network = new BacnetNetworkLayer();
        network.AddPort(dataLink);
        return network;
    }

    /// <summary>Stops and disposes the node's own network layer.</summary>
    public async ValueTask DisposeAsync()
    {
        Network.ApduReceived -= OnApduReceived;
        Network.NetworkRejected -= OnNetworkRejected;
        Network.RouterBusy -= OnRouterBusy;
        if (_ownsNetwork)
        {
            await Network.DisposeAsync().ConfigureAwait(false);
        }
        GC.SuppressFinalize(this);
    }

    /// <summary>Disposes the node's own network layer (and its data link).</summary>
    public void Dispose()
    {
        Network.ApduReceived -= OnApduReceived;
        Network.NetworkRejected -= OnNetworkRejected;
        Network.RouterBusy -= OnRouterBusy;
        if (_ownsNetwork)
        {
            Network.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}