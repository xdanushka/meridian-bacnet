namespace Bacnet.Core;



/// <summary>
/// Defines the state of a binary (two-state) object.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetBinaryPV : ushort
{
    /// <summary>The object is in the inactive state (e.g., Off, Closed, Stopped).</summary>
    Inactive = 0,

    /// <summary>The object is in the active state (e.g., On, Open, Running).</summary>
    Active = 1
}

