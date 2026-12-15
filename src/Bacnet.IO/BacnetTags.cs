namespace Bacnet.IO;

/// Defines the classes of BACnet ASN.1 tags.
/// </summary>
public enum BacnetTagClass : byte
{
    Application = 0,
    ContextSpecific = 1
}

/// <summary>
/// Defines special tag lengths used in context tags for opening and closing tags.
/// </summary>
public enum BacnetTagLengthConstants : byte
{
    /// <summary>Opening tag (value 6)</summary>
    OpeningTag = 6,
    
    /// <summary>Closing tag (value 7)</summary>
    ClosingTag = 7
}
