using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Client.Network;
using Bacnet.Core;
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

    /// <summary>Removes a service handler.</summary>
    public void UnregisterHandler(IBacnetServiceHandler handler)
    {
        lock (_lock)
        {
            _handlers.Remove(handler);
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

    private void OnApduReceived(object? sender, BacnetApduReceivedEventArgs e)
    {
        _ = Task.Run(async () =>
        {
            List<IBacnetServiceHandler> handlersCopy;
            lock (_lock)
            {
                handlersCopy = new List<IBacnetServiceHandler>(_handlers);
            }
            foreach (var handler in handlersCopy)
            {
                try
                {
                    await handler.HandleIncomingMessageAsync(this, e.Source, e.PduType, e.Apdu).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error executing handler {HandlerName} for incoming packet", handler.Name);
                }
            }
        });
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
        if (_ownsNetwork)
        {
            Network.Dispose();
        }
        GC.SuppressFinalize(this);
    }
}