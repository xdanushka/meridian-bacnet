namespace Bacnet.Core;


/// <summary>The current state of a Load Control object during a shed event.</summary>
public enum BacnetShedState : byte
{
    ShedInactive = 0,
    ShedRequestPending = 1,
    ShedCompliant = 2,
    ShedNonCompliant = 3
}

