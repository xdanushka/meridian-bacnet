using System;

namespace Bacnet.Core.Services;

/// <summary>
/// Abstract base for all confirmed service requests.
/// Defined in ASHRAE 135-2020 as BACnet-Confirmed-Service-Request (CHOICE).
/// </summary>
/// <remarks>
/// Each accepted confirmed service request will subclass this base so it can
/// be patterned matched by the application layer.
/// </remarks>
public abstract partial class BacnetConfirmedServiceRequest
{
    /// <summary>Identifies the service choice.</summary>
    public abstract BacnetConfirmedServiceChoice ServiceChoice { get; }

    // Prevent external subclassing
    private BacnetConfirmedServiceRequest() { }

    // ==========================================================================
    // CHOICE [12] read-property
    // ==========================================================================

    /// <summary>
    /// Represents the ReadProperty-Request service.
    /// Used to ask a device for the value of one property of one of its objects.
    /// </summary>
    public sealed class ReadProperty : BacnetConfirmedServiceRequest
    {
        /// <inheritdoc/>
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.ReadProperty;

        /// <summary>[0] The object to read from.</summary>
        public BacnetObjectId ObjectIdentifier { get; }

        /// <summary>[1] The specific property to read.</summary>
        public BacnetPropertyIdentifier PropertyIdentifier { get; }

        /// <summary>[2] The array index of the property (optional).</summary>
        public uint? PropertyArrayIndex { get; }

        /// <summary>Initializes a read-property request.</summary>
        public ReadProperty(BacnetObjectId objectIdentifier, BacnetPropertyIdentifier propertyIdentifier, uint? propertyArrayIndex = null)
        {
            ObjectIdentifier = objectIdentifier;
            PropertyIdentifier = propertyIdentifier;
            PropertyArrayIndex = propertyArrayIndex;
        }

        /// <summary>Convenience accessor for the combined property reference.</summary>
        public BacnetPropertyReference GetPropertyReference() => 
            PropertyArrayIndex.HasValue 
                ? new BacnetPropertyReference(PropertyIdentifier, PropertyArrayIndex.Value) 
                : new BacnetPropertyReference(PropertyIdentifier);
    }

    // ==========================================================================
    // CHOICE [15] write-property
    // ==========================================================================

    /// <summary>
    /// Represents the WriteProperty-Request service.
    /// Used to ask a device to modify the value of a single property.
    /// </summary>
    public sealed class WriteProperty : BacnetConfirmedServiceRequest
    {
        /// <inheritdoc/>
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.WriteProperty;

        /// <summary>[0] The object to modify.</summary>
        public BacnetObjectId ObjectIdentifier { get; }

        /// <summary>[1] The specific property to write to.</summary>
        public BacnetPropertyIdentifier PropertyIdentifier { get; }

        /// <summary>[2] The optional array index if writing to an array element.</summary>
        public uint? PropertyArrayIndex { get; }

        /// <summary>[3] The value to write.</summary>
        public BacnetValue PropertyValue { get; }

        /// <summary>[4] Optional priority (1-16) for commandable properties.</summary>
        public BacnetPriority? Priority { get; }

        /// <summary>
        /// Initializes a write-property request.
        /// A single value is written as-is. Several values (a whole array or list) are carried as one
        /// <see cref="BacnetApplicationTags.ContextSpecificEncoded"/> value holding a <c>BacnetValue[]</c>,
        /// which encodes as the sequence of application-tagged values.
        /// <see cref="BacnetPriority.None"/> is treated as "no priority".
        /// </summary>
        /// <exception cref="ArgumentException">Thrown when <paramref name="writeValue"/> has no values.</exception>
        public WriteProperty(BacnetObjectId objectIdentifier, BacnetPropertyValue writeValue)
        {
            if (writeValue.Values.IsEmpty)
                throw new ArgumentException("WriteProperty request must provide at least one value.", nameof(writeValue));

            ObjectIdentifier = objectIdentifier;
            PropertyIdentifier = writeValue.PropertyIdentifier;
            PropertyArrayIndex = writeValue.PropertyArrayIndex;
            PropertyValue = writeValue.Values.Length == 1
                ? writeValue.Values.Span[0]
                : new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, writeValue.Values.ToArray());
            Priority = writeValue.Priority == BacnetPriority.None ? null : writeValue.Priority;
        }

        /// <summary>Initializes a write-property request from raw components.</summary>
        public WriteProperty(BacnetObjectId objectIdentifier, BacnetPropertyIdentifier propertyIdentifier, BacnetValue propertyValue, uint? propertyArrayIndex = null, BacnetPriority? priority = null)
        {
            if (priority.HasValue && ((byte)priority.Value < 1 || (byte)priority.Value > 16))
                throw new ArgumentOutOfRangeException(nameof(priority), "BACnet priorities must be between 1 and 16 (inclusive).");

            ObjectIdentifier = objectIdentifier;
            PropertyIdentifier = propertyIdentifier;
            PropertyArrayIndex = propertyArrayIndex;
            PropertyValue = propertyValue;
            Priority = priority;
        }
    }
}
