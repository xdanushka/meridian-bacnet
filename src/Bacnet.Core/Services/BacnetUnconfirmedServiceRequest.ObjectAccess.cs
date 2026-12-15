using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetUnconfirmedServiceRequest
{
    // ==========================================================================
    // CHOICE [10] write-group
    // ==========================================================================
    public sealed class WriteGroup : BacnetUnconfirmedServiceRequest
    {
        public override BacnetUnconfirmedServiceChoice ServiceChoice => BacnetUnconfirmedServiceChoice.WriteGroup;

        /// <summary>[0] The group number to write to.</summary>
        public uint GroupNumber { get; }

        /// <summary>[1] The priority for the write (1..16).</summary>
        public BacnetPriority WritePriority { get; }

        /// <summary>[2] The list of channel values to be modified.</summary>
        public ReadOnlyMemory<BacnetGroupChannelValue> ChangeList { get; }

        /// <summary>[3] Optional inhibit-delay flag.</summary>
        public bool? InhibitDelay { get; }

        /// <summary>Initializes a write-group request.</summary>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when <paramref name="writePriority"/> is not 1..16. The field is required, so
        /// <see cref="BacnetPriority.None"/> is rejected.
        /// </exception>
        public WriteGroup(uint groupNumber, BacnetPriority writePriority, BacnetGroupChannelValue[] changeList, bool? inhibitDelay = null)
        {
            if ((byte)writePriority < 1 || (byte)writePriority > 16)
                throw new ArgumentOutOfRangeException(nameof(writePriority), "Priority must be between 1 and 16.");

            GroupNumber = groupNumber;
            WritePriority = writePriority;
            ChangeList = changeList;
            InhibitDelay = inhibitDelay;
        }
    }
}
