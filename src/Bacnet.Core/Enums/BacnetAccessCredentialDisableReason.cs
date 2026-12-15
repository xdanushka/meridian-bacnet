namespace Bacnet.Core;


/// <summary>
/// Defines the reasons an access credential might be disabled.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetAccessCredentialDisableReason : ushort
{
    /// <summary>Disabled.</summary>
    Disabled = 0,
    
    /// <summary>Disabled, needs provisioning.</summary>
    DisabledNeedsProvisioning = 1,
    
    /// <summary>Disabled, unassigned.</summary>
    DisabledUnassigned = 2,
    
    /// <summary>Disabled, not yet active.</summary>
    DisabledNotYetActive = 3,
    
    /// <summary>Disabled, expired.</summary>
    DisabledExpired = 4,
    
    /// <summary>Disabled, lockout.</summary>
    DisabledLockout = 5,
    
    /// <summary>Disabled, max days reached.</summary>
    DisabledMaxDays = 6,
    
    /// <summary>Disabled, max uses reached.</summary>
    DisabledMaxUses = 7,
    
    /// <summary>Disabled due to inactivity.</summary>
    DisabledInactivity = 8,
    
    /// <summary>Disabled manually.</summary>
    DisabledManual = 9
}

