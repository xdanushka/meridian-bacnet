namespace Bacnet.Client;

/// <summary>
/// Configuration for the BACnet Driver's capabilities and transaction limits.
/// All values strictly follow ASHRAE 135 standards.
/// </summary>
public record BacnetDriverConfig
{
    /// <summary>
    /// Max APDU Length Accepted (0:50, 1:128, 2:206, 3:480, 4:1024, 5:1476).
    /// Default: 1476 (Standard Ethernet).
    /// </summary>
    public byte MaxApduChoice { get; set; } = 5;

    /// <summary>
    /// Whether the driver supports receiving segmented responses.
    /// </summary>
    public bool SegmentationSupported { get; set; } = true;

    /// <summary>
    /// Maximum segments accepted (0:Unspecified, 1:2, 2:4, 3:8, 4:16, 5:32, 6:64, 7:>64).
    /// Default: 64 segments.
    /// </summary>
    public byte MaxSegmentsChoice { get; set; } = 6;

    /// <summary>
    /// Total transaction timeout in milliseconds.
    /// Default: 3000ms (3 seconds).
    /// </summary>
    public int TimeoutMs { get; set; } = 3000;

    /// <summary>
    /// Converts the MaxApduChoice to actual byte length.
    /// </summary>
    public int GetMaxApduLength() => MaxApduChoice switch
    {
        0 => 50,
        1 => 128,
        2 => 206,
        3 => 480,
        4 => 1024,
        5 => 1476,
        _ => 1476
    };

    /// <summary>
    /// Converts the MaxSegmentsChoice to an actual numeric limit.
    /// </summary>
    public int GetMaxSegments() => MaxSegmentsChoice switch
    {
        0 => 127, // Unspecified
        1 => 2,
        2 => 4,
        3 => 8,
        4 => 16,
        5 => 32,
        6 => 64,
        7 => 127,
        _ => 127
    };
}
