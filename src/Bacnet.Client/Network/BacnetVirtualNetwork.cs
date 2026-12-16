using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Client.Network;

/// <summary>An APDU on its way to a station (or every station) of a virtual network.</summary>
/// <param name="StationMac">The station's MAC, or null for every station.</param>
/// <param name="Source">The sender's final address; reply to it.</param>
/// <param name="Port">The port it arrived on, when it came from outside.</param>
/// <param name="PduType">The APDU type.</param>
/// <param name="Apdu">The APDU.</param>
public sealed record BacnetVirtualDelivery(byte[]? StationMac, BacnetAddress Source, string? Port, BacnetPduType PduType, ReadOnlyMemory<byte> Apdu);

/// <summary>An APDU sent by a station of a virtual network.</summary>
/// <param name="StationMac">The sending station's MAC.</param>
/// <param name="Destination">The final destination address.</param>
/// <param name="Apdu">The APDU.</param>
/// <param name="Options">The send options the station used.</param>
public sealed record BacnetVirtualTransmission(byte[] StationMac, BacnetAddress Destination, ReadOnlyMemory<byte> Apdu, BacnetSendOptions Options);

/// <summary>
/// A simulated medium between the router and the stations of a virtual network, for example a
/// virtual MS/TP segment with real timing. When set, every delivery and transmission passes
/// through it; it hands them back with <see cref="BacnetVirtualNetwork.CompleteDeliveryAsync"/>
/// and <see cref="BacnetVirtualNetwork.ForwardFromStationAsync"/>.
/// </summary>
public interface IBacnetVirtualMedium
{
    /// <summary>Carries an APDU from the router to a station (or all of them).</summary>
    Task CarryToStationAsync(BacnetVirtualDelivery delivery);

    /// <summary>Carries an APDU from a station towards its destination.</summary>
    Task CarryFromStationAsync(BacnetVirtualTransmission transmission);
}

/// <summary>
/// A network of stations (usually local devices) hosted behind a <see cref="BacnetNetworkLayer"/>,
/// which acts as their router. Stations are addressed as network <see cref="NetworkNumber"/> and
/// their MAC. Their replies carry SNET/SADR, and replies to other networks go to the right router.
/// </summary>
/// <remarks>
/// Network number 0 hosts stations directly on the local network instead: nothing is announced,
/// no SNET is added, and the application delivers local traffic to the stations itself.
/// </remarks>
public sealed class BacnetVirtualNetwork : IDisposable
{
    private readonly BacnetNetworkLayer _network;
    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<BacnetAddress, Station> _stations = new();

    /// <summary>Creates the virtual network and registers it with <paramref name="network"/>.</summary>
    public BacnetVirtualNetwork(BacnetNetworkLayer network, ushort networkNumber, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(network);
        if (networkNumber == 0xFFFF)
        {
            throw new ArgumentOutOfRangeException(nameof(networkNumber), "65535 is the global broadcast network.");
        }
        _network = network;
        _logger = logger ?? NullLogger.Instance;
        NetworkNumber = networkNumber;
        network.Attach(this);
    }

    /// <summary>The network number (0: stations directly on the local network).</summary>
    public ushort NetworkNumber { get; }

    /// <summary>The network layer that routes for this network.</summary>
    public BacnetNetworkLayer NetworkLayer => _network;

    /// <summary>An optional simulated medium between router and stations.</summary>
    public IBacnetVirtualMedium? Medium { get; set; }

    /// <summary>The MACs of the stations.</summary>
    public IReadOnlyList<byte[]> Stations => _stations.Keys.Select(k => k.GetMacBytes()).ToArray();

    /// <summary>
    /// Adds a station. <paramref name="receive"/> is called for every APDU delivered to it; the
    /// returned sender sends from the station (use it for replies and for the station's own requests).
    /// </summary>
    public IBacnetSender AddStation(ReadOnlySpan<byte> mac, Func<BacnetVirtualDelivery, Task> receive)
    {
        ArgumentNullException.ThrowIfNull(receive);
        if (mac.Length is 0 or > 18)
        {
            throw new ArgumentException("A station MAC has 1 to 18 bytes.", nameof(mac));
        }
        var key = new BacnetAddress(0, mac);
        var station = new Station(this, mac.ToArray(), receive);
        if (!_stations.TryAdd(key, station))
        {
            throw new InvalidOperationException($"Station {key} is already on virtual network {NetworkNumber}.");
        }
        return station;
    }

    /// <summary>Removes a station.</summary>
    public bool RemoveStation(ReadOnlySpan<byte> mac) => _stations.TryRemove(new BacnetAddress(0, mac), out _);

    /// <summary>True when a station with this MAC exists.</summary>
    public bool HasStation(ReadOnlySpan<byte> mac) => _stations.ContainsKey(new BacnetAddress(0, mac));

