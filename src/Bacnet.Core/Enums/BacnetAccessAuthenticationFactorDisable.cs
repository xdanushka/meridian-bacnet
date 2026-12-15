namespace Bacnet.Core;


/// <summary>
/// Defines the reasons an access authentication factor might be disabled.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetAccessAuthenticationFactorDisable : ushort
{
    /// <summary>Not disabled (none).</summary>
    None = 0,
    
    /// <summary>Disabled.</summary>
    Disabled = 1,
    
    /// <summary>Disabled because it was lost.</summary>
    DisabledLost = 2,
    
    /// <summary>Disabled because it was stolen.</summary>
    DisabledStolen = 3,
    
    /// <summary>Disabled because it was damaged.</summary>
    DisabledDamaged = 4,
    
    /// <summary>Disabled because it was destroyed.</summary>
    DisabledDestroyed = 5
}

