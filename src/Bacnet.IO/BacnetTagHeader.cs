namespace Bacnet.IO;

/// <summary>
/// Represents the header of a parsed BACnet ASN.1 tag.
/// Includes the Tag Number, Tag Class, and Length/Value/Type field.
/// </summary>
public readonly struct BacnetTagHeader
{
    public byte TagNumber { get; }
    public BacnetTagClass Class { get; }
    public uint LengthValueType { get; }

    public bool IsContextSpecific => Class == BacnetTagClass.ContextSpecific;
    public bool IsApplication => Class == BacnetTagClass.Application;

    public bool IsOpeningTag => IsContextSpecific && LengthValueType == (uint)BacnetTagLengthConstants.OpeningTag;
    public bool IsClosingTag => IsContextSpecific && LengthValueType == (uint)BacnetTagLengthConstants.ClosingTag;

    /// <summary>Checks if this tag is a closing tag with a specific context number.</summary>
    public bool IsClosingTagOf(byte contextNumber) => IsClosingTag && TagNumber == contextNumber;

    public BacnetTagHeader(byte tagNumber, BacnetTagClass tagClass, uint lengthValueType)
    {
        TagNumber = tagNumber;
        Class = tagClass;
        LengthValueType = lengthValueType;
    }
}
