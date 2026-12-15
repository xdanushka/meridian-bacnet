namespace Bacnet.Core;


/// <summary>
/// Indicates the status of a write operation, typically used for long-running 
/// or asynchronous configuration changes.
/// </summary>
public enum BacnetWriteStatus : byte
{
    /// <summary>No write operation is currently active.</summary>
    Idle = 0,

    /// <summary>A write operation is currently being processed.</summary>
    InProgress = 1,

    /// <summary>The last write operation completed successfully.</summary>
    Successful = 2,

    /// <summary>The last write operation failed.</summary>
    Failed = 3
}

