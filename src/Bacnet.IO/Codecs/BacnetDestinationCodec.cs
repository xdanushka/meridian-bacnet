using System;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetDestination SEQUENCE values.
/// </summary>
public static class BacnetDestinationCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetDestination destination)
{
    // 1. validDays — Write as raw APPLICATION BIT STRING (no context tag 0)
    if (!writer.TryWriteBitString(destination.ValidDays)) return false;

    // 2. fromTime — Write as raw APPLICATION Time (no context tag 1)
    if (!writer.TryWriteTime(destination.FromTime)) return false;

    // 3. toTime — Write as raw APPLICATION Time (no context tag 2)
    if (!writer.TryWriteTime(destination.ToTime)) return false;

    // 4. recipient — CHOICE. The [0] or [1] tag IS the field itself.
    // REMOVED the outer context tag 3 wrapper completely to match decoder.
    if (destination.Recipient.Choice == BacnetRecipientChoice.Device)
    {
        // Writes context tag [0] directly followed by Object ID data
        if (!writer.TryWriteContextObjectId(0, destination.Recipient.Device)) return false;
    }
    else
    {
        // Writes opening context tag [1], addresses inside, and closing tag [1]
        if (!writer.TryWriteOpeningTag(1)) return false;
        if (!BacnetAddressCodec.TryEncode(ref writer, destination.Recipient.Address)) return false;
        if (!writer.TryWriteClosingTag(1)) return false;
    }

    // 5. processIdentifier — Write as raw APPLICATION Unsigned (no context tag 4)
    if (!writer.TryWriteUnsigned(destination.ProcessIdentifier)) return false;

    // 6. issueConfirmedNotifications — Write as raw APPLICATION BOOLEAN (no context tag 5)
    if (!writer.TryWriteBoolean(destination.IssueConfirmedNotifications)) return false;

    // 7. transitions — Write as raw APPLICATION BIT STRING (no context tag 6)
    if (!writer.TryWriteBitString(destination.Transitions)) return false;

    return true;
}

    public static bool TryDecode(ref BacnetReader reader, out BacnetDestination destination)
    {
        destination = default;

        // valid-days BACnetDaysOfWeek — application-tagged BIT STRING (no context wrapper)
        if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var validDaysVal)) return false;
        if (validDaysVal.RawValue is not BacnetBitString validDays) return false; // adjust to your BitString RawValue type

        // from-time Time — application-tagged
        if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var fromTimeVal)) return false;
        if (fromTimeVal.RawValue is not BacnetTime fromTime) return false;

        // to-time Time
        if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var toTimeVal)) return false;
        if (toTimeVal.RawValue is not BacnetTime toTime) return false;

        // recipient BACnetRecipient — CHOICE, self-delimiting. The [0]/[1] tag IS the field,
        // there is no separate outer wrapper tag for "recipient" itself.
        if (!reader.TryReadTag(out var choiceTag)) return false;
        BacnetRecipient recipient;
        if (choiceTag.IsContextSpecific && choiceTag.TagNumber == 0)
        {
            if (!reader.TryReadObjectId(out var deviceId)) return false;
            recipient = new BacnetRecipient(deviceId);
        }
        else if (choiceTag.IsContextSpecific && choiceTag.TagNumber == 1 && choiceTag.IsOpeningTag)
        {
            if (!BacnetAddressCodec.TryDecode(ref reader, out var address)) return false;
            if (!reader.TryReadTag(out var addressClosing) || !addressClosing.IsClosingTagOf(1)) return false;
            recipient = new BacnetRecipient(address);
        }
        else
        {
            return false;
        }

        // process-identifier Unsigned32 — application-tagged
        if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var procIdVal)) return false;
        if (procIdVal.RawValue is not uint processIdentifier) return false; // adjust to your Unsigned RawValue type

        // issue-confirmed-notifications BOOLEAN — application-tagged
        if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var issueVal)) return false;
        if (issueVal.RawValue is not bool issueConfirmed) return false;

        // transitions BACnetEventTransitionBits — application-tagged BIT STRING
        if (!BacnetValueCodec.TryReadApplicationValue(ref reader, out var transitionsVal)) return false;
        if (transitionsVal.RawValue is not BacnetBitString transitions) return false;

        destination = new BacnetDestination(
           validDays, fromTime, toTime, recipient, (uint)processIdentifier, issueConfirmed, transitions);
        return true;
    }
}
