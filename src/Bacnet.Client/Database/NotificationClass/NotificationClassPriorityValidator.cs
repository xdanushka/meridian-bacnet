using System;
using Bacnet.Client.Exceptions;
using Bacnet.Core;

namespace Bacnet.Client.Database.NotificationClass;

internal static class NotificationClassPriorityValidator
{
    public const uint MaxPriority = 255;

    public static void ValidateElement(uint priority)
    {
        if (priority > MaxPriority)
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.ValueOutOfRange,
                $"Priority must be in the range 0-{MaxPriority}.");
        }
    }

    public static void ValidateArray(uint[]? priorities)
    {
        if (priorities == null || priorities.Length != 3)
        {
            throw new BacnetPropertyWriteException(
                BacnetErrorClass.Property,
                BacnetErrorCode.InvalidArrayIndex,
                "Priority array must contain exactly 3 elements.");
        }

        foreach (var priority in priorities)
            ValidateElement(priority);
    }
}
