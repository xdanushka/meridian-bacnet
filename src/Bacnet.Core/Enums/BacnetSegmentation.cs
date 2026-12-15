namespace Bacnet.Core;


/// <summary>Indicates the segmentation capabilities of a device.</summary>
public enum BacnetSegmentation : byte
{
    SegmentedBoth = 0,
    SegmentedTransmit = 1,
    SegmentedReceive = 2,
    NoSegmentation = 3
}

