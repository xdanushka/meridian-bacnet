using System;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet Action List sequence of actions to be executed.
/// Conforms to the standard SEQUENCE OF BACnetActionCommand.
/// </summary>
public sealed class BacnetActionList
{
    /// <summary>
    /// The sequence of commands to execute.
    /// </summary>
    public BacnetActionCommand[] Commands { get; }

    public BacnetActionList(BacnetActionCommand[] commands)
    {
        Commands = commands ?? Array.Empty<BacnetActionCommand>();
    }
}
