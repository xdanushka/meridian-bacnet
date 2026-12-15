using System.Collections.Generic;
using Bacnet.Core;

namespace Bacnet.IO;

/// <summary>
/// Manages InvokeID counters per destination device as defined by the BACnet standard.
/// Each device gets its own rolling 0..255 transaction counter to perfectly map requests to responses.
/// </summary>
public static class BacnetInvokeIdManager
{
    private static readonly Dictionary<string, byte> _counters = new();
    private static readonly object _lock = new();

    /// <summary>
    /// Gets the next globally unique InvokeID for a specific destination device.
    /// </summary>
    public static byte GetNextInvokeId(BacnetAddress destination)
    {
        lock (_lock)
        {
            string key = destination.ToString();
            if (!_counters.TryGetValue(key, out byte id))
            {
                id = 1; // Start at 1 is common, 0-255 is valid
            }
            else
            {
                id = (byte)((id + 1) & 0xFF);
            }

            _counters[key] = id;
            return id;
        }
    }

}
