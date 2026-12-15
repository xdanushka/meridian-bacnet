namespace Bacnet.Core;


/// <summary>
/// Indicates the reliability or source of a network number.
/// </summary>
public enum BacnetNetworkNumberQuality : byte
{
    /// <summary>The network number source or quality is unknown.</summary>
    Unknown = 0,

    /// <summary>The network number was learned dynamically from the network.</summary>
    Learned = 1,

    /// <summary>The learned network number matches a configured value.</summary>
    LearnedConfigured = 2,

    /// <summary>The network number was manually configured.</summary>
    Configured = 3
}

