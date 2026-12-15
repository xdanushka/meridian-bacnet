using System;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetCOVSubscription SEQUENCE values.
/// </summary>
public static class BacnetCOVSubscriptionCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetCOVSubscription subscription)
    {
        // 1. recipient [0] BACnetRecipientProcess (Opening Tag)
        if (!writer.TryWriteOpeningTag(0)) return false;

        // recipient [0] BACnetRecipient (Opening Tag)
        if (!writer.TryWriteOpeningTag(0)) return false;
        if (subscription.Recipient.Choice == BacnetRecipientChoice.Device)
        {
            // [0] device
            if (!writer.TryWriteContextObjectId(0, subscription.Recipient.Device)) return false;
        }
        else
        {
            // [1] address (Opening Tag)
            if (!writer.TryWriteOpeningTag(1)) return false;
            if (!BacnetAddressCodec.TryEncode(ref writer, subscription.Recipient.Address)) return false;
            if (!writer.TryWriteClosingTag(1)) return false;
        }
        if (!writer.TryWriteClosingTag(0)) return false;

        // processIdentifier [1] Unsigned
        if (!writer.TryWriteContextUnsigned(1, subscription.SubscriberProcessIdentifier)) return false;

        if (!writer.TryWriteClosingTag(0)) return false;

        // 2. monitoredPropertyReference [1] BACnetObjectPropertyReference (Opening Tag)
        if (!writer.TryWriteOpeningTag(1)) return false;
        if (!BacnetObjectPropertyReferenceCodec.TryEncode(ref writer, subscription.MonitoredPropertyReference)) return false;
        if (!writer.TryWriteClosingTag(1)) return false;

        // 3. issueConfirmedNotifications [2] BOOLEAN
        if (!writer.TryWriteBooleanContext(2, subscription.IssueConfirmedNotifications)) return false;

        // 4. timeRemaining [3] Unsigned
        if (!writer.TryWriteContextUnsigned(3, subscription.TimeRemaining)) return false;

        // 5. covIncrement [4] REAL OPTIONAL
        if (subscription.CovIncrement.HasValue)
        {
            if (!writer.TryWriteContextReal(4, subscription.CovIncrement.Value)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetCOVSubscription subscription)
    {
        subscription = default!;

        // 1. recipient [0] BACnetRecipientProcess (Opening Tag)
        if (!reader.TryReadTag(out var outerRecipientOpening) || !outerRecipientOpening.IsOpeningTag || outerRecipientOpening.TagNumber != 0)
            return false;

        // recipient [0] BACnetRecipient (Opening Tag)
        if (!reader.TryReadTag(out var innerRecipientOpening) || !innerRecipientOpening.IsOpeningTag || innerRecipientOpening.TagNumber != 0)
            return false;

        if (!reader.TryReadTag(out var recipientChoiceTag)) return false;
        BacnetRecipient recipient;
        if (recipientChoiceTag.TagNumber == 0 && recipientChoiceTag.IsContextSpecific)
        {
            if (!reader.TryReadObjectId(out var deviceId)) return false;
            recipient = new BacnetRecipient(deviceId);
        }
        else if (recipientChoiceTag.TagNumber == 1 && recipientChoiceTag.IsOpeningTag)
        {
            if (!BacnetAddressCodec.TryDecode(ref reader, out var address)) return false;
            if (!reader.TryReadTag(out var addressClosing) || !addressClosing.IsClosingTagOf(1)) return false;
            recipient = new BacnetRecipient(address);
        }
        else
        {
            return false;
        }

        if (!reader.TryReadTag(out var innerRecipientClosing) || !innerRecipientClosing.IsClosingTagOf(0))
            return false;

        // processIdentifier [1] Unsigned
        if (!reader.TryReadContextUnsigned(1, out ulong subscriberProcessIdentifier)) return false;

        if (!reader.TryReadTag(out var outerRecipientClosing) || !outerRecipientClosing.IsClosingTagOf(0))
            return false;

        // 2. monitoredPropertyReference [1] BACnetObjectPropertyReference (Opening Tag)
        if (!reader.TryReadTag(out var refOpening) || !refOpening.IsOpeningTag || refOpening.TagNumber != 1)
            return false;
        if (!BacnetObjectPropertyReferenceCodec.TryDecode(ref reader, out var propertyRef))
            return false;
        if (!reader.TryReadTag(out var refClosing) || !refClosing.IsClosingTagOf(1))
            return false;

        // 3. issueConfirmedNotifications [2] BOOLEAN
        if (!reader.TryReadContextBoolean(2, out bool issueConfirmed)) return false;

        // 4. timeRemaining [3] Unsigned
        if (!reader.TryReadContextUnsigned(3, out ulong timeRemainingVal)) return false;
        uint timeRemaining = (uint)timeRemainingVal;

        // 5. covIncrement [4] REAL OPTIONAL
        float? covIncrement = null;
        if (reader.TryPeekTag(out var covIncTag) && covIncTag.TagNumber == 4 && covIncTag.IsContextSpecific)
        {
            if (!reader.TryReadContextReal(4, out float increment)) return false;
            covIncrement = increment;
        }

        subscription = new BacnetCOVSubscription(
            (uint)subscriberProcessIdentifier,
            recipient, 
            propertyRef, 
            issueConfirmed, 
            timeRemaining, 
            covIncrement
        );
        return true;
    }
}
