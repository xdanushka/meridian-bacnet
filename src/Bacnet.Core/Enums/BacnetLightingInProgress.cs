namespace Bacnet.Core;

// --- Lighting Types ---

/// <summary>Current status of a lighting transition.</summary>
public enum BacnetLightingInProgress : ushort
{
    Idle = 0,
    FadeActive = 1,
    RampActive = 2,
    NotControlled = 3,
    Other = 4,
    TrimActive = 5
}

