namespace Bacnet.Core;


/// <summary>The silenced status of audible or visible indicators.</summary>
public enum BacnetSilencedState : ushort
{
    Unsilenced = 0,
    AudibleSilenced = 1,
    VisibleSilenced = 2,
    AllSilenced = 3
}

