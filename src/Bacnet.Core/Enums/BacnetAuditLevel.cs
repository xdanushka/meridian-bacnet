namespace Bacnet.Core;


/// <summary>
/// Defines the level of auditing or logging for changes made to the system.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-127 are reserved for definition by ASHRAE.
/// Enumerated values 128-255 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetAuditLevel : byte
{
    /// <summary>No auditing is performed.</summary>
    None = 0,

    /// <summary>All events and changes are audited.</summary>
    AuditAll = 1,

    /// <summary>Only configuration changes are audited.</summary>
    AuditConfig = 2,

    /// <summary>The default auditing level defined by the device is used.</summary>
    Default = 3
}

