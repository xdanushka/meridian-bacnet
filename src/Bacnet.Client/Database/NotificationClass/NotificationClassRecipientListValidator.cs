using System;
using System.Linq;
using Bacnet.Client.Exceptions;
using Bacnet.Core;

namespace Bacnet.Client.Database.NotificationClass;

internal static class NotificationClassRecipientListValidator
{
    public static void ValidateWrite(
        BacnetDestination[] destinations,
        NotificationClassRecipientListMode mode,
        BacnetObjectId localDeviceId,
        bool hasLocalNotificationForwarder)
    {
        if (destinations == null || destinations.Length == 0)
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.ValueOutOfRange,
                "Recipient_List must contain at least one destination.");
        }

        foreach (var destination in destinations)
            ValidateDestinationStructure(destination);

        switch (mode)
        {
            case NotificationClassRecipientListMode.WritableUnrestricted:
                return;

            case NotificationClassRecipientListMode.WritableAlwaysSendOnly:
                foreach (var destination in destinations)
                    ValidateAlwaysSendOnlyFields(destination);
                return;

            case NotificationClassRecipientListMode.ReadOnlyWithForwarders:
                if (!hasLocalNotificationForwarder)
                {
                    throw new BacnetPropertyWriteException(
                        BacnetErrorClass.Property,
                        BacnetErrorCode.WriteAccessDenied,
                        "Recipient_List is read-only unless local Notification Forwarder objects are present.");
                }

                foreach (var destination in destinations)
                {
                    if (!RefersToLocalDevice(destination, localDeviceId))
                    {
                        throw new BacnetPropertyWriteException(
                            BacnetErrorClass.Property,
                            BacnetErrorCode.WriteAccessDenied,
                            "Read-only Recipient_List entries must refer to the local device.");
                    }
                }
                return;

            case NotificationClassRecipientListMode.ReadOnlyDefaultBroadcast:
                if (destinations.Length != 1 ||
                    !destinations[0].Equals(NotificationClassConstants.CreateMandatedDefaultBroadcastEntry()))
                {
                    throw new BacnetPropertyWriteException(
                        BacnetErrorClass.Property,
                        BacnetErrorCode.WriteAccessDenied,
                        "Read-only Recipient_List must contain exactly the mandated local-broadcast default entry.");
                }
                return;

            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, null);
        }
    }

    public static bool HasStructuralFault(BacnetDestination[]? destinations)
    {
        if (destinations == null || destinations.Length == 0)
            return true;

        return destinations.Any(d =>
            HasMidnightSpan(d) ||
            HasBroadcastWithConfirmed(d) ||
            !HasValidTransitionBits(d));
    }

    private static void ValidateDestinationStructure(BacnetDestination destination)
    {
        if (HasMidnightSpan(destination))
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.ValueOutOfRange,
                "A single BACnetDestination cannot span midnight; use two entries instead.");
        }

        if (HasBroadcastWithConfirmed(destination))
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.ValueOutOfRange,
                "Issue Confirmed Notifications cannot be TRUE for broadcast or multicast recipients.");
        }

        if (!HasValidTransitionBits(destination))
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.ValueOutOfRange,
                "Transitions must contain exactly three bits.");
        }
    }

    private static void ValidateAlwaysSendOnlyFields(BacnetDestination destination)
    {
        if (!destination.ValidDays.Equals(NotificationClassConstants.AllValidDays))
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.ValueOutOfRange,
                "Restricted Recipient_List writes require all valid days.");
        }

        if (!destination.FromTime.Equals(NotificationClassConstants.FullDayFrom) ||
            !destination.ToTime.Equals(NotificationClassConstants.FullDayTo))
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.ValueOutOfRange,
                "Restricted Recipient_List writes require the full-day time window.");
        }

        if (!destination.Transitions.Equals(NotificationClassConstants.AllTransitions))
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.ValueOutOfRange,
                "Restricted Recipient_List writes require all transitions enabled.");
        }
    }

    private static bool HasMidnightSpan(BacnetDestination destination)
    {
        if (destination.FromTime.Hour == 255 || destination.ToTime.Hour == 255)
            return false;

        return CompareTime(destination.FromTime, destination.ToTime) > 0;
    }

    private static bool HasBroadcastWithConfirmed(BacnetDestination destination)
    {
        if (!destination.IssueConfirmedNotifications)
            return false;

        if (destination.Recipient.Choice != BacnetRecipientChoice.Address)
            return false;

        return destination.Recipient.Address.IsMacBroadcast;
    }

    private static bool HasValidTransitionBits(BacnetDestination destination) =>
        destination.Transitions.BitCount == 3;

    private static bool RefersToLocalDevice(BacnetDestination destination, BacnetObjectId localDeviceId)
    {
        if (destination.Recipient.Choice == BacnetRecipientChoice.Device)
            return destination.Recipient.Device == localDeviceId;

        return false;
    }

    private static int CompareTime(BacnetTime a, BacnetTime b)
    {
        if (a.Hour != b.Hour) return a.Hour.CompareTo(b.Hour);
        if (a.Minute != b.Minute) return a.Minute.CompareTo(b.Minute);
        if (a.Second != b.Second) return a.Second.CompareTo(b.Second);
        return a.Hundredths.CompareTo(b.Hundredths);
    }
}
