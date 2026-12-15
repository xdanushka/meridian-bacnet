namespace Bacnet.Core;


// --- Lift / Elevator Types ---

/// <summary>Defines the operational mode of a lift car.</summary>
public enum BacnetLiftCarMode : ushort
{
    Unknown = 0,
    Normal = 1,
    Vip = 2,
    Homing = 3,
    Parking = 4,
    AttendantControl = 5,
    FirefighterControl = 6,
    EmergencyPower = 7,
    Inspection = 8,
    CabinetRecall = 9,
    EarthquakeOperation = 10,
    FireOperation = 11,
    OutOfService = 12,
    OccupantEvacuation = 13
}

