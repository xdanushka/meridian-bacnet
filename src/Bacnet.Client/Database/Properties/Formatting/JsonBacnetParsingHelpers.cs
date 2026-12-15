using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Formatting;

internal static class JsonBacnetParsingHelpers
{
    public static byte GetByte(JsonElement el, string name, int defaultVal)
    {
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.Number)
            return (byte)defaultVal;
        return prop.GetByte();
    }

    public static int GetInt32(JsonElement el, string name, int defaultVal = 0)
    {
        if (!el.TryGetProperty(name, out var prop))
            return defaultVal;

        if (prop.ValueKind == JsonValueKind.Number)
            return prop.GetInt32();

        if (prop.ValueKind == JsonValueKind.String && int.TryParse(prop.GetString(), out var parsed))
            return parsed;

        throw new FormatException($"Property '{name}' must be a number.");
    }

    public static uint GetUInt32(JsonElement el, string name, uint defaultVal = 0)
    {
        if (!el.TryGetProperty(name, out var prop))
            return defaultVal;

        if (prop.ValueKind == JsonValueKind.Number)
            return prop.GetUInt32();

        if (prop.ValueKind == JsonValueKind.String && uint.TryParse(prop.GetString(), out var parsed))
            return parsed;

        throw new FormatException($"Property '{name}' must be a number.");
    }

    public static ushort GetUInt16(JsonElement el, string name, ushort defaultVal = 0)
    {
        if (!el.TryGetProperty(name, out var prop))
            return defaultVal;

        if (prop.ValueKind == JsonValueKind.Number)
            return prop.GetUInt16();

        if (prop.ValueKind == JsonValueKind.String && ushort.TryParse(prop.GetString(), out var parsed))
            return parsed;

        throw new FormatException($"Property '{name}' must be a number.");
    }

    public static BacnetDate ParseBacnetDate(JsonElement el)
    {
        byte yo = GetByte(el, "yearOffset", 255);
        byte m = GetByte(el, "month", 255);
        byte d = GetByte(el, "day", 255);
        byte dow = GetByte(el, "dayOfWeek", 255);
        return new BacnetDate(yo, m, d, dow);
    }

    public static BacnetTime ParseBacnetTime(string timeStr, BacnetTime defaultTime)
    {
        if (string.IsNullOrWhiteSpace(timeStr))
            return defaultTime;

        var parts = timeStr.Split(':');
        byte hour = defaultTime.Hour;
        byte minute = defaultTime.Minute;
        byte second = defaultTime.Second;
        if (parts.Length >= 2)
        {
            byte.TryParse(parts[0], out hour);
            byte.TryParse(parts[1], out minute);
            if (parts.Length >= 3)
                byte.TryParse(parts[2], out second);
        }

        return new BacnetTime(hour, minute, second, 0);
    }

    public static BacnetValue ParseTypedTimeValue(JsonElement tvJson)
    {
        if (tvJson.TryGetProperty("type", out var typeProp) && typeProp.ValueKind == JsonValueKind.String)
        {
            var typeStr = typeProp.GetString() ?? "Null";
            if (string.Equals(typeStr, "Null", StringComparison.OrdinalIgnoreCase))
                return new BacnetValue(BacnetApplicationTags.Null, null);

            if (tvJson.TryGetProperty("value", out var valProp))
            {
                if (valProp.ValueKind == JsonValueKind.Null)
                    return new BacnetValue(BacnetApplicationTags.Null, null);

                switch (typeStr)
                {
                    case "Boolean":
                        if (valProp.ValueKind == JsonValueKind.True)
                            return new BacnetValue(BacnetApplicationTags.Boolean, true);
                        if (valProp.ValueKind == JsonValueKind.False)
                            return new BacnetValue(BacnetApplicationTags.Boolean, false);
                        if (valProp.ValueKind == JsonValueKind.String && bool.TryParse(valProp.GetString(), out var bVal))
                            return new BacnetValue(BacnetApplicationTags.Boolean, bVal);
                        break;

                    case "UnsignedInt":
                    case "Unsigned32":
                    case "Unsigned":
                        if (valProp.ValueKind == JsonValueKind.Number)
                            return BacnetValue.FromUnsigned(valProp.GetUInt32());
                        if (valProp.ValueKind == JsonValueKind.String && uint.TryParse(valProp.GetString(), out var uVal))
                            return BacnetValue.FromUnsigned(uVal);
                        break;

                    case "SignedInt":
                    case "Signed32":
                        if (valProp.ValueKind == JsonValueKind.Number)
                            return BacnetValue.FromSigned(valProp.GetInt32());
                        if (valProp.ValueKind == JsonValueKind.String && int.TryParse(valProp.GetString(), out var sVal))
                            return BacnetValue.FromSigned(sVal);
                        break;

                    case "Real":
                        if (valProp.ValueKind == JsonValueKind.Number)
                            return BacnetValue.FromReal(valProp.GetSingle());
                        if (valProp.ValueKind == JsonValueKind.String && float.TryParse(valProp.GetString(), out var fVal))
                            return BacnetValue.FromReal(fVal);
                        break;

                    case "Double":
                        if (valProp.ValueKind == JsonValueKind.Number)
                            return BacnetValue.FromDouble(valProp.GetDouble());
                        if (valProp.ValueKind == JsonValueKind.String && double.TryParse(valProp.GetString(), out var dVal))
                            return BacnetValue.FromDouble(dVal);
                        break;

                    case "OctetString":
                        if (valProp.ValueKind == JsonValueKind.String)
                        {
                            var hex = valProp.GetString() ?? "";
                            try
                            {
                                return new BacnetValue(BacnetApplicationTags.OctetString, Convert.FromHexString(hex));
                            }
                            catch
                            {
                                return new BacnetValue(BacnetApplicationTags.OctetString, System.Text.Encoding.UTF8.GetBytes(hex));
                            }
                        }
                        break;

                    case "CharacterString":
                        return BacnetValue.FromString(valProp.GetString() ?? "");

                    case "BitString":
                        if (valProp.ValueKind == JsonValueKind.String)
                        {
                            var bitStr = valProp.GetString() ?? "";
                            var clean = bitStr.Trim('[', ']', ' ');
                            var bools = clean.Select(c => c == '1').ToArray();
                            return BacnetValue.FromBitString(BacnetBitString.FromBits(bools));
                        }
                        break;

                    case "Enumerated":
                        if (valProp.ValueKind == JsonValueKind.Number)
                            return BacnetValue.FromEnumerated(valProp.GetUInt32());
                        if (valProp.ValueKind == JsonValueKind.String && uint.TryParse(valProp.GetString(), out var eVal))
                            return BacnetValue.FromEnumerated(eVal);
                        break;
                }
            }
        }

        if (tvJson.TryGetProperty("valueNum", out var numProp) && numProp.ValueKind == JsonValueKind.Number)
            return BacnetValue.FromReal(numProp.GetSingle());

        if (tvJson.TryGetProperty("valueStr", out var strProp) && strProp.ValueKind == JsonValueKind.String)
        {
            var strVal = strProp.GetString();
            if (bool.TryParse(strVal, out var bVal))
                return new BacnetValue(BacnetApplicationTags.Boolean, bVal);
            return BacnetValue.FromString(strVal);
        }

        return new BacnetValue(BacnetApplicationTags.Null, null);
    }

    public static BacnetDeviceObjectPropertyReference ParseDeviceObjectPropertyReference(JsonElement element)
    {
        BacnetObjectId? devId = null;
        if (element.TryGetProperty("deviceIdentifier", out var devProp))
        {
            if (devProp.ValueKind == JsonValueKind.String)
            {
                var devStr = devProp.GetString();
                if (!string.IsNullOrWhiteSpace(devStr))
                    devId = BacnetObjectId.Parse(devStr);
            }
            else if (devProp.ValueKind == JsonValueKind.Number)
            {
                devId = new BacnetObjectId(BacnetObjectType.Device, devProp.GetUInt32());
            }
        }

        var objId = ParseObjectIdentifier(element.GetProperty("objectIdentifier"));
        var propertyId = ParsePropertyIdentifier(element.GetProperty("propertyIdentifier"));

        uint? arrIdx = null;
        if (element.TryGetProperty("propertyArrayIndex", out var arrProp) &&
            arrProp.ValueKind == JsonValueKind.Number)
            arrIdx = arrProp.GetUInt32();

        return new BacnetDeviceObjectPropertyReference(devId, objId, propertyId, arrIdx);
    }

    public static BacnetObjectPropertyReference ParseObjectPropertyReference(JsonElement root)
    {
        var objStr = root.GetProperty("objectIdentifier").GetString()
            ?? throw new FormatException("objectIdentifier is required");
        var objId = BacnetObjectId.Parse(objStr);

        var propStr = root.GetProperty("propertyIdentifier").GetString()
            ?? throw new FormatException("propertyIdentifier is required");
        var propEnum = Enum.Parse<BacnetPropertyIdentifier>(propStr, true);

        uint? arrIdx = null;
        if (root.TryGetProperty("propertyArrayIndex", out var arrProp) &&
            arrProp.ValueKind == JsonValueKind.Number)
            arrIdx = arrProp.GetUInt32();

        return new BacnetObjectPropertyReference(objId, propEnum, arrIdx);
    }

    public static BacnetObjectId ParseObjectIdentifier(JsonElement objProp)
    {
        if (objProp.ValueKind == JsonValueKind.Object)
        {
            var typeVal = objProp.GetProperty("type").GetInt32();
            var instanceVal = objProp.GetProperty("instance").GetUInt32();
            return new BacnetObjectId((BacnetObjectType)typeVal, instanceVal);
        }

        var objStr = objProp.GetString() ?? throw new FormatException("objectIdentifier is required");
        return BacnetObjectId.Parse(objStr);
    }

    public static BacnetPropertyIdentifier ParsePropertyIdentifier(JsonElement propProp)
    {
        if (propProp.ValueKind == JsonValueKind.Object)
        {
            if (propProp.TryGetProperty("name", out var nameProp) && nameProp.ValueKind == JsonValueKind.String)
            {
                var propNameStr = nameProp.GetString() ?? throw new FormatException("propertyIdentifier name is required");
                return Enum.Parse<BacnetPropertyIdentifier>(propNameStr, true);
            }

            return (BacnetPropertyIdentifier)propProp.GetProperty("value").GetUInt32();
        }

        if (propProp.ValueKind == JsonValueKind.Number)
            return (BacnetPropertyIdentifier)propProp.GetUInt32();

        var propStr = propProp.GetString() ?? throw new FormatException("propertyIdentifier is required");
        return Enum.Parse<BacnetPropertyIdentifier>(propStr, true);
    }

    public static BacnetBitString ParseBoolArrayBitString(JsonElement root, int expectedBits = -1)
    {
        if (root.ValueKind != JsonValueKind.Array)
            throw new FormatException("Expected JSON array for BitString value.");

        var bits = new List<bool>();
        foreach (var item in root.EnumerateArray())
        {
            bits.Add(item.ValueKind == JsonValueKind.True);
        }

        if (expectedBits >= 0 && bits.Count != expectedBits)
            throw new FormatException($"Expected {expectedBits} bits but received {bits.Count}.");

        return BacnetBitString.FromBits(bits.ToArray());
    }

    public static BacnetCalendarEntry[] ParseCalendarEntryArray(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Array)
            throw new FormatException("Expected JSON array for calendar entries.");

        var entries = new List<BacnetCalendarEntry>();
        foreach (var item in root.EnumerateArray())
        {
            int choice = item.TryGetProperty("choice", out var cp) && cp.ValueKind == JsonValueKind.Number
                ? cp.GetInt32()
                : 0;

            switch (choice)
            {
                case 0:
                    if (item.TryGetProperty("date", out var dp))
                        entries.Add(new BacnetCalendarEntry(ParseBacnetDate(dp)));
                    break;
                case 1:
                    if (item.TryGetProperty("dateRange", out var drp))
                    {
                        var start = ParseBacnetDate(drp.GetProperty("startDate"));
                        var end = ParseBacnetDate(drp.GetProperty("endDate"));
                        entries.Add(new BacnetCalendarEntry(new BacnetDateRange(start, end)));
                    }
                    break;
                case 2:
                    if (item.TryGetProperty("weekNDay", out var wp))
                    {
                        var month = (Core.Enums.BacnetMonth)GetByte(wp, "month", 255);
                        var week = (Core.Enums.BacnetWeekOfMonth)GetByte(wp, "weekOfMonth", 7);
                        var dow = (Core.Enums.BacnetDayOfWeek)GetByte(wp, "dayOfWeek", 255);
                        entries.Add(new BacnetCalendarEntry(new BacnetWeekNDay(month, week, dow)));
                    }
                    break;
            }
        }

        return entries.ToArray();
    }
}
