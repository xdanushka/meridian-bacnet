using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetConfirmedServiceAck
{
    // ==========================================================================
    // CHOICE [21] vt-open
    // ==========================================================================

    public sealed class VtOpen : BacnetConfirmedServiceAck
    {
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.VtOpen;

        public byte RemoteVtSessionIdentifier { get; }

        public VtOpen(byte remoteVtSessionIdentifier)
        {
            RemoteVtSessionIdentifier = remoteVtSessionIdentifier;
        }
    }

    // ==========================================================================
    // CHOICE [23] vt-data
    // ==========================================================================

    public sealed class VtData : BacnetConfirmedServiceAck
    {
        public override BacnetConfirmedServiceChoice ServiceAckChoice => BacnetConfirmedServiceChoice.VtData;

        public bool AllNewDataAccepted { get; }
        
        /// <summary>Present only if AllNewDataAccepted is FALSE.</summary>
        public uint? AcceptedOctetCount { get; }

        public VtData(bool allNewDataAccepted, uint? acceptedOctetCount = null)
        {
            if (!allNewDataAccepted && !acceptedOctetCount.HasValue)
            {
                throw new ArgumentException("AcceptedOctetCount MUST be provided if AllNewDataAccepted is FALSE.");
            }

            if (allNewDataAccepted && acceptedOctetCount.HasValue)
            {
                throw new ArgumentException("AcceptedOctetCount MUST NOT be provided if AllNewDataAccepted is TRUE.");
            }

            AllNewDataAccepted = allNewDataAccepted;
            AcceptedOctetCount = acceptedOctetCount;
        }
    }
}
