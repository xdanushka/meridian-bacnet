using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.IO;
using Bacnet.IO.Codecs;

namespace Bacnet.Client;

/// <summary>A device announced itself with I-Am, or was added to the registry.</summary>
public sealed class BacnetDeviceFoundEventArgs : EventArgs
{
    /// <summary>Creates the event arguments.</summary>
    public BacnetDeviceFoundEventArgs(BacnetDevice device, bool isNew)
    {
        Device = device;
        IsNew = isNew;
    }

    /// <summary>The registry entry.</summary>
    public BacnetDevice Device { get; }

    /// <summary>False when the device was already known at that address.</summary>
    public bool IsNew { get; }
}

/// <summary>An I-Have answer to Who-Has.</summary>
/// <param name="Source">The address it came from.</param>
/// <param name="Device">The device that has the object.</param>
/// <param name="ObjectId">The object.</param>
/// <param name="ObjectName">The object's name.</param>
public sealed record BacnetObjectFound(BacnetAddress Source, BacnetObjectId Device, BacnetObjectId ObjectId, string ObjectName);

/// <summary>
/// The devices a node knows: filled from I-Am (Who-Is answers and announcements), from MS/TP
/// slave scans, and by the application. Register it as a handler on the node. Entries are
/// <see cref="BacnetDevice"/> objects that the client methods take.
/// </summary>
public sealed class BacnetDeviceRegistry : IBacnetServiceHandler
{
    /// <summary>Device instance 4194303: "the device that receives this request" (Clause 12.11.1).</summary>
    public const uint WildcardDeviceInstance = 4194303;

    private readonly ConcurrentDictionary<(BacnetAddress Address, uint Instance), BacnetDevice> _devices = new();
    private readonly string? _port;

    /// <summary>Creates a registry. Devices found get <paramref name="port"/> as their <see cref="BacnetDevice.Port"/>.</summary>
    public BacnetDeviceRegistry(string? port = null)
    {
        _port = port;
    }

    /// <inheritdoc />
    public string Name => "Device registry";

    /// <summary>A device was found or announced itself again.</summary>
    public event EventHandler<BacnetDeviceFoundEventArgs>? DeviceFound;

    /// <summary>An I-Have arrived.</summary>
    public event EventHandler<BacnetObjectFound>? ObjectFound;

    /// <summary>Every known device.</summary>
    public IReadOnlyCollection<BacnetDevice> Devices => _devices.Values.ToArray();

    /// <summary>Finds a device by instance (the most recently seen one when several share it).</summary>
    public bool TryGet(uint instance, out BacnetDevice device)
    {
        device = _devices.Values.Where(d => d.Instance == instance).OrderByDescending(d => d.LastSeen).FirstOrDefault()!;
        return device != null;
    }

    /// <summary>Finds a device by address and instance.</summary>
    public bool TryGet(BacnetAddress address, uint instance, out BacnetDevice device) =>
        _devices.TryGetValue((address, instance), out device!);

    /// <summary>Adds a device, or returns the one already at that address and instance.</summary>
    public BacnetDevice GetOrAdd(BacnetDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        var added = false;
        var entry = _devices.GetOrAdd((device.Address, device.Instance), _ => { added = true; return device; });
        entry.LastSeen = DateTimeOffset.UtcNow;
        DeviceFound?.Invoke(this, new BacnetDeviceFoundEventArgs(entry, added));
        return entry;
    }

    /// <summary>Removes a device.</summary>
    public bool Remove(BacnetDevice device) => _devices.TryRemove((device.Address, device.Instance), out _);

    /// <summary>Forgets every device.</summary>
    public void Clear() => _devices.Clear();

    /// <inheritdoc />
    public Task<bool> HandleIncomingMessageAsync(IBacnetSender sender, BacnetAddress source, BacnetPduType pduType, ReadOnlyMemory<byte> apdu)
    {
        if (pduType != BacnetPduType.UnconfirmedRequest || apdu.Length < 2)
        {
            return Task.FromResult(false);
        }
        var choice = (BacnetUnconfirmedServiceChoice)apdu.Span[1];
        var reader = new BacnetReader(apdu.Span[2..]);
        if (choice == BacnetUnconfirmedServiceChoice.IAm && IAm.TryDecode(ref reader, out var iAm) && iAm != null)
        {
            var instance = iAm.IAmDeviceIdentifier.Instance;
            var added = false;
            var device = _devices.GetOrAdd((source, instance), _ => { added = true; return new BacnetDevice(instance, source) { Port = _port }; });
            device.VendorId = iAm.VendorId;
            device.MaxApdu = (ushort)Math.Min(iAm.MaxApduLengthAccepted, ushort.MaxValue);
            device.Segmentation = iAm.SegmentationSupported;
            device.LastSeen = DateTimeOffset.UtcNow;
            DeviceFound?.Invoke(this, new BacnetDeviceFoundEventArgs(device, added));
            return Task.FromResult(true);
        }
        if (choice == BacnetUnconfirmedServiceChoice.IHave && IHave.TryDecode(ref reader, out var iHave) && iHave != null)
        {
            ObjectFound?.Invoke(this, new BacnetObjectFound(source, iHave.DeviceIdentifier, iHave.ObjectIdentifier, iHave.ObjectName));
            return Task.FromResult(true);
        }
        return Task.FromResult(false);
    }

    /// <summary>
    /// Finds MS/TP slaves on a directly connected MS/TP port. Slaves cannot answer Who-Is, so each
    /// MAC is asked for the Object_Identifier of the wildcard device (4194303). Found devices are
    /// added with max APDU 480 and no segmentation. Returns the number found.
    /// </summary>
    public async Task<int> ScanMstpSlavesAsync(
        ClientTransactionHandler client,
        byte firstMac,
        byte lastMac,
        byte? ownMac = null,
        int parallelism = 4,
        TimeSpan? timeoutPerMac = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        if (firstMac > lastMac || lastMac >= 255)
        {
            throw new ArgumentException("Choose a MAC range within 0-254 with the first MAC not above the last.");
        }
        var options = new BacnetRequestOptions { Timeout = timeoutPerMac ?? TimeSpan.FromMilliseconds(500) };
        var wildcard = new BacnetObjectId(BacnetObjectType.Device, WildcardDeviceInstance);
        var found = 0;
        var macs = Enumerable.Range(firstMac, lastMac - firstMac + 1).Select(m => (byte)m).Where(m => m != ownMac);
        await Parallel.ForEachAsync(macs, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, parallelism), CancellationToken = cancellationToken }, async (mac, ct) =>
        {
            var address = new BacnetAddress(0, [mac]);
            var probe = new BacnetDevice(WildcardDeviceInstance, address) { MaxApdu = 480, Port = _port };
            var response = await client.ReadPropertyAsync(probe, wildcard, BacnetPropertyIdentifier.ObjectIdentifier, null, options, ct).ConfigureAwait(false);
            if (response.IsOk && response.Value.RawValue is BacnetObjectId { Type: BacnetObjectType.Device } id)
            {
                GetOrAdd(new BacnetDevice(id.Instance, address) { MaxApdu = 480, Segmentation = BacnetSegmentation.NoSegmentation, Port = _port });
                Interlocked.Increment(ref found);
            }
        }).ConfigureAwait(false);
        return found;
    }
}