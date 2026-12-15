using System;

namespace Bacnet.Core;

/// <summary>
/// Status choice for DeviceCommunicationControl requests.
/// </summary>
public enum BacnetEnableDisableChoice : byte
{
    Enable = 0,
    Disable = 1,
    DisableInitiation = 2
}

/// <summary>
/// Device sequence state for ReinitializeDevice requests.
/// </summary>
public enum BacnetReinitializedState : byte
{
    Coldstart = 0,
    Warmstart = 1,
    StartBackup = 2,
    EndBackup = 3,
    StartRestore = 4,
    EndRestore = 5,
    AbortRestore = 6,
    ActivateChanges = 7
}

/// <summary>
/// Indicates the priority of a text message.
/// </summary>
public enum BacnetMessagePriority : byte
{
    Normal = 0,
    Urgent = 1
}
