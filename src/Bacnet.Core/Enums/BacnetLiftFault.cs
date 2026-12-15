namespace Bacnet.Core;


/// <summary>Defines specific fault conditions for lift systems.</summary>
public enum BacnetLiftFault : ushort
{
    ControllerFault = 0,
    DriveAndMotorFault = 1,
    GovernorAndSafetyGearFault = 2,
    LiftShaftDeviceFault = 3,
    PowerSupplyFault = 4,
    SafetyInterlockFault = 5,
    DoorClosingFault = 6,
    DoorOpeningFault = 7,
    CarStoppedOutsideLandingZone = 8,
    CallButtonStuck = 9,
    StartFailure = 10,
    ControllerSupplyFault = 11,
    SelfTestFailure = 12,
    RuntimeLimitExceeded = 13,
    PositionLost = 14,
    DriveTemperatureExceeded = 15,
    LoadMeasurementFault = 16
}

