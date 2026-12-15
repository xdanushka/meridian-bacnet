using System;

namespace Bacnet.Core;

/// <summary>
/// Bitstring indicating the status of event transitions.
/// Defined in ASHRAE 135-2020 as BACnetEventTransitionBits.
/// </summary>
[Flags]
public enum BacnetEventTransitionBits : byte
{
    None = 0,
    ToOffnormal = 1 << 0,
    ToFault = 1 << 1,
    ToNormal = 1 << 2
}
