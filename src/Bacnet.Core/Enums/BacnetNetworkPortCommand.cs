namespace Bacnet.Core;


/// <summary>
/// Commands that can be issued to a BACnet Network Port object.
/// </summary>
public enum BacnetNetworkPortCommand : byte
{
    /// <summary>No command is active (Normal state).</summary>
    Idle = 0,

    /// <summary>Discard any pending configuration changes.</summary>
    DiscardChanges = 1,

    /// <summary>Renew registration with a BBMD as a Foreign Device.</summary>
    RenewFdRegistration = 2,

    /// <summary>Force a restart of MS/TP slave node discovery.</summary>
    RestartSlaveDiscovery = 3,

    /// <summary>Request a renewal of the IP address via DHCP.</summary>
    RenewDhcp = 4,

    /// <summary>Restart Ethernet auto-negotiation for link speed/duplex.</summary>
    RestartAutonegotiation = 5,

    /// <summary>Logically disconnect the port from the network.</summary>
    Disconnect = 6,

    /// <summary>Perform a full software reset of the network port.</summary>
    RestartPort = 7,
    /// <summary>Generate a certificate signing request file (BACnet/SC).</summary>
    GenerateCsrFile = 8,
    /// <summary>Validate pending configuration changes without applying them.</summary>
    ValidateChanges = 9,
    /// <summary>Restart device discovery on the port.</summary>
    RestartDiscovery = 10
}

