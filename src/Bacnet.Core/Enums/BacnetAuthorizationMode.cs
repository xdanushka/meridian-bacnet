namespace Bacnet.Core;


/// <summary>
/// Defines the mode used to process an access request.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetAuthorizationMode : ushort
{
    /// <summary>Standard mode: Evaluate credentials and authorize access if valid.</summary>
    Authorize = 0,

    /// <summary>Access is granted and the access point is active.</summary>
    GrantActive = 1,

    /// <summary>All access requests are denied, regardless of credentials.</summary>
    DenyAll = 2,

    /// <summary>Secondary verification is required before access can be granted.</summary>
    VerificationRequired = 3,

    /// <summary>Authorization is intentionally delayed (e.g., for processing or manual override).</summary>
    AuthorizationDelayed = 4,

    /// <summary>No specific authorization mode is active.</summary>
    None = 5
}

