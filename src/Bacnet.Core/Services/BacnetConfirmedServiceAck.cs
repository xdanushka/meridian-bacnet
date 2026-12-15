using System;

namespace Bacnet.Core.Services;

/// <summary>
/// Abstract base for all confirmed service acknowledgments.
/// Defined in ASHRAE 135-2020 as BACnet-Confirmed-Service-ACK (CHOICE).
/// </summary>
/// <remarks>
/// A ComplexACK PDU carries exactly one of these payloads.
/// Only services that return data (Result(+)) have a corresponding ACK variant.
/// Simple services (like WriteProperty) are confirmed with a SimpleACK instead.
/// </remarks>
public abstract partial class BacnetConfirmedServiceAck
{
    /// <summary>Identifies the service choice.</summary>
    public abstract BacnetConfirmedServiceChoice ServiceAckChoice { get; }

    // Prevent external subclassing
    private BacnetConfirmedServiceAck() { }

    // ==========================================================================
    // CHOICE [12] read-property-ack
    // ==========================================================================

    /// <summary>
    /// Represents the ACK response to a ReadProperty-Request.
    /// Carries the value of the requested property.
    /// </summary>
    public sealed class ReadProperty : BacnetConfirmedServiceAck
    {
        /// <inheritdoc/>
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.ReadProperty;

        /// <summary>[0] The object that was read.</summary>
        public BacnetObjectId ObjectIdentifier { get; }

        /// <summary>[1] The property that was read.</summary>
        public BacnetPropertyIdentifier PropertyIdentifier { get; }

        /// <summary>[2] The array index of the property (optional).</summary>
        public uint? PropertyArrayIndex { get; }

        /// <summary>[3] The value of the property.</summary>
        public BacnetValue PropertyValue { get; }

        /// <summary>Initializes a read-property acknowledgment.</summary>
        public ReadProperty(BacnetObjectId objectIdentifier, BacnetPropertyIdentifier propertyIdentifier, BacnetValue propertyValue, uint? propertyArrayIndex = null)
        {
            ObjectIdentifier = objectIdentifier;
            PropertyIdentifier = propertyIdentifier;
            PropertyValue = propertyValue;
            PropertyArrayIndex = propertyArrayIndex;
        }

        public ReadProperty(BacnetObjectId objectIdentifier, BacnetPropertyReference propertyReference, BacnetValue propertyValue)
        {
            ObjectIdentifier = objectIdentifier;
            PropertyIdentifier = propertyReference.PropertyIdentifier;
            PropertyArrayIndex = propertyReference.PropertyArrayIndex;
            PropertyValue = propertyValue;
        }
    }
}
