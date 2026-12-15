using System.Collections.Concurrent;
using Bacnet.Core;
using Bacnet.IO;

namespace Bacnet.Client.Tests;

/// <summary>An in-memory broadcast medium: every link on it hears broadcasts, unicasts go to one MAC.</summary>
public sealed class InMemoryBus
{
    private readonly ConcurrentDictionary<BacnetAddress, InMemoryLink> _links = new();

    /// <summary>Every frame put on the bus, in order.</summary>
    public ConcurrentQueue<Frame> Frames { get; } = new();

    public InMemoryLink Attach(string name, params byte[] mac)
    {
        var link = new InMemoryLink(this, name, new BacnetAddress(0, mac));
        _links[link.LocalAddress] = link;
        return link;
    }

    internal void Send(InMemoryLink from, BacnetAddress? to, ReadOnlyMemory<byte> payload)
    {
        var copy = payload.ToArray();
        Frames.Enqueue(new Frame(from.LocalAddress, to, copy));
        if (to is { } target)
        {
            if (_links.TryGetValue(new BacnetAddress(0, target.GetMacBytes()), out var link) && link.IsConnected)
            {
                link.Deliver(from.LocalAddress, copy);
            }
            return;
        }
        foreach (var link in _links.Values)
        {
            if (link != from && link.IsConnected)
            {
                link.Deliver(from.LocalAddress, copy);
            }
        }
    }

    /// <summary>A frame on the bus. <see cref="To"/> is null for a broadcast.</summary>
    public sealed record Frame(BacnetAddress From, BacnetAddress? To, byte[] Payload)
    {
        public BacnetNpdu Npdu
        {
            get
            {
                Assert.True(BacnetNpduCodec.TryDecode(Payload, out var npdu, out _));
                return npdu;
            }
        }
    }
}

public sealed class InMemoryLink : IBacnetDataLink
{
    private readonly InMemoryBus _bus;

    internal InMemoryLink(InMemoryBus bus, string name, BacnetAddress local)
    {
        _bus = bus;
        Name = name;
        LocalAddress = local;
    }

    public string Name { get; }
    public BacnetAddress LocalAddress { get; }
    public bool IsConnected { get; private set; }
    public event EventHandler<BacnetMessageReceivedEventArgs>? MessageReceived;

    public Task StartAsync(CancellationToken cancellationToken = default) { IsConnected = true; return Task.CompletedTask; }
    public Task StopAsync(CancellationToken cancellationToken = default) { IsConnected = false; return Task.CompletedTask; }

    public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        if (destination.NetworkNumber != 0 || destination.MacLength != LocalAddress.MacLength)
        {
            throw new InvalidOperationException($"{Name} needs a {LocalAddress.MacLength}-byte MAC on network 0, not {destination}.");
        }
        _bus.Send(this, destination, payload);
        return Task.CompletedTask;
    }

    public Task BroadcastAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default)
    {
        _bus.Send(this, null, payload);
        return Task.CompletedTask;
    }

    internal void Deliver(BacnetAddress from, byte[] payload) =>
        MessageReceived?.Invoke(this, new BacnetMessageReceivedEventArgs(from, payload, Name));

    public void Dispose() => IsConnected = false;
}