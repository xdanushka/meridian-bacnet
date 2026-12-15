namespace Bacnet.Core;



/// <summary>
/// Defines the method used by a log object to acquire data.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-63 are reserved for definition by ASHRAE.
/// Enumerated values 64-255 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetLoggingType : byte
{
    /// <summary>
    /// The log object fetches the property value at regular intervals 
    /// defined by the Log_Interval property.
    /// </summary>
    Polled = 0,

    /// <summary>
    /// The log object subscribes to Change Of Value (COV) notifications 
    /// from the referenced property.
    /// </summary>
    Cov = 1,

    /// <summary>
    /// The log object records a value only when the Trigger property 
    /// is set to TRUE.
    /// </summary>
    Triggered = 2
}
