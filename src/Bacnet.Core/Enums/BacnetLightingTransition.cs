namespace Bacnet.Core;


/// <summary>The transition style for lighting changes.</summary>
public enum BacnetLightingTransition : byte
{
    None = 0,
    Fade = 1,
    Ramp = 2
}

