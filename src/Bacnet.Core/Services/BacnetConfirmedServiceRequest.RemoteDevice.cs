using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetConfirmedServiceRequest
{
    // ==========================================================================
    // CHOICE [17] device-communication-control
    // ==========================================================================

    public sealed class DeviceCommunicationControl : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.DeviceCommunicationControl;

        public ushort? TimeDuration { get; }
        public BacnetEnableDisableChoice EnableDisable { get; }
        public string? Password { get; }

        public DeviceCommunicationControl(BacnetEnableDisableChoice enableDisable, ushort? timeDuration = null, string? password = null)
        {
            if (password != null && password.Length > 20)
                throw new ArgumentException("Password cannot exceed 20 characters.", nameof(password));

            TimeDuration = timeDuration;
            EnableDisable = enableDisable;
            Password = password;
        }
    }

    // ==========================================================================
    // CHOICE [18] confirmed-private-transfer
    // ==========================================================================

    public sealed class ConfirmedPrivateTransfer : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.ConfirmedPrivateTransfer;

        public ushort VendorId { get; }
        public uint ServiceNumber { get; }
        public ReadOnlyMemory<BacnetValue> ServiceParameters { get; }

        public ConfirmedPrivateTransfer(ushort vendorId, uint serviceNumber, BacnetValue[]? serviceParameters = null)
        {
            VendorId = vendorId;
            ServiceNumber = serviceNumber;
            ServiceParameters = serviceParameters;
        }
    }

    // ==========================================================================
    // CHOICE [19] confirmed-text-message
    // ==========================================================================

    public sealed class ConfirmedTextMessage : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.ConfirmedTextMessage;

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

        public ConfirmedTextMessage(BacnetObjectId textMessageSourceDevice, BacnetMessagePriority messagePriority, string message, MessageClassChoice? messageClass = null)
        {
            TextMessageSourceDevice = textMessageSourceDevice;
            MessagePriority = messagePriority;
            Message = message;
            MessageClass = messageClass;
        }
    }

    // ==========================================================================
    // CHOICE [20] reinitialize-device
    // ==========================================================================

    public sealed class ReinitializeDevice : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.ReinitializeDevice;

        public BacnetReinitializedState ReinitializedStateOfDevice { get; }
        public string? Password { get; }

        public ReinitializeDevice(BacnetReinitializedState reinitializedStateOfDevice, string? password = null)
        {
            if (password != null && password.Length > 20)
                throw new ArgumentException("Password cannot exceed 20 characters.", nameof(password));

            ReinitializedStateOfDevice = reinitializedStateOfDevice;
            Password = password;
        }
    }
}
