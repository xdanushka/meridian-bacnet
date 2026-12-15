namespace Bacnet.Core;


/// <summary>
/// Defines events related to access control attempts and state changes.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-511 are reserved for definition by ASHRAE.
/// Enumerated values 512-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetAccessEvent : ushort
{
    /// <summary>No event.</summary>
    None = 0,

    /// <summary>Access has been granted.</summary>
    Granted = 1,

    /// <summary>A muster event has occurred.</summary>
    Muster = 2,

    /// <summary>A passback violation has been detected.</summary>
    PassbackDetected = 3,

    /// <summary>Access attempted under duress.</summary>
    Duress = 4,

    /// <summary>A trace event for a specific credential.</summary>
    Trace = 5,

    /// <summary>Lockout due to maximum failed attempts reached.</summary>
    LockoutMaxAttempts = 6,

    /// <summary>Lockout for other reasons.</summary>
    LockoutOther = 7,

    /// <summary>Lockout has been relinquished.</summary>
    LockoutRelinquished = 8,

    /// <summary>Access point is locked by a higher priority process.</summary>
    LockedByHigherPriority = 9,

    /// <summary>The access entity is out of service.</summary>
    OutOfService = 10,

    /// <summary>Out of service state has been relinquished.</summary>
    OutOfServiceRelinquished = 11,

    /// <summary>Access granted with accompaniment by another person.</summary>
    AccompanimentBy = 12,

    /// <summary>An authentication factor has been read.</summary>
    AuthenticationFactorRead = 13,

    /// <summary>Authorization is delayed.</summary>
    AuthorizationDelayed = 14,

    /// <summary>Secondary verification is required.</summary>
    VerificationRequired = 15,

    /// <summary>No entry was detected after access was granted.</summary>
    NoEntryAfterGranted = 16,

    // --- Denied Events (Values 128-511) ---

    /// <summary>Access denied: Deny all policy in effect.</summary>
    DeniedDenyAll = 128,

    /// <summary>Access denied: Unknown credential.</summary>
    DeniedUnknownCredential = 129,

    /// <summary>Access denied: Authentication server or service unavailable.</summary>
    DeniedAuthenticationUnavailable = 130,

    /// <summary>Access denied: Authentication factor read timed out.</summary>
    DeniedAuthenticationFactorTimeout = 131,

    /// <summary>Access denied: Incorrect authentication factor (e.g., wrong PIN).</summary>
    DeniedIncorrectAuthenticationFactor = 132,

    /// <summary>Access denied: No access rights for this zone.</summary>
    DeniedZoneNoAccessRights = 133,

    /// <summary>Access denied: No access rights for this specific point.</summary>
    DeniedPointNoAccessRights = 134,

    /// <summary>Access denied: No access rights for this user/credential.</summary>
    DeniedNoAccessRights = 135,

    /// <summary>Access denied: Outside of permitted time range.</summary>
    DeniedOutOfTimeRange = 136,

    /// <summary>Access denied: Current threat level prevents access.</summary>
    DeniedThreatLevel = 137,

    /// <summary>Access denied: Passback violation.</summary>
    DeniedPassback = 138,

    /// <summary>Access denied: Unexpected location usage.</summary>
    DeniedUnexpectedLocationUsage = 139,

    /// <summary>Access denied: Maximum attempts exceeded.</summary>
    DeniedMaxAttempts = 140,

    /// <summary>Access denied: Lower occupancy limit reached.</summary>
    DeniedLowerOccupancyLimit = 141,

    /// <summary>Access denied: Upper occupancy limit reached.</summary>
    DeniedUpperOccupancyLimit = 142,

    /// <summary>Access denied: Authentication factor is marked as lost.</summary>
    DeniedAuthenticationFactorLost = 143,

    /// <summary>Access denied: Authentication factor is marked as stolen.</summary>
    DeniedAuthenticationFactorStolen = 144,

    /// <summary>Access denied: Authentication factor is damaged.</summary>
    DeniedAuthenticationFactorDamaged = 145,

    /// <summary>Access denied: Authentication factor is destroyed.</summary>
    DeniedAuthenticationFactorDestroyed = 146,

    /// <summary>Access denied: Authentication factor is disabled.</summary>
    DeniedAuthenticationFactorDisabled = 147,

    /// <summary>Access denied: Error reading authentication factor.</summary>
    DeniedAuthenticationFactorError = 148,

    /// <summary>Access denied: Credential is unassigned.</summary>
    DeniedCredentialUnassigned = 149,

    /// <summary>Access denied: Credential not provisioned in the system.</summary>
    DeniedCredentialNotProvisioned = 150,

    /// <summary>Access denied: Credential is not yet active.</summary>
    DeniedCredentialNotYetActive = 151,

    /// <summary>Access denied: Credential has expired.</summary>
    DeniedCredentialExpired = 152,

    /// <summary>Access denied: Credential manually disabled.</summary>
    DeniedCredentialManualDisable = 153,

    /// <summary>Access denied: Credential is in lockout state.</summary>
    DeniedCredentialLockout = 154,

    /// <summary>Access denied: Maximum days for credential exceeded.</summary>
    DeniedCredentialMaxDays = 155,

    /// <summary>Access denied: Maximum uses for credential exceeded.</summary>
    DeniedCredentialMaxUses = 156,

    /// <summary>Access denied: Disabled due to inactivity.</summary>
    DeniedCredentialInactivity = 157,

    /// <summary>Access denied: Credential is disabled.</summary>
    DeniedCredentialDisabled = 158,

    /// <summary>Access denied: Required accompaniment not present.</summary>
    DeniedNoAccompaniment = 159,

    /// <summary>Access denied: Incorrect person provided accompaniment.</summary>
    DeniedIncorrectAccompaniment = 160,

    /// <summary>Access denied: Lockout state in effect.</summary>
    DeniedLockout = 161,

    /// <summary>Access denied: Secondary verification failed.</summary>
    DeniedVerificationFailed = 162,

    /// <summary>Access denied: Secondary verification timed out.</summary>
    DeniedVerificationTimeout = 163,

    /// <summary>Access denied: Other reasons.</summary>
    DeniedOther = 164
}


