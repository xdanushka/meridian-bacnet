namespace Bacnet.Core;


/// <summary>Defines the level of the protocol stack where an entity resides.</summary>
public enum BacnetProtocolLevel : byte
{
    Physical = 0,
    Protocol = 1,
    BacnetApplication = 2,
    NonBacnetApplication = 3
}

