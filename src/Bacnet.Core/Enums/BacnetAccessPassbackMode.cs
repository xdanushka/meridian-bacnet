namespace Bacnet.Core;


/// <summary>
/// Defines the operational mode for passback control.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetAccessPassbackMode : ushort
{
    /// <summary>Passback control is disabled.</summary>
    PassbackOff = 0,

    /// <summary>
    /// Hard passback: Access is denied if a passback violation is detected.
    /// </summary>
    HardPassback = 1,

    /// <summary>
    /// Soft passback: Access is granted, but the violation is logged and/or 
    /// triggers an alarm.
    /// </summary>
    SoftPassback = 2
}