    /// <summary>The sender of a station, for messages the application sends on its behalf.</summary>
    public IBacnetSender GetSender(ReadOnlySpan<byte> mac) =>
        _stations.TryGetValue(new BacnetAddress(0, mac), out var station)
            ? station
            : throw new KeyNotFoundException($"No station {Convert.ToHexString(mac)} on virtual network {NetworkNumber}.");

    /// <summary>
    /// Delivers an APDU to a station (or every station), through the medium when there is one.
    /// Use it for traffic the application routes to the stations itself (local traffic).
    /// </summary>
    public Task DeliverAsync(BacnetVirtualDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        return Medium is { } medium ? medium.CarryToStationAsync(delivery) : CompleteDeliveryAsync(delivery);
    }

    /// <summary>Hands an APDU to the station(s), without the medium. Called by the medium.</summary>
    public async Task CompleteDeliveryAsync(BacnetVirtualDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        if (delivery.StationMac is { } mac)
        {
            if (_stations.TryGetValue(new BacnetAddress(0, mac), out var station))
            {
                await station.ReceiveAsync(delivery).ConfigureAwait(false);
            }
            return;
        }
        foreach (var station in _stations.Values)
        {
            await station.ReceiveAsync(delivery with { StationMac = station.Mac }).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Sends what a station transmitted, without the medium: to another station of this network,
    /// or out through the network layer with the station's address as SNET/SADR. Called by the medium.
    /// </summary>
    public async Task ForwardFromStationAsync(BacnetVirtualTransmission transmission, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transmission);
        var destination = transmission.Destination;
        BacnetAddress? source = NetworkNumber == 0 ? null : new BacnetAddress(NetworkNumber, transmission.StationMac);
        var pduType = transmission.Apdu.Length > 0 ? (BacnetPduType)(transmission.Apdu.Span[0] >> 4) : BacnetPduType.UnconfirmedRequest;

        if (NetworkNumber != 0 && destination.NetworkNumber == NetworkNumber)
        {
            await DeliverBetweenStationsAsync(transmission, source!.Value, pduType, destination.IsMacBroadcast ? null : destination.GetMacBytes()).ConfigureAwait(false);
            return;
        }
        if (destination.NetworkNumber == 0xFFFF && source is { } globalSource)
        {
            await DeliverBetweenStationsAsync(transmission, globalSource, pduType, null).ConfigureAwait(false);
        }
        await _network.SendFromAsync(source, destination, transmission.Apdu, transmission.Options, cancellationToken).ConfigureAwait(false);
    }

    internal Task DeliverFromNetworkAsync(byte[]? stationMac, BacnetAddress source, string? port, ReadOnlyMemory<byte> apdu)
    {
        if (apdu.Length == 0)
        {
            return Task.CompletedTask;
        }
        var pduType = (BacnetPduType)(apdu.Span[0] >> 4);
        return SafeAsync(DeliverAsync(new BacnetVirtualDelivery(stationMac, source, port, pduType, apdu)));
    }

    private async Task DeliverBetweenStationsAsync(BacnetVirtualTransmission transmission, BacnetAddress source, BacnetPduType pduType, byte[]? target)
    {
        if (target != null)
        {
            if (_stations.TryGetValue(new BacnetAddress(0, target), out var station))
            {
                await station.ReceiveAsync(new BacnetVirtualDelivery(station.Mac, source, null, pduType, transmission.Apdu)).ConfigureAwait(false);
            }
            return;
        }
        var sender = new BacnetAddress(0, transmission.StationMac);
        foreach (var (key, station) in _stations)
        {
            if (key != sender)
            {
                await station.ReceiveAsync(new BacnetVirtualDelivery(station.Mac, source, null, pduType, transmission.Apdu)).ConfigureAwait(false);
            }
        }
    }

    private async Task SafeAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Virtual network {Network}: delivery failed", NetworkNumber);
        }
    }

    /// <summary>Unregisters the network from its network layer.</summary>
    public void Dispose()
    {
        _network.Detach(this);
        _stations.Clear();
    }

    private sealed class Station : IBacnetSender
    {
        private readonly BacnetVirtualNetwork _owner;
        private readonly Func<BacnetVirtualDelivery, Task> _receive;

        public Station(BacnetVirtualNetwork owner, byte[] mac, Func<BacnetVirtualDelivery, Task> receive)
        {
            _owner = owner;
            Mac = mac;
            _receive = receive;
        }

        public byte[] Mac { get; }

        public Task ReceiveAsync(BacnetVirtualDelivery delivery) => _receive(delivery);

        public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> apdu, BacnetSendOptions options = default, CancellationToken cancellationToken = default)
        {
            // Copy: callers may reuse their buffers once the send returns.
            var transmission = new BacnetVirtualTransmission(Mac, destination, apdu.ToArray(), options);
            return _owner.Medium is { } medium
                ? medium.CarryFromStationAsync(transmission)
                : _owner.ForwardFromStationAsync(transmission, cancellationToken);
        }
    }
}