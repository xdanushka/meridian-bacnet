namespace Bacnet.Core;


/// <summary>
/// Defines the role or level of a node within a building's functional or physical hierarchy.
/// Typically used in the Structured View object.
/// </summary>
public enum BacnetNodeType : ushort
{
    Unknown = 0,
    System = 1,
    Network = 2,
    Device = 3,
    Organizational = 4,
    Area = 5,
    Equipment = 6,
    Point = 7,
    Collection = 8,
    Property = 9,
    Functional = 10,
    Other = 11,
    Subsystem = 12,
    Building = 13,
    Floor = 14,
    Section = 15,
    Module = 16,
    Tree = 17,
    Member = 18,
    Protocol = 19,
    Room = 20,
    Zone = 21
}

