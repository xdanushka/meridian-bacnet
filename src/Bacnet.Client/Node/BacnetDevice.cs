using System.Collections.Concurrent;
using System.Net;
using Bacnet.Core;

namespace Bacnet.Client;

/// <summary>
/// Represents a BACnet device, either local on the IP sub-network or routed via a gateway (e.g., MS/TP).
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
    /// If null, the device is reached via Local Subnet Broadcast or direct IP unicast.
    /// If set, the device resides behind a router, and network packets must be sent to this IP Endpoint.
    /// </summary>
    public IPEndPoint? GatewayEndpoint { get; }

    public ushort VendorId { get; set; }
    public BacnetSegmentation Segmentation { get; set; }
    public ushort MaxApdu { get; set; }

    private readonly ConcurrentDictionary<BacnetObjectId, BacnetObject> _objects = new();

    public BacnetDevice(uint instance, BacnetAddress address, IPEndPoint? gatewayEndpoint = null)
    {
        Instance = instance;
        Address = address;
        GatewayEndpoint = gatewayEndpoint;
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
