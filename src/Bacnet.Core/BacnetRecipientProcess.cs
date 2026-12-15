using System;

namespace Bacnet.Core;

/// <summary>
/// Stub implementation for BACnetRecipientProcess until full network layer/addressing is implemented.
/// </summary>
public readonly struct BacnetRecipientProcess
{
    public BacnetRecipient Recipient { get; }
    public uint ProcessIdentifier { get; }
    
    public BacnetRecipientProcess(BacnetRecipient recipient, uint processIdentifier) 
    { 
        Recipient = recipient; 
        ProcessIdentifier = processIdentifier; 
    }
}
