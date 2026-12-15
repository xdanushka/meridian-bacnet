using System;
using System.Globalization;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Formatting;

/// <summary>Parses plain-text user input into <see cref="BacnetValue"/> for a given application tag.</summary>
public static class BacnetValueParser
{
    public static BacnetValue? ParseFromString(string input, BacnetApplicationTags expectedTag)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        input = input.Trim();

        try
        {
            return expectedTag switch
            {
                BacnetApplicationTags.Null => BacnetValue.Null,
                BacnetApplicationTags.Boolean => bool.TryParse(input, out var b) ? BacnetValue.FromBoolean(b) : null,
                BacnetApplicationTags.UnsignedInt => uint.TryParse(input, out var u) ? BacnetValue.FromUnsigned(u) : null,
                BacnetApplicationTags.SignedInt => int.TryParse(input, out var i) ? BacnetValue.FromSigned(i) : null,
                BacnetApplicationTags.Real => float.TryParse(input, CultureInfo.InvariantCulture, out var f) ? BacnetValue.FromReal(f) : null,
                BacnetApplicationTags.Double => double.TryParse(input, CultureInfo.InvariantCulture, out var d) ? BacnetValue.FromDouble(d) : null,
                BacnetApplicationTags.CharacterString => BacnetValue.FromString(input),
                BacnetApplicationTags.Enumerated => uint.TryParse(input, out var e) ? BacnetValue.FromEnumerated(e) : null,
                BacnetApplicationTags.ObjectId => TryParseObjectId(input),
                _ => null
            };
        }
        catch
        {
            return null;
        }
    }

    private static BacnetValue? TryParseObjectId(string input)
    {
        var parts = input.Split(':');
        if (parts.Length != 2)
            return null;

        BacnetObjectType objType;
        if (uint.TryParse(parts[0], out var typeNum))
            objType = (BacnetObjectType)typeNum;
        else if (Enum.TryParse(parts[0], true, out BacnetObjectType parsed))
            objType = parsed;
        else
            return null;

        if (!uint.TryParse(parts[1], out var instance))
            return null;

        return BacnetValue.FromObjectId(new BacnetObjectId(objType, instance));
    }
}
