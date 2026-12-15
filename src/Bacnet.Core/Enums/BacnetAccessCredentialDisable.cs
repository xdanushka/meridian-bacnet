namespace Bacnet.Core;


/// <summary>
/// Defines whether an access credential should be disabled and for what reason.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetAccessCredentialDisable : ushort
{
    /// <summary>Do not disable (none).</summary>
    None = 0,
    
    /// <summary>Disable for an unspecified reason.</summary>
    Disable = 1,
    
    /// <summary>Disable manually.</summary>
    DisableManual = 2,
    
    /// <summary>Disable due to lockout condition.</summary>
    DisableLockout = 3
}

