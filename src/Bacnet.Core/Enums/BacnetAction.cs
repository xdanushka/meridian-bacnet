namespace Bacnet.Core;


/// <summary>
/// Defines the relationship between the control output and the control error.
/// Based on ASHRAE Standard 135-2020.
/// </summary>
public enum BacnetAction : ushort
{
    /// <summary>
    /// Direct action: An increase in the controlled variable results in an 
    /// increase in the output (e.g., Cooling).
    /// </summary>
    Direct = 0,

    /// <summary>
    /// Reverse action: An increase in the controlled variable results in a 
    /// decrease in the output (e.g., Heating).
    /// </summary>
    Reverse = 1
}

