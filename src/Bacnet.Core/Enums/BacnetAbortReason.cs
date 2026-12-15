namespace Bacnet.Core;

/// <summary>
/// Reason codes for a BACnet Abort PDU.
/// Defined in ASHRAE 135-2020 as BACnetAbortReason.
/// </summary>
public enum BacnetAbortReason : byte
{
    /// <summary>0 – other</summary>
    Other = 0,
    /// <summary>1 – buffer-overflow</summary>
    BufferOverflow = 1,
    /// <summary>2 – invalid-apdu-in-this-state</summary>
    InvalidApduInThisState = 2,
    /// <summary>3 – preempted-by-higher-priority-task</summary>
    PreemptedByHigherPriorityTask = 3,
    /// <summary>4 – segmentation-not-supported</summary>
    SegmentationNotSupported = 4,
    /// <summary>5 – security-error</summary>
    SecurityError = 5,
    /// <summary>6 – insufficient-security</summary>
    InsufficientSecurity = 6,
    /// <summary>7 – window-size-out-of-range</summary>
    WindowSizeOutOfRange = 7,
    /// <summary>8 – application-exceeded-reply-time</summary>
    ApplicationExceededReplyTime = 8,
    /// <summary>9 – out-of-resources</summary>
    OutOfResources = 9,
    /// <summary>10 – tsm-timeout</summary>
    TsmTimeout = 10,
    /// <summary>11 – apdu-too-long</summary>
    ApduTooLong = 11,
}