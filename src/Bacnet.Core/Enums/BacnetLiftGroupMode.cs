namespace Bacnet.Core;


/// <summary>Defines the mode of a group of lift cars (dispatching logic).</summary>
public enum BacnetLiftGroupMode : ushort
{
    Unknown = 0,
    Normal = 1,
    DownPeak = 2,
    TwoWay = 3,
    FourWay = 4,
    EmergencyPower = 5,
    UpPeak = 6
}

