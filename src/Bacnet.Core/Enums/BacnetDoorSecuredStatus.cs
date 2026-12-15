namespace Bacnet.Core;


/// <summary>
/// Defines whether the door is physically secured (locked) or unsecured.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetDoorSecuredStatus : ushort
{
    /// <summary>The door is locked and secured.</summary>
    Secured = 0,

    /// <summary>The door is unlocked or unsecured.</summary>
    Unsecured = 1,

    /// <summary>The secured status of the door cannot be determined.</summary>
    Unknown = 2
}

