using System;
using System.Collections.Generic;
using Bacnet.Core;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BacnetActionList (SEQUENCE OF BACnetActionCommand) values.
/// </summary>
public static class BacnetActionListCodec
{
    public static bool TryDecode(ref BacnetReader reader, out BacnetActionList actionList)
    {
        actionList = default!;
        var commands = new List<BacnetActionCommand>();

        while (reader.RemainingBytes > 0)
        {
            if (reader.TryPeekTag(out var tag) && tag.IsClosingTag)
            {
                break;
            }

            if (!BacnetActionCommandCodec.TryDecode(ref reader, out var cmd))
            {
                return false;
            }
            commands.Add(cmd);
        }

        actionList = new BacnetActionList(commands.ToArray());
        return true;
    }

    public static bool TryEncode(ref BacnetWriter writer, BacnetActionList actionList)
    {
        if (actionList?.Commands == null) return true;

        foreach (var cmd in actionList.Commands)
        {
            if (!BacnetActionCommandCodec.TryEncode(ref writer, cmd)) return false;
        }

        return true;
    }
}
