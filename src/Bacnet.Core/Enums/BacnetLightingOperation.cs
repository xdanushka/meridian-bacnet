namespace Bacnet.Core;


/// <summary>Specific operation to be performed by a lighting command.</summary>
public enum BacnetLightingOperation : ushort
{
    None = 0,
    FadeTo = 1,
    RampTo = 2,
    StepUp = 3,
    StepDown = 4,
    StepOn = 5,
    StepOff = 6,
    Warn = 7,
    WarnOff = 8,
    WarnRelinquish = 9,
    Stop = 10,
    RestoreOn = 11,
    DefaultOn = 12,
    ToggleRestore = 13,
    ToggleDefault = 14
}

