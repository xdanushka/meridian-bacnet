namespace Bacnet.Core;


/// <summary>
/// Defines the type of entity associated with an access credential.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetAccessUserType : ushort
{
    /// <summary>The user is an asset (e.g., equipment or a vehicle).</summary>
    Asset = 0,

    /// <summary>The user represents a group of individuals or assets.</summary>
    Group = 1,

    /// <summary>The user is an individual person.</summary>
    Person = 2
}

