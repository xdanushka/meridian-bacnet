using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetConfirmedServiceAck
{
    // ==========================================================================
    // CHOICE [18] confirmed-private-transfer
    // ==========================================================================

    public sealed class ConfirmedPrivateTransfer : BacnetConfirmedServiceAck
    {
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.ConfirmedPrivateTransfer;

        public ushort VendorId { get; }
        public uint ServiceNumber { get; }
        public ReadOnlyMemory<BacnetValue> ResultBlock { get; }

        public ConfirmedPrivateTransfer(ushort vendorId, uint serviceNumber, BacnetValue[]? resultBlock = null)
        {
            VendorId = vendorId;
            ServiceNumber = serviceNumber;
            ResultBlock = resultBlock;
        }
    }
}
