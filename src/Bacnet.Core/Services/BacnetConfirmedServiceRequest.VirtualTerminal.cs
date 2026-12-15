using System;

namespace Bacnet.Core.Services;

public abstract partial class BacnetConfirmedServiceRequest
{
    // ==========================================================================
    // CHOICE [21] vt-open
    // ==========================================================================

    public sealed class VtOpen : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.VtOpen;

        public BacnetVTClass VtClass { get; }
        public byte LocalVtSessionIdentifier { get; }

        public VtOpen(BacnetVTClass vtClass, byte localVtSessionIdentifier)
        {
            VtClass = vtClass;
            LocalVtSessionIdentifier = localVtSessionIdentifier;
        }
    }

    // ==========================================================================
    // CHOICE [22] vt-close
    // ==========================================================================

    public sealed class VtClose : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.VtClose;

        public ReadOnlyMemory<byte> ListOfRemoteVtSessionIdentifiers { get; }

        public VtClose(byte[] listOfRemoteVtSessionIdentifiers)
        {
            ListOfRemoteVtSessionIdentifiers = listOfRemoteVtSessionIdentifiers;
        }
    }

    // ==========================================================================
    // CHOICE [23] vt-data
    // ==========================================================================

    public sealed class VtData : BacnetConfirmedServiceRequest
    {
        public override BacnetConfirmedServiceChoice ServiceChoice => BacnetConfirmedServiceChoice.VtData;

        public byte VtSessionIdentifier { get; }
        public ReadOnlyMemory<byte> VtNewData { get; }
        public byte VtDataFlag { get; }

        public VtData(byte vtSessionIdentifier, ReadOnlyMemory<byte> vtNewData, byte vtDataFlag)
        {
            if (vtDataFlag > 1) 
                throw new ArgumentException("VtDataFlag must be 0 or 1.", nameof(vtDataFlag));

            VtSessionIdentifier = vtSessionIdentifier;
            VtNewData = vtNewData;
            VtDataFlag = vtDataFlag;
        }
    }
}
