using System;

namespace Bacnet.Core;

/// <summary>
/// The class category of a BACnet application-layer error.
/// Defined in ASHRAE 135 Clause 18.
/// </summary>
/// <remarks>
/// Enumerated values 0-63 are reserved for ASHRAE. Values 64-65535 may be used by vendors.
/// </remarks>
public enum BacnetErrorClass : ushort
{
    /// <summary>Errors related to device-level operations.</summary>
    Device = 0,

    /// <summary>Errors related to object-level operations.</summary>
    Object = 1,

    /// <summary>Errors related to property-level operations.</summary>
    Property = 2,

    /// <summary>Errors caused by resource limitations.</summary>
    Resources = 3,

    /// <summary>Errors related to security constraints.</summary>
    Security = 4,

    /// <summary>Errors related to BACnet service invocation.</summary>
    Services = 5,

    /// <summary>Errors related to Virtual Terminal (VT) sessions.</summary>
    VirtualTerminal = 6,

    /// <summary>Errors related to network communications.</summary>
    Communication = 7
}
