using System.Net;
using System.Net.WebSockets;
using System.Threading.Channels;
using Bacnet.Net.SC.Hub;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bacnet.Net.SC.Tests;

/// <summary>Runs a hub function behind an in-process Kestrel server (plain ws:// on loopback).</summary>
internal sealed class HubServer : IAsyncDisposable
{
    private readonly WebApplication _app;

    private HubServer(WebApplication app, BacnetScHub hub, Uri uri)
    {
        _app = app;
        Hub = hub;
        Uri = uri;
    }

    public BacnetScHub Hub { get; }
    public Uri Uri { get; }

    public static async Task<HubServer> StartAsync(Action<BacnetScHubOptions>? configure = null)
    {
        var options = new BacnetScHubOptions();
        configure?.Invoke(options);
        var hub = new BacnetScHub(options);

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(k => k.Listen(IPAddress.Loopback, 0));
        var app = builder.Build();
        app.UseWebSockets();
        app.Run(async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = 400;
                return;
            }

            using var socket = await context.WebSockets.AcceptWebSocketAsync(ScConstants.HubSubProtocol);
            var remote = $"{context.Connection.RemoteIpAddress}:{context.Connection.RemotePort}";
            await hub.HandleConnectionAsync(socket, new ScHubConnectionInfo(remote), context.RequestAborted);
        });

        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        var uri = new Uri(address.Replace("http://", "ws://", StringComparison.Ordinal));
        return new HubServer(app, hub, uri);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}

/// <summary>A raw BACnet/SC node: full control over the frames it sends; received frames go to an inbox.</summary>
internal sealed class TestNode : IAsyncDisposable
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    private readonly ClientWebSocket _socket = new();
    private readonly Channel<byte[]> _inbox = Channel.CreateUnbounded<byte[]>();
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private Task? _receiveLoop;

    private TestNode(ScVmac vmac, Guid uuid)
    {
        Vmac = vmac;
        Uuid = uuid;
    }

    public ScVmac Vmac { get; }
    public Guid Uuid { get; }
    public Task Closed => _closed.Task;
    public WebSocketCloseStatus? CloseStatus => _socket.CloseStatus;

    public static ScVmac MakeVmac(int n) => new(0x02, 0x00, 0x00, 0x00, (byte)(n >> 8), (byte)n);

    /// <summary>Opens the WebSocket and, unless <paramref name="handshake"/> is false, completes Connect-Request/Accept.</summary>
    public static async Task<TestNode> ConnectAsync(HubServer server, ScVmac vmac, Guid? uuid = null, bool handshake = true)
    {
        var node = new TestNode(vmac, uuid ?? Guid.NewGuid());
        node._socket.Options.AddSubProtocol(ScConstants.HubSubProtocol);
        await node._socket.ConnectAsync(server.Uri, CancellationToken.None);
        node._receiveLoop = Task.Run(node.ReceiveLoopAsync);
        if (handshake)
        {
            var accept = await node.HandshakeAsync();
            Assert.Equal(ScMessageFunction.ConnectAccept, accept.Function);
        }

        return node;
    }

    public async Task<ScMessage> HandshakeAsync()
    {
        var request = ScMessage.CreateConnectRequest(Vmac, Uuid);
        await SendAsync(request);
        var reply = await ReceiveAsync() ?? throw new TimeoutException("No reply to Connect-Request.");
        Assert.Equal(request.MessageId, reply.MessageId);
        return reply;
    }

    public Task SendAsync(ScMessage message) => SendRawAsync(message.ToBytes());

    public async Task SendRawAsync(byte[] frame)
    {
        await _sendLock.WaitAsync();
        try
        {
            await _socket.SendAsync(frame, WebSocketMessageType.Binary, true, CancellationToken.None);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task SendTextAsync(string text)
    {
        await _socket.SendAsync(System.Text.Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);
    }

    /// <summary>Next decoded frame, or null when none arrives within the timeout.</summary>
    public async Task<ScMessage?> ReceiveAsync(TimeSpan? timeout = null)
    {
        var frame = await ReceiveRawAsync(timeout);
        if (frame == null)
        {
            return null;
        }

        Assert.True(ScMessage.TryParse(frame, out var message, out var error), error);
        return message;
    }

    public async Task<byte[]?> ReceiveRawAsync(TimeSpan? timeout = null)
    {
        using var cts = new CancellationTokenSource(timeout ?? DefaultTimeout);
        try
        {
            return await _inbox.Reader.ReadAsync(cts.Token);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (ChannelClosedException)
        {
            return null;
        }
    }

    /// <summary>Waits until the hub closes the connection.</summary>
    public async Task<bool> WaitClosedAsync(TimeSpan? timeout = null)
    {
        var finished = await Task.WhenAny(_closed.Task, Task.Delay(timeout ?? DefaultTimeout));
        return finished == _closed.Task;
    }

    private async Task ReceiveLoopAsync()
    {
        var buffer = new byte[70_000];
        try
        {
            while (_socket.State == WebSocketState.Open)
            {
                using var frame = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await _socket.ReceiveAsync(buffer, CancellationToken.None);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        if (_socket.State == WebSocketState.CloseReceived)
                        {
                            await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
                        }

                        return;
                    }

                    frame.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                await _inbox.Writer.WriteAsync(frame.ToArray());
            }
        }
        catch (WebSocketException)
        {
            // Connection aborted.
        }
        finally
        {
            _inbox.Writer.TryComplete();
            _closed.TrySetResult();
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_socket.State == WebSocketState.Open)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "done", timeout.Token);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException)
        {
        }

        if (_receiveLoop != null)
        {
            await Task.WhenAny(_receiveLoop, Task.Delay(2000));
        }

        _socket.Dispose();
    }
}

internal static class Wait
{
    public static async Task UntilAsync(Func<bool> condition, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException("Condition not met in time.");
            }

            await Task.Delay(20);
        }
    }
}
