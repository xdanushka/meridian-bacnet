using System.Collections.Concurrent;
using Bacnet.Core;

namespace Bacnet.Client;

/// <summary>
/// A remote BACnet device: its final address (network 0 and the data-link MAC when it is on a
/// directly connected network, or its network number and MAC behind a router) and what it supports.
/// The network layer finds the router for a remote network; nothing about routing is kept here.
/// </summary>
public class BacnetDevice
{
    private byte _invokeIdCounter = 0;
    private readonly object _invokeIdLock = new();

    /// <summary>
    /// The unique Device Instance Number.
    /// </summary>
    public uint Instance { get; }

    /// <summary>
    /// The logical BACnet Address of the device (Network Number + MAC).
    /// </summary>
    public BacnetAddress Address { get; }

    /// <summary>
    /// The port (data link name) the device is reached on, when the node has several ports and the
    /// address alone does not say which. Null lets the network layer choose.
    /// </summary>
    public string? Port { get; init; }

    /// <summary>When the device was last heard from (I-Am) or added.</summary>
    public DateTimeOffset LastSeen { get; set; }
    /// <summary>Protocol_Services_Supported, once read with <see cref="ClientTransactionHandler.ReadDeviceCapabilitiesAsync"/>.</summary>
    public BacnetBitString? ServicesSupported { get; set; }
    /// <summary>
    /// True when the device supports a confirmed service, by Protocol_Services_Supported. Null when
    /// the services have not been read.
    /// </summary>
    public bool? Supports(BacnetConfirmedServiceChoice service) =>
        ServicesSupported is { } bits ? ServiceBit(service) is var bit && bit < bits.BitCount && bits[bit] : null;
    /// <summary>
    /// BACnetServicesSupported bit for a confirmed service (Clause 21): the same number up to 25,
    /// then the bits added in later revisions.
    /// </summary>
    private static int ServiceBit(BacnetConfirmedServiceChoice service) => (int)service switch
    {
        26 => 35, // readRange
        27 => 37, // lifeSafetyOperation
        28 => 38, // subscribeCOVProperty
        29 => 39, // getEventInformation
        30 => 41, // subscribeCOVPropertyMultiple
        31 => 42, // confirmedCOVNotificationMultiple
        32 => 44, // confirmedAuditNotification
        33 => 45, // auditLogQuery
        var other => other
    };
    public ushort VendorId { get; set; }
    public BacnetSegmentation Segmentation { get; set; }
    public ushort MaxApdu { get; set; }

    private readonly ConcurrentDictionary<BacnetObjectId, BacnetObject> _objects = new();

    public BacnetDevice(uint instance, BacnetAddress address)
    {
        Instance = instance;
        Address = address;
    }

    /// <summary>
    /// Issues a unique 0-255 transaction ID strictly for this device, ensuring slow MS/TP 
    /// devices have their own transaction space isolated from fast IP devices.
    /// </summary>
    public byte GetNextInvokeId()
    {
        lock (_invokeIdLock)
        {
            _invokeIdCounter = (byte)((_invokeIdCounter + 1) & 0xFF);
            return _invokeIdCounter;
        }
    }

    public void AddOrUpdateObject(BacnetObject obj)
    {
        _objects[obj.ObjectId] = obj;
    }

    public BacnetObject? GetObject(BacnetObjectId objectId)
    {
        return _objects.TryGetValue(objectId, out var obj) ? obj : null;
    }

    public IReadOnlyList<BacnetObject> Objects => _objects.Values.ToList();
}
