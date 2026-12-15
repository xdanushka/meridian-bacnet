using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.IO;
using Microsoft.Extensions.Logging;

namespace Bacnet.Client;

public class BacnetNode : IBacnetSender, IDisposable
{
    private readonly ILogger<BacnetNode> _logger;
    private readonly IBacnetDataLink _dataLink;
    private readonly List<IBacnetServiceHandler> _handlers = new();
    private readonly object _lock = new();

    public IBacnetDataLink DataLink => _dataLink;

    public BacnetNode(ILogger<BacnetNode> logger, IBacnetDataLink dataLink)
    {
        _logger = logger;
        _dataLink = dataLink;
        _dataLink.MessageReceived += OnMessageReceived;
    }

    public void RegisterHandler(IBacnetServiceHandler handler)
    {
        lock (_lock)
        {
            _handlers.Add(handler);
        }
        _logger.LogInformation("Registered service handler: {Name}", handler.Name);
    }

    public void UnregisterHandler(IBacnetServiceHandler handler)
    {
        lock (_lock)
        {
            _handlers.Remove(handler);
        }
        _logger.LogInformation("Unregistered service handler: {Name}", handler.Name);
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Starting BACnet Node on link: {LinkName}", _dataLink.Name);
        await _dataLink.StartAsync(cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Stopping BACnet Node...");
        await _dataLink.StopAsync(cancellationToken);
    }

    public async Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload)
    {
        await _dataLink.SendAsync(destination, payload);
    }

    private void OnMessageReceived(object? sender, BacnetMessageReceivedEventArgs e)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                if (!BacnetNpduCodec.TryDecode(e.Payload.Span, out _, out int npduConsumed))
                {
                    return;
                }

                var apduSpan = e.Payload.Slice(npduConsumed);

                if (!BacnetApduCodec.TryDecodeHeader(apduSpan.Span, out var apduType, out _, out _, out _))
                {
                    return;
                }

                List<IBacnetServiceHandler> handlersCopy;
                lock (_lock)
                {
                    handlersCopy = new List<IBacnetServiceHandler>(_handlers);
                }

                foreach (var handler in handlersCopy)
                {
                    try
                    {
                        await handler.HandleIncomingMessageAsync(this, e.SourceAddress, apduType, apduSpan);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error executing handler {HandlerName} for incoming packet", handler.Name);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error handling message reception in BacnetNode");
            }
        });
    }

    public void Dispose()
    {
        _dataLink.MessageReceived -= OnMessageReceived;
        _dataLink.Dispose();
    }
}
