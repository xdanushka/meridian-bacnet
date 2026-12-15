using System;

namespace Bacnet.Core.Services;

/// <summary>
/// Abstract base for all unconfirmed service requests.
/// Defined in ASHRAE 135-2020 as BACnet-Unconfirmed-Service-Request (CHOICE).
/// </summary>
public abstract partial class BacnetUnconfirmedServiceRequest
{
    /// <summary>Identifies the unconfirmed service choice.</summary>
    public abstract BacnetUnconfirmedServiceChoice ServiceChoice { get; }

    // Prevent external subclassing
    private BacnetUnconfirmedServiceRequest() { }
}
