using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Exceptions;

namespace Bacnet.Client.Database;

/// <summary>
/// Network Port object (ASHRAE 135 Clause 12.56): describes one data link port of a device.
/// For MS/TP ports it carries MAC_Address, Max_Master, Max_Info_Frames and Link_Speed.
/// Writes to the link settings set Changes_Pending; the hosting application applies them.
/// </summary>
public class NetworkPortObject : BacnetObjectBase
{
    public NetworkPortObject(BacnetObjectId objectId) : this(objectId, BacnetNetworkType.Ipv4)
    {
    }

    public NetworkPortObject(BacnetObjectId objectId, BacnetNetworkType networkType) : base(objectId)
    {
        if (objectId.Type != BacnetObjectType.NetworkPort)
        {
            throw new ArgumentException("NetworkPortObject must have ObjectType.NetworkPort");
        }

        SetProperty(BacnetPropertyIdentifier.ObjectName, BacnetValue.FromString($"Network_Port_{objectId.Instance}"));
        AddProperty(new StatusFlagsProperty(this));
        AddProperty(new ReliabilityProperty(this));
        AddProperty(new OutOfServiceProperty(this));
        AddProperty(new PortValueProperty(this, BacnetPropertyIdentifier.NetworkType, BacnetValue.FromEnumerated((uint)networkType)));
        AddProperty(new PortValueProperty(this, BacnetPropertyIdentifier.ProtocolLevel, BacnetValue.FromEnumerated((uint)BacnetProtocolLevel.BacnetApplication)));
        AddProperty(new PortValueProperty(this, BacnetPropertyIdentifier.NetworkNumber, BacnetValue.FromUnsigned(0), writable: true));
        AddProperty(new PortValueProperty(this, BacnetPropertyIdentifier.NetworkNumberQuality, BacnetValue.FromEnumerated((uint)BacnetNetworkNumberQuality.Unknown)));
        AddProperty(new PortValueProperty(this, BacnetPropertyIdentifier.ChangesPending, BacnetValue.FromBoolean(false)));
        AddProperty(new PortValueProperty(this, BacnetPropertyIdentifier.ApduLength, BacnetValue.FromUnsigned(1476)));
        AddProperty(new PortValueProperty(this, BacnetPropertyIdentifier.MacAddress, new BacnetValue(BacnetApplicationTags.OctetString, Array.Empty<byte>()), writable: true));
        AddProperty(new PortValueProperty(this, BacnetPropertyIdentifier.LinkSpeed, BacnetValue.FromReal(0), writable: true));

        if (networkType == BacnetNetworkType.Mstp)
        {
            AddProperty(new PortValueProperty(this, BacnetPropertyIdentifier.MaxMaster, BacnetValue.FromUnsigned(127), writable: true));
            AddProperty(new PortValueProperty(this, BacnetPropertyIdentifier.MaxInfoFrames, BacnetValue.FromUnsigned(1), writable: true));
        }
    }

    /// <summary>Raised after a client writes a link setting (MAC, Max_Master, Max_Info_Frames, Link_Speed, Network_Number).</summary>
    public event Action<NetworkPortObject, BacnetPropertyIdentifier>? LinkSettingWritten;

    public BacnetNetworkType NetworkType => (BacnetNetworkType)Convert.ToUInt32(GetPropertyValue(BacnetPropertyIdentifier.NetworkType)?.RawValue ?? 0u);

    /// <summary>Sets the values describing an MS/TP port as it is running.</summary>
    public void ConfigureMstp(byte macAddress, byte maxMaster, byte maxInfoFrames, int baudRate, ushort networkNumber, int apduLength)
    {
        SetProperty(BacnetPropertyIdentifier.MacAddress, new BacnetValue(BacnetApplicationTags.OctetString, new[] { macAddress }));
        SetProperty(BacnetPropertyIdentifier.MaxMaster, BacnetValue.FromUnsigned(maxMaster));
        SetProperty(BacnetPropertyIdentifier.MaxInfoFrames, BacnetValue.FromUnsigned(maxInfoFrames));
        SetProperty(BacnetPropertyIdentifier.LinkSpeed, BacnetValue.FromReal(baudRate));
        SetProperty(BacnetPropertyIdentifier.NetworkNumber, BacnetValue.FromUnsigned(networkNumber));
        SetProperty(BacnetPropertyIdentifier.NetworkNumberQuality, BacnetValue.FromEnumerated((uint)(networkNumber == 0
            ? BacnetNetworkNumberQuality.Unknown
            : BacnetNetworkNumberQuality.Configured)));
        SetProperty(BacnetPropertyIdentifier.ApduLength, BacnetValue.FromUnsigned((uint)apduLength));
        SetProperty(BacnetPropertyIdentifier.ChangesPending, BacnetValue.FromBoolean(false));
    }

