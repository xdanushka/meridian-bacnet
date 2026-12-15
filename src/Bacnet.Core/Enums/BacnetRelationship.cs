namespace Bacnet.Core;


/// <summary>
/// Defines functional and physical relationships between BACnet objects/equipment.
/// Used primarily in Structured View and Relationship objects.
/// </summary>
public enum BacnetRelationship : ushort
{
    Unknown = 0,
    Default = 1,
    Contains = 2,
    ContainedBy = 3,
    Uses = 4,
    UsedBy = 5,
    Commands = 6,
    CommandedBy = 7,
    Adjusts = 8,
    AdjustedBy = 9,
    Ingress = 10,
    Egress = 11,
    SuppliesAir = 12,
    ReceivesAir = 13,
    SuppliesHotAir = 14,
    ReceivesHotAir = 15,
    SuppliesCoolAir = 16,
    ReceivesCoolAir = 17,
    SuppliesPower = 18,
    ReceivesPower = 19,
    SuppliesGas = 20,
    ReceivesGas = 21,
    SuppliesWater = 22,
    ReceivesWater = 23,
    SuppliesHotWater = 24,
    ReceivesHotWater = 25,
    SuppliesCoolWater = 26,
    ReceivesCoolWater = 27,
    SuppliesSteam = 28,
    ReceivesSteam = 29
}

