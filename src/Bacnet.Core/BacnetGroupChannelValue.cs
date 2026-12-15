using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a value for a specific channel within a group.
/// Defined in ASHRAE 135-2020 as BACnetGroupChannelValue.
/// </summary>
public readonly struct BacnetGroupChannelValue
{
    /// <summary>[0] The channel identifier.</summary>
    public uint Channel { get; }

    /// <summary>[1] Optional overriding priority (1..16).</summary>
    public BacnetPriority? OverridingPriority { get; }

    /// <summary>[2] The value to be written to the channel.</summary>
    public BacnetValue Value { get; }

    public BacnetGroupChannelValue(uint channel, BacnetValue value, BacnetPriority? overridingPriority = null)
    {
        if (overridingPriority.HasValue && overridingPriority.Value != BacnetPriority.None && ((byte)overridingPriority.Value < 1 || (byte)overridingPriority.Value > 16))
            throw new ArgumentOutOfRangeException(nameof(overridingPriority), "Priority must be between 1 and 16.");

        Channel = channel;
        Value = value;
        OverridingPriority = overridingPriority;
    }
}
