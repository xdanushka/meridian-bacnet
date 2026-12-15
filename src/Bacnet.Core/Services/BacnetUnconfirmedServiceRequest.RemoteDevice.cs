using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetUnconfirmedServiceRequest
{
    // ==========================================================================
    // CHOICE [0] i-am
    // ==========================================================================

    public sealed class IAm : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.IAm;

        public BacnetObjectId IAmDeviceIdentifier { get; }
        public uint MaxApduLengthAccepted { get; }
        public BacnetSegmentation SegmentationSupported { get; }
        public ushort VendorId { get; }

        public IAm(BacnetObjectId iAmDeviceIdentifier, uint maxApduLengthAccepted, BacnetSegmentation segmentationSupported, ushort vendorId)
        {
            IAmDeviceIdentifier = iAmDeviceIdentifier;
            MaxApduLengthAccepted = maxApduLengthAccepted;
            SegmentationSupported = segmentationSupported;
            VendorId = vendorId;
        }
    }

    // ==========================================================================
    // CHOICE [1] i-have
    // ==========================================================================

    public sealed class IHave : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.IHave;

        public BacnetObjectId DeviceIdentifier { get; }
        public BacnetObjectId ObjectIdentifier { get; }
        public string ObjectName { get; }

        public IHave(BacnetObjectId deviceIdentifier, BacnetObjectId objectIdentifier, string objectName)
        {
            DeviceIdentifier = deviceIdentifier;
            ObjectIdentifier = objectIdentifier;
            ObjectName = objectName;
        }
    }

    // ==========================================================================
    // CHOICE [4] unconfirmed-private-transfer
    // ==========================================================================

    public sealed class UnconfirmedPrivateTransfer : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.UnconfirmedPrivateTransfer;

        public ushort VendorId { get; }
        public uint ServiceNumber { get; }
        public ReadOnlyMemory<BacnetValue> ServiceParameters { get; }

        public UnconfirmedPrivateTransfer(ushort vendorId, uint serviceNumber, BacnetValue[]? serviceParameters = null)
        {
            VendorId = vendorId;
            ServiceNumber = serviceNumber;
            ServiceParameters = serviceParameters;
        }
    }

    // ==========================================================================
    // CHOICE [5] unconfirmed-text-message
    // ==========================================================================

    public sealed class UnconfirmedTextMessage : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.UnconfirmedTextMessage;

        public readonly struct MessageClassChoice
        {
            public bool IsNumeric { get; }
            public uint Numeric { get; }
            public string? Character { get; }

            private MessageClassChoice(bool isNumeric, uint numeric, string? character)
            {
                IsNumeric = isNumeric;
                Numeric = numeric;
                Character = character;
            }

            public static MessageClassChoice FromNumeric(uint numeric) => new(true, numeric, null);
            public static MessageClassChoice FromCharacter(string character) => new(false, default, character);
        }

        public BacnetObjectId TextMessageSourceDevice { get; }
        public MessageClassChoice? MessageClass { get; }
        public BacnetMessagePriority MessagePriority { get; }
        public string Message { get; }

        public UnconfirmedTextMessage(BacnetObjectId textMessageSourceDevice, BacnetMessagePriority messagePriority, string message, MessageClassChoice? messageClass = null)
        {
            TextMessageSourceDevice = textMessageSourceDevice;
            MessagePriority = messagePriority;
            Message = message;
            MessageClass = messageClass;
        }
    }

    // ==========================================================================
    // CHOICE [6] time-synchronization
    // ==========================================================================

    public sealed class TimeSynchronization : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.TimeSynchronization;

        public BacnetDateTime Time { get; }

        public TimeSynchronization(BacnetDateTime time)
        {
            Time = time;
        }
    }

    // ==========================================================================
    // CHOICE [7] who-has
    // ==========================================================================

    public sealed class WhoHas : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.WhoHas;

        public readonly struct Limits
        {
            public uint Low { get; }
            public uint High { get; }
            public Limits(uint low, uint high) { Low = low; High = high; }
        }

        public readonly struct ObjectChoice
        {
            public bool IsIdentifier { get; }
            public BacnetObjectId Identifier { get; }
            public string? Name { get; }

            private ObjectChoice(bool isIdentifier, BacnetObjectId identifier, string? name)
            {
                IsIdentifier = isIdentifier;
                Identifier = identifier;
                Name = name;
            }

            public static ObjectChoice FromIdentifier(BacnetObjectId identifier) => new(true, identifier, null);
            public static ObjectChoice FromName(string name) => new(false, default, name);
        }

        public Limits? DeviceInstanceRangeLimits { get; }
        public ObjectChoice Object { get; }

        public WhoHas(ObjectChoice objectChoice, Limits? deviceInstanceRangeLimits = null)
        {
            Object = objectChoice;
            DeviceInstanceRangeLimits = deviceInstanceRangeLimits;
        }
    }

    // ==========================================================================
    // CHOICE [8] who-is
    // ==========================================================================

    public sealed class WhoIs : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.WhoIs;

        public uint? LowLimit { get; }
        public uint? HighLimit { get; }

        public WhoIs(uint? lowLimit = null, uint? highLimit = null)
        {
            if (lowLimit.HasValue != highLimit.HasValue)
                throw new ArgumentException("Low and High limits must both be present or both be omitted.");

            LowLimit = lowLimit;
            HighLimit = highLimit;
        }
    }

    // ==========================================================================
    // CHOICE [9] utc-time-synchronization
    // ==========================================================================

    public sealed class UtcTimeSynchronization : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.UtcTimeSynchronization;

        public BacnetDateTime Time { get; }

        public UtcTimeSynchronization(BacnetDateTime time)
        {
            Time = time;
        }
    }

    // ==========================================================================
    // CHOICE [13] who-Am-I
    // ==========================================================================

    public sealed class WhoAmI : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.WhoAmI;

        public ushort VendorId { get; }
        public string ModelName { get; }
        public string SerialNumber { get; }

        public WhoAmI(ushort vendorId, string modelName, string serialNumber)
        {
            VendorId = vendorId;
            ModelName = modelName;
            SerialNumber = serialNumber;
        }
    }

    // ==========================================================================
    // CHOICE [14] you-Are
    // ==========================================================================

    public sealed class YouAre : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.YouAre;

        public ushort VendorId { get; }
        public string ModelName { get; }
        public string SerialNumber { get; }
        public BacnetObjectId? DeviceIdentifier { get; }
        public ReadOnlyMemory<byte>? DeviceMacAddress { get; }

        public YouAre(ushort vendorId, string modelName, string serialNumber, BacnetObjectId? deviceIdentifier = null, byte[]? deviceMacAddress = null)
        {
            VendorId = vendorId;
            ModelName = modelName;
            SerialNumber = serialNumber;
            DeviceIdentifier = deviceIdentifier;
            DeviceMacAddress = deviceMacAddress is { Length: > 0 }
                ? deviceMacAddress
                : (ReadOnlyMemory<byte>?)null;
        }
    }
}