    /// <summary>Sets the values describing an IP or SC port.</summary>
    public void ConfigureAddress(byte[] macAddress, ushort networkNumber, int apduLength)
    {
        SetProperty(BacnetPropertyIdentifier.MacAddress, new BacnetValue(BacnetApplicationTags.OctetString, macAddress));
        SetProperty(BacnetPropertyIdentifier.NetworkNumber, BacnetValue.FromUnsigned(networkNumber));
        SetProperty(BacnetPropertyIdentifier.NetworkNumberQuality, BacnetValue.FromEnumerated((uint)(networkNumber == 0
            ? BacnetNetworkNumberQuality.Unknown
            : BacnetNetworkNumberQuality.Configured)));
        SetProperty(BacnetPropertyIdentifier.ApduLength, BacnetValue.FromUnsigned((uint)apduLength));
    }

    public override void WriteProperty(BacnetPropertyIdentifier propertyId, BacnetValue value, uint? priority = null)
    {
        Validate(propertyId, value);
        base.WriteProperty(propertyId, value, priority);
        if (propertyId is BacnetPropertyIdentifier.MacAddress or BacnetPropertyIdentifier.MaxMaster or
            BacnetPropertyIdentifier.MaxInfoFrames or BacnetPropertyIdentifier.LinkSpeed or BacnetPropertyIdentifier.NetworkNumber)
        {
            SetProperty(BacnetPropertyIdentifier.ChangesPending, BacnetValue.FromBoolean(true));
            LinkSettingWritten?.Invoke(this, propertyId);
        }
    }

    private void Validate(BacnetPropertyIdentifier propertyId, BacnetValue value)
    {
        static BacnetPropertyWriteException Range(string message) =>
            new(BacnetErrorClass.Property, BacnetErrorCode.ValueOutOfRange, message);

        switch (propertyId)
        {
            case BacnetPropertyIdentifier.MaxMaster when Convert.ToUInt32(value.RawValue) is 0 or > 127:
                throw Range("Max_Master must be 1-127.");
            case BacnetPropertyIdentifier.MaxInfoFrames when Convert.ToUInt32(value.RawValue) is 0 or > 255:
                throw Range("Max_Info_Frames must be 1-255.");
            case BacnetPropertyIdentifier.MacAddress when NetworkType == BacnetNetworkType.Mstp &&
                                                         value.RawValue is not byte[] { Length: 1 }:
                throw Range("An MS/TP MAC_Address has one octet.");
            case BacnetPropertyIdentifier.MacAddress when NetworkType == BacnetNetworkType.Mstp &&
                                                         value.RawValue is byte[] { Length: 1 } mac && mac[0] == 255:
                throw Range("MAC address 255 is the MS/TP broadcast address.");
        }
    }

    /// <summary>A plain value property with a fixed application tag.</summary>
    private sealed class PortValueProperty : BacnetPropertyBase
    {
        private readonly bool _writable;
        private BacnetValue _value;

        public PortValueProperty(BacnetObjectBase parent, BacnetPropertyIdentifier id, BacnetValue value, bool writable = false)
            : base(id, parent)
        {
            _value = value;
            _writable = writable;
            ApplicationTag = value.Tag;
        }

        public override BacnetApplicationTags ApplicationTag { get; }

        public override BacnetPropertyAccess AccessType => _writable ? BacnetPropertyAccess.Writable : BacnetPropertyAccess.ReadOnly;

        public override BacnetValue GetValue() => _value;

        public override void SetValue(BacnetValue value)
        {
            if (value.Tag != ApplicationTag && value.Tag != BacnetApplicationTags.Null)
            {
                throw new BacnetPropertyWriteException(BacnetErrorClass.Property, BacnetErrorCode.InvalidDataType,
                    $"Property '{PropertyId}' expects {ApplicationTag}.");
            }

            _value = value;
        }
    }
}
