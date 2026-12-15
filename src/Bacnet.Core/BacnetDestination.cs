using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a destination for events/notifications, consisting of valid days/times, recipient, and process ID.
/// Defined in ASHRAE 135-2020 as BACnetDestination.
/// </summary>
public readonly struct BacnetDestination : IEquatable<BacnetDestination>
{
    /// <summary>
    /// Bit string of 7 bits representing valid days of the week (Mon to Sun).
    /// </summary>
    public BacnetBitString ValidDays { get; }

    /// <summary>
    /// Start time for valid notifications.
    /// </summary>
    public BacnetTime FromTime { get; }

    /// <summary>
    /// End time for valid notifications.
    /// </summary>
    public BacnetTime ToTime { get; }

    /// <summary>
    /// Recipient target (Device Object ID or Address).
    /// </summary>
    public BacnetRecipient Recipient { get; }

    /// <summary>
    /// Process identifier on the recipient device.
    /// </summary>
    public uint ProcessIdentifier { get; }

    /// <summary>
    /// Indicates if confirmed notifications should be sent.
    /// </summary>
    public bool IssueConfirmedNotifications { get; }

    /// <summary>
    /// Bit string of 3 bits representing the event transitions that require notifications (To-OffNormal, To-Fault, To-Normal).
    /// </summary>
    public BacnetBitString Transitions { get; }

    public BacnetDestination(
        BacnetBitString validDays,
        BacnetTime fromTime,
        BacnetTime toTime,
        BacnetRecipient recipient,
        uint processIdentifier,
        bool issueConfirmedNotifications,
        BacnetBitString transitions)
    {
        ValidDays = validDays;
        FromTime = fromTime;
        ToTime = toTime;
        Recipient = recipient;
        ProcessIdentifier = processIdentifier;
        IssueConfirmedNotifications = issueConfirmedNotifications;
        Transitions = transitions;
    }

    public bool Equals(BacnetDestination other)
    {
        return ValidDays.Equals(other.ValidDays) &&
               FromTime.Equals(other.FromTime) &&
               ToTime.Equals(other.ToTime) &&
               Recipient.Equals(other.Recipient) &&
               ProcessIdentifier == other.ProcessIdentifier &&
               IssueConfirmedNotifications == other.IssueConfirmedNotifications &&
               Transitions.Equals(other.Transitions);
    }

    public override bool Equals(object? obj) => obj is BacnetDestination other && Equals(other);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(ValidDays);
        hash.Add(FromTime);
        hash.Add(ToTime);
        hash.Add(Recipient);
        hash.Add(ProcessIdentifier);
        hash.Add(IssueConfirmedNotifications);
        hash.Add(Transitions);
        return hash.ToHashCode();
    }

    public override string ToString()
    {
        return $"Days={ValidDays}, Time={FromTime}-{ToTime}, Recipient={Recipient}, Process={ProcessIdentifier}, Confirmed={IssueConfirmedNotifications}, Transitions={Transitions}";
    }

    public static bool operator ==(BacnetDestination left, BacnetDestination right) => left.Equals(right);
    public static bool operator !=(BacnetDestination left, BacnetDestination right) => !left.Equals(right);
}
