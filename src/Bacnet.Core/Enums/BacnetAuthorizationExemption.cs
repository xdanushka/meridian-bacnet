namespace Bacnet.Core;


/// <summary>
/// Defines specific access control checks that may be exempted for a credential.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-255 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetAuthorizationExemption : byte
{
    /// <summary>Exempt from passback (anti-passback) rules.</summary>
    Passback = 0,

    /// <summary>Exempt from occupancy limit checks (e.g., can enter even if zone is full).</summary>
    OccupancyCheck = 1,

    /// <summary>Exempt from standard access rights verification.</summary>
    AccessRights = 2,

    /// <summary>Exempt from lockout conditions.</summary>
    Lockout = 3,

    /// <summary>Exempt from "deny" policies or schedules.</summary>
    Deny = 4,

    /// <summary>Exempt from secondary verification requirements (e.g., biometric or remote approval).</summary>
    Verification = 5,

    /// <summary>Exempt from authorization delays; access is processed immediately.</summary>
    AuthorizationDelay = 6
}

