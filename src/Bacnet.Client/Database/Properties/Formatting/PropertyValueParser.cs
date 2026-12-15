using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Bacnet.Core;
using Bacnet.Core.Enums;
using Bacnet.Client.Database.Properties.EventEnrollment;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Client.Database.Properties.Trend;

namespace Bacnet.Client.Database.Properties.Formatting;

public interface IPropertyValueParser
{
    BacnetValue Parse(BacnetPropertyBase property, string jsonStr);
}

public class PropertyValueParser
{
    public static readonly PropertyValueParser Instance = new();
    /// <summary>
    /// Parses the JSON (or text) form of a value for a remote device's property. <paramref name="tag"/>
    /// is the tag of the value read from the device; it selects the parser for scalar properties.
    /// </summary>
    public BacnetValue ParseRemote(BacnetPropertyIdentifier propertyId, BacnetApplicationTags tag, string json) =>
        Parse(new RemoteValueProperty(propertyId, tag, BacnetValue.Null), json);

    private readonly Dictionary<BacnetPropertyIdentifier, IPropertyValueParser> _propertyParsers = new();
    private readonly Dictionary<BacnetApplicationTags, IPropertyValueParser> _tagParsers = new();
    private readonly IPropertyValueParser _defaultParser = new DefaultTagPropertyParser();

    private PropertyValueParser()
    {
        _tagParsers[BacnetApplicationTags.Boolean] = new BooleanPropertyParser();
        _tagParsers[BacnetApplicationTags.UnsignedInt] = new UnsignedPropertyParser();
        _tagParsers[BacnetApplicationTags.SignedInt] = new SignedPropertyParser();
        _tagParsers[BacnetApplicationTags.Real] = new RealPropertyParser();
        _tagParsers[BacnetApplicationTags.Double] = new DoublePropertyParser();
        _tagParsers[BacnetApplicationTags.Enumerated] = new EnumeratedPropertyParser();
        _tagParsers[BacnetApplicationTags.BitString] = new BitStringPropertyParser();
        _tagParsers[BacnetApplicationTags.CharacterString] = new CharacterStringPropertyParser();

        _propertyParsers[BacnetPropertyIdentifier.WeeklySchedule] = new WeeklySchedulePropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.ExceptionSchedule] = new ExceptionSchedulePropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.DateList] = new DateListPropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.RecipientList] = new RecipientListPropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.ListOfObjectPropertyReferences] = new ListOfObjectPropertyReferencesPropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.EffectivePeriod] = new EffectivePeriodPropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.Priority] = new NCPriorityPropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.StateText] = new StringArrayPropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.Tags] = new TagsPropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.EventParameters] = new EventParametersPropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.EventAlgorithmInhibitRef] = new EventAlgorithmInhibitRefPropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.LogDeviceObjectProperty] = new LogDeviceObjectPropertyPropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.ObjectPropertyReference] = new LogDeviceObjectPropertyPropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.Scale] = new ScalePropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.Prescale] = new PrescalePropertyParser();
        _propertyParsers[BacnetPropertyIdentifier.LoggingRecord] = new AccumulatorRecordPropertyParser();
    }

    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.IsNullOrWhiteSpace(jsonStr))
            throw new FormatException("Property value is required.");

        if (_propertyParsers.TryGetValue(property.PropertyId, out var propParser))
            return propParser.Parse(property, jsonStr);

        if (_tagParsers.TryGetValue(property.ApplicationTag, out var tagParser))
            return tagParser.Parse(property, jsonStr);

        return _defaultParser.Parse(property, jsonStr);
    }
}

public class DefaultTagPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.Equals(jsonStr, "null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.Null, null);

        return property.ApplicationTag switch
        {
            BacnetApplicationTags.Boolean => new BacnetValue(BacnetApplicationTags.Boolean, bool.Parse(jsonStr)),
            BacnetApplicationTags.UnsignedInt => BacnetValue.FromUnsigned(uint.Parse(jsonStr)),
            BacnetApplicationTags.SignedInt => BacnetValue.FromSigned(int.Parse(jsonStr)),
            BacnetApplicationTags.Real => BacnetValue.FromReal(float.Parse(jsonStr)),
            BacnetApplicationTags.Double => new BacnetValue(BacnetApplicationTags.Double, double.Parse(jsonStr)),
            BacnetApplicationTags.Enumerated => BacnetValue.FromEnumerated(uint.Parse(jsonStr)),
            _ => BacnetValue.FromString(jsonStr)
        };
    }
}

public class BooleanPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.Equals(jsonStr, "null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.Null, null);

        if (bool.TryParse(jsonStr, out var b))
            return new BacnetValue(BacnetApplicationTags.Boolean, b);

        throw new FormatException($"Invalid boolean value: '{jsonStr}'.");
    }
}

public class UnsignedPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.Equals(jsonStr, "null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.Null, null);

        return BacnetValue.FromUnsigned(uint.Parse(jsonStr));
    }
}

public class SignedPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.Equals(jsonStr, "null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.Null, null);

        return BacnetValue.FromSigned(int.Parse(jsonStr));
    }
}

public class RealPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.Equals(jsonStr, "null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.Null, null);

        return BacnetValue.FromReal(float.Parse(jsonStr));
    }
}

public class DoublePropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.Equals(jsonStr, "null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.Null, null);

        return new BacnetValue(BacnetApplicationTags.Double, double.Parse(jsonStr));
    }
}

public class CharacterStringPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.Equals(jsonStr, "null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.Null, null);

        return BacnetValue.FromString(jsonStr);
    }
}

public class EnumeratedPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.Equals(jsonStr, "null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.Null, null);

        if (uint.TryParse(jsonStr, out var numeric))
            return BacnetValue.FromEnumerated(numeric);

        if (property is IEnumProperty enumProp && enumProp.TryParseChoice(jsonStr, out var enumValue))
            return BacnetValue.FromEnumerated(enumValue);

        if (Enum.TryParse(jsonStr, true, out BacnetEngineeringUnits _))
            return BacnetValue.FromEnumerated(Convert.ToUInt32(Enum.Parse(typeof(BacnetEngineeringUnits), jsonStr, true)));

        if (Enum.TryParse(jsonStr, true, out BacnetBinaryPV _))
            return BacnetValue.FromEnumerated(Convert.ToUInt32(Enum.Parse(typeof(BacnetBinaryPV), jsonStr, true)));

        if (Enum.TryParse(jsonStr, true, out BacnetReliability _))
            return BacnetValue.FromEnumerated(Convert.ToUInt32(Enum.Parse(typeof(BacnetReliability), jsonStr, true)));

        if (Enum.TryParse(jsonStr, true, out BacnetEventState _))
            return BacnetValue.FromEnumerated(Convert.ToUInt32(Enum.Parse(typeof(BacnetEventState), jsonStr, true)));

        throw new FormatException($"Invalid enumerated value: '{jsonStr}'.");
    }
}

public class BitStringPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.Equals(jsonStr, "null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.Null, null);

        var trimmed = jsonStr.Trim();
        if (trimmed.StartsWith("[") || trimmed.StartsWith("{"))
        {
            using var doc = JsonDocument.Parse(jsonStr);
            var root = doc.RootElement;

            if (root.ValueKind == JsonValueKind.Array)
            {
                if (root.GetArrayLength() > 0 && root[0].ValueKind == JsonValueKind.Object)
                {
                    var bits = new List<bool>();
                    foreach (var item in root.EnumerateArray())
                    {
                        if (item.TryGetProperty("val", out var valProp))
                            bits.Add(valProp.ValueKind == JsonValueKind.True);
                    }
                    return BacnetValue.FromBitString(BacnetBitString.FromBits(bits.ToArray()));
                }

                return BacnetValue.FromBitString(JsonBacnetParsingHelpers.ParseBoolArrayBitString(root));
            }
        }

        return BacnetValue.FromBitString(BacnetBitString.Parse(jsonStr));
    }
}

public class StringArrayPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.Equals(jsonStr, "null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.Null, null);

        var array = JsonSerializer.Deserialize<string[]>(jsonStr) ?? Array.Empty<string>();
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, array);
    }
}

public class TagsPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.Equals(jsonStr, "null", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(jsonStr))
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, Array.Empty<BacnetNameValue>());

        using var doc = JsonDocument.Parse(jsonStr);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Array)
            throw new FormatException("Tags property must be a JSON array.");

        var list = new List<BacnetNameValue>();
        foreach (var item in root.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                list.Add(ParseNameValueToken(item.GetString() ?? string.Empty));
                continue;
            }

            if (item.ValueKind == JsonValueKind.Object)
            {
                var name = item.TryGetProperty("name", out var nameProp)
                    ? nameProp.GetString() ?? string.Empty
                    : string.Empty;

                BacnetValue? value = null;
                if (item.TryGetProperty("value", out var valueProp) &&
                    valueProp.ValueKind != JsonValueKind.Null)
                {
                    var valueStr = valueProp.ValueKind == JsonValueKind.String
                        ? valueProp.GetString()
                        : valueProp.ToString();
                    if (!string.IsNullOrWhiteSpace(valueStr))
                        value = BacnetValue.FromString(valueStr);
                }

                list.Add(new BacnetNameValue(name, value));
                continue;
            }

            throw new FormatException("Each tag entry must be an object with name/value or a legacy string token.");
        }

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, list.ToArray());
    }

    private static BacnetNameValue ParseNameValueToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return new BacnetNameValue(string.Empty);

        var idx = token.IndexOf('=');
        if (idx < 0)
            return new BacnetNameValue(token.Trim());

        var name = token.Substring(0, idx).Trim();
        var valueStr = token.Substring(idx + 1).Trim();
        return string.IsNullOrWhiteSpace(valueStr)
            ? new BacnetNameValue(name)
            : new BacnetNameValue(name, BacnetValue.FromString(valueStr));
    }
}

public class NCPriorityPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.IsNullOrWhiteSpace(jsonStr))
            throw new FormatException("Priority array JSON is required.");

        var array = JsonSerializer.Deserialize<uint[]>(jsonStr);
        if (array == null || array.Length != 3)
            throw new FormatException("Priority array must contain exactly 3 unsigned values.");

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, array);
    }
}

public class EffectivePeriodPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        using var doc = JsonDocument.Parse(jsonStr);
        var root = doc.RootElement;

        byte sYear = 255, sMonth = 255, sDay = 255;
        if (root.TryGetProperty("startDate", out var sData))
        {
            sYear = JsonBacnetParsingHelpers.GetByte(sData, "yearOffset", 255);
            sMonth = JsonBacnetParsingHelpers.GetByte(sData, "month", 255);
            sDay = JsonBacnetParsingHelpers.GetByte(sData, "day", 255);
        }

        byte eYear = 255, eMonth = 255, eDay = 255;
        if (root.TryGetProperty("endDate", out var eData))
        {
            eYear = JsonBacnetParsingHelpers.GetByte(eData, "yearOffset", 255);
            eMonth = JsonBacnetParsingHelpers.GetByte(eData, "month", 255);
            eDay = JsonBacnetParsingHelpers.GetByte(eData, "day", 255);
        }

        var start = new BacnetDate(sYear, sMonth, sDay, 255);
        var end = new BacnetDate(eYear, eMonth, eDay, 255);
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new BacnetDateRange(start, end));
    }
}

public class DateListPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        using var doc = JsonDocument.Parse(jsonStr);
        var entries = JsonBacnetParsingHelpers.ParseCalendarEntryArray(doc.RootElement);
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, entries);
    }
}

public class WeeklySchedulePropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        using var doc = JsonDocument.Parse(jsonStr);
        var root = doc.RootElement;

        var schedules = new BacnetDailySchedule[7];
        for (int d = 0; d < 7; d++)
        {
            var timeValuesList = new List<BacnetTimeValue>();
            if (root.ValueKind == JsonValueKind.Array && d < root.GetArrayLength())
            {
                var dayArray = root[d];
                if (dayArray.ValueKind == JsonValueKind.Array)
                {
                    foreach (var tvJson in dayArray.EnumerateArray())
                    {
                        var timeStr = tvJson.GetProperty("time").GetString() ?? "08:00:00";
                        var parsedTime = JsonBacnetParsingHelpers.ParseBacnetTime(timeStr, new BacnetTime(8, 0, 0, 0));
                        var val = JsonBacnetParsingHelpers.ParseTypedTimeValue(tvJson);
                        timeValuesList.Add(new BacnetTimeValue(parsedTime, val));
                    }
                }
            }

            schedules[d] = new BacnetDailySchedule(timeValuesList.ToArray());
        }

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, schedules);
    }
}

public class ExceptionSchedulePropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        using var doc = JsonDocument.Parse(jsonStr);
        var root = doc.RootElement;

        var specialEvents = new List<BacnetSpecialEvent>();
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var seJson in root.EnumerateArray())
            {
                int choiceVal = seJson.TryGetProperty("choice", out var chProp) && chProp.ValueKind == JsonValueKind.Number
                    ? chProp.GetInt32()
                    : 0;

                BacnetCalendarEntry? calEntry = null;
                BacnetObjectId? calReference = null;

                if (choiceVal == 3)
                {
                    if (seJson.TryGetProperty("period", out var pData))
                    {
                        var typeStr = pData.GetProperty("type").GetString() ?? "Calendar";
                        var instanceVal = pData.GetProperty("instance").GetUInt32();
                        Enum.TryParse<BacnetObjectType>(typeStr, out var objType);
                        calReference = new BacnetObjectId(objType, instanceVal);
                    }
                }
                else if (seJson.TryGetProperty("period", out var periodProp))
                {
                    if (choiceVal == 0)
                    {
                        var dateStr = periodProp.GetString() ?? "2026-01-01";
                        byte yearOffset = 126, month = 1, day = 1;
                        var dateParts = dateStr.Split('-');
                        if (dateParts.Length >= 3)
                        {
                            if (int.TryParse(dateParts[0], out var fullYear)) yearOffset = (byte)(fullYear - 1900);
                            byte.TryParse(dateParts[1], out month);
                            byte.TryParse(dateParts[2], out day);
                        }
                        calEntry = new BacnetCalendarEntry(new BacnetDate(yearOffset, month, day, 255));
                    }
                    else if (choiceVal == 1)
                    {
                        var startStr = periodProp.GetProperty("start").GetString() ?? "2026-01-01";
                        var endStr = periodProp.GetProperty("end").GetString() ?? "2026-12-31";

                        byte sYear = 126, sMonth = 1, sDay = 1;
                        var sParts = startStr.Split('-');
                        if (sParts.Length >= 3)
                        {
                            if (int.TryParse(sParts[0], out var fullYear)) sYear = (byte)(fullYear - 1900);
                            byte.TryParse(sParts[1], out sMonth);
                            byte.TryParse(sParts[2], out sDay);
                        }

                        byte eYear = 126, eMonth = 12, eDay = 31;
                        var eParts = endStr.Split('-');
                        if (eParts.Length >= 3)
                        {
                            if (int.TryParse(eParts[0], out var fullYear)) eYear = (byte)(fullYear - 1900);
                            byte.TryParse(eParts[1], out eMonth);
                            byte.TryParse(eParts[2], out eDay);
                        }

                        calEntry = new BacnetCalendarEntry(new BacnetDateRange(
                            new BacnetDate(sYear, sMonth, sDay, 255),
                            new BacnetDate(eYear, eMonth, eDay, 255)));
                    }
                    else if (choiceVal == 2)
                    {
                        var monthVal = periodProp.GetProperty("month").GetByte();
                        var weekVal = periodProp.GetProperty("week").GetByte();
                        var dowVal = periodProp.GetProperty("dayOfWeek").GetByte();
                        calEntry = new BacnetCalendarEntry(new BacnetWeekNDay(
                            (BacnetMonth)monthVal,
                            (BacnetWeekOfMonth)weekVal,
                            (BacnetDayOfWeek)dowVal));
                    }
                }

                var eventPriority = seJson.TryGetProperty("priority", out var pProp) && pProp.ValueKind == JsonValueKind.Number
                    ? pProp.GetUInt32()
                    : 16u;

                var timeValuesList = new List<BacnetTimeValue>();
                if (seJson.TryGetProperty("timeValues", out var tvsProp) && tvsProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var tvJson in tvsProp.EnumerateArray())
                    {
                        var timeStr = tvJson.GetProperty("time").GetString() ?? "08:00:00";
                        var parsedTime = JsonBacnetParsingHelpers.ParseBacnetTime(timeStr, new BacnetTime(8, 0, 0, 0));
                        var val = JsonBacnetParsingHelpers.ParseTypedTimeValue(tvJson);
                        timeValuesList.Add(new BacnetTimeValue(parsedTime, val));
                    }
                }

                specialEvents.Add(new BacnetSpecialEvent(calEntry, calReference, timeValuesList, eventPriority));
            }
        }

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, specialEvents.ToArray());
    }
}

public class RecipientListPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.IsNullOrWhiteSpace(jsonStr))
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, Array.Empty<BacnetDestination>());

        using var doc = JsonDocument.Parse(jsonStr);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Array)
            throw new FormatException("Recipient list must be a JSON array.");

        var list = new List<BacnetDestination>();
        foreach (var elem in root.EnumerateArray())
        {
            var validDaysBits = new bool[7];
            if (elem.TryGetProperty("validDays", out var vdProp) && vdProp.ValueKind == JsonValueKind.Array)
            {
                int idx = 0;
                foreach (var b in vdProp.EnumerateArray())
                {
                    if (idx < 7) validDaysBits[idx++] = b.GetBoolean();
                }
            }

            var fromTime = JsonBacnetParsingHelpers.ParseBacnetTime(
                elem.GetProperty("fromTime").GetString() ?? "00:00:00",
                new BacnetTime(0, 0, 0, 0));
            var toTime = JsonBacnetParsingHelpers.ParseBacnetTime(
                elem.GetProperty("toTime").GetString() ?? "23:59:59",
                new BacnetTime(23, 59, 59, 0));

            BacnetRecipient recipient;
            var recProp = elem.GetProperty("recipient");
            int choice = JsonBacnetParsingHelpers.GetInt32(recProp, "choice");
            if (choice == 0)
            {
                var devStr = recProp.GetProperty("device").GetString()!;
                recipient = new BacnetRecipient(BacnetObjectId.Parse(devStr));
            }
            else
            {
                var addrProp = recProp.GetProperty("address");
                ushort netNum = JsonBacnetParsingHelpers.GetUInt16(addrProp, "networkNumber");
                var macHex = addrProp.GetProperty("mac").GetString() ?? "";
                recipient = new BacnetRecipient(new BacnetAddress(netNum, Convert.FromHexString(macHex)));
            }

            uint processId = JsonBacnetParsingHelpers.GetUInt32(elem, "processIdentifier");
            bool issueConfirmed = elem.GetProperty("issueConfirmedNotifications").GetBoolean();

            var transBits = new bool[3];
            if (elem.TryGetProperty("transitions", out var transProp) && transProp.ValueKind == JsonValueKind.Array)
            {
                int idx = 0;
                foreach (var b in transProp.EnumerateArray())
                {
                    if (idx < 3) transBits[idx++] = b.GetBoolean();
                }
            }

            list.Add(new BacnetDestination(
                BacnetBitString.FromBits(validDaysBits),
                fromTime,
                toTime,
                recipient,
                processId,
                issueConfirmed,
                BacnetBitString.FromBits(transBits)));
        }

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, list.ToArray());
    }
}

public class ListOfObjectPropertyReferencesPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.IsNullOrWhiteSpace(jsonStr) || jsonStr.Equals("null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, Array.Empty<BacnetDeviceObjectPropertyReference>());

        using var doc = JsonDocument.Parse(jsonStr);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Array)
            throw new FormatException("List of object property references must be a JSON array.");

        var list = new List<BacnetDeviceObjectPropertyReference>();
        foreach (var elem in root.EnumerateArray())
            list.Add(JsonBacnetParsingHelpers.ParseDeviceObjectPropertyReference(elem));

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, list.Distinct().ToArray());
    }
}

public class EventAlgorithmInhibitRefPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.IsNullOrWhiteSpace(jsonStr) || jsonStr.Equals("null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, EventAlgorithmInhibitRefProperty.UninitializedRef);

        try
        {
            using var doc = JsonDocument.Parse(jsonStr);
            var reference = JsonBacnetParsingHelpers.ParseObjectPropertyReference(doc.RootElement);
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, reference);
        }
        catch
        {
            var parts = jsonStr.Split('.');
            if (parts.Length < 2)
                throw;

            var objId = BacnetObjectId.Parse(parts[0].Trim());
            var propStr = parts[1].Trim();
            uint? arrIdx = null;
            if (propStr.Contains('[') && propStr.Contains(']'))
            {
                var start = propStr.IndexOf('[');
                var end = propStr.IndexOf(']');
                arrIdx = uint.Parse(propStr.Substring(start + 1, end - start - 1));
                propStr = propStr.Substring(0, start);
            }

            var propEnum = Enum.Parse<BacnetPropertyIdentifier>(propStr, true);
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetObjectPropertyReference(objId, propEnum, arrIdx));
        }
    }
}

public class LogDeviceObjectPropertyPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.IsNullOrWhiteSpace(jsonStr) || jsonStr.Equals("null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, default(BacnetDeviceObjectPropertyReference));

        try
        {
            using var doc = JsonDocument.Parse(jsonStr);
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                JsonBacnetParsingHelpers.ParseDeviceObjectPropertyReference(doc.RootElement));
        }
        catch
        {
            var input = jsonStr.Trim();
            BacnetObjectId? devId = null;
            if (input.StartsWith("["))
            {
                var closeIndex = input.IndexOf(']');
                if (closeIndex > 0)
                {
                    var devStr = input.Substring(1, closeIndex - 1).Trim();
                    if (devStr.StartsWith("Device:", StringComparison.OrdinalIgnoreCase))
                        devId = BacnetObjectId.Parse(devStr);
                    input = input.Substring(closeIndex + 1).Trim();
                }
            }

            var parts = input.Split('.');
            if (parts.Length < 2)
                throw new FormatException("Invalid device object property reference format.");

            var objId = BacnetObjectId.Parse(parts[0].Trim());
            var propStr = parts[1].Trim();
            uint? arrIdx = null;
            if (propStr.Contains('[') && propStr.Contains(']'))
            {
                var start = propStr.IndexOf('[');
                var end = propStr.IndexOf(']');
                arrIdx = uint.Parse(propStr.Substring(start + 1, end - start - 1));
                propStr = propStr.Substring(0, start);
            }

            var propEnum = Enum.Parse<BacnetPropertyIdentifier>(propStr, true);
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetDeviceObjectPropertyReference(devId, objId, propEnum, arrIdx));
        }
    }
}

public class EventParametersPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        if (string.IsNullOrWhiteSpace(jsonStr) || jsonStr.Equals("null", StringComparison.OrdinalIgnoreCase))
            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, BacnetEventParameter.NoneParameter.Instance);

        try
        {
            using var doc = JsonDocument.Parse(jsonStr);
            var root = doc.RootElement;

            if (!root.TryGetProperty("choice", out var choiceProp))
                throw new FormatException("Event parameter choice is required.");

            var choice = (BacnetEventParameterChoice)choiceProp.GetByte();
            uint timeDelay = root.TryGetProperty("timeDelay", out var tdProp) ? tdProp.GetUInt32() : 0;

            BacnetEventParameter parsed = choice switch
            {
                BacnetEventParameterChoice.OutOfRange => new BacnetEventParameter.OutOfRange(
                    timeDelay,
                    root.GetProperty("lowLimit").GetSingle(),
                    root.GetProperty("highLimit").GetSingle(),
                    root.GetProperty("deadband").GetSingle()),

                BacnetEventParameterChoice.FloatingLimit => new BacnetEventParameter.FloatingLimit(
                    timeDelay,
                    JsonBacnetParsingHelpers.ParseDeviceObjectPropertyReference(root.GetProperty("setpointReference")),
                    root.GetProperty("lowDiffLimit").GetSingle(),
                    root.GetProperty("highDiffLimit").GetSingle(),
                    root.GetProperty("deadband").GetSingle()),

                BacnetEventParameterChoice.CommandFailure => new BacnetEventParameter.CommandFailure(
                    timeDelay,
                    JsonBacnetParsingHelpers.ParseDeviceObjectPropertyReference(root.GetProperty("feedbackPropertyReference"))),

                BacnetEventParameterChoice.ChangeOfState => new BacnetEventParameter.ChangeOfState(
                    timeDelay,
                    ParsePropertyStates(root)),

                BacnetEventParameterChoice.ChangeOfBitstring => new BacnetEventParameter.ChangeOfBitstring(
                    timeDelay,
                    BacnetBitString.Parse(root.GetProperty("bitmask").GetString() ?? ""),
                    ParseBitStringList(root, "listOfBitstringValues")),

                BacnetEventParameterChoice.ChangeOfValue => ParseChangeOfValue(root, timeDelay),

                BacnetEventParameterChoice.BufferReady => new BacnetEventParameter.BufferReady(
                    root.GetProperty("notificationThreshold").GetUInt32(),
                    root.GetProperty("previousNotificationCount").GetUInt32()),

                BacnetEventParameterChoice.UnsignedRange => new BacnetEventParameter.UnsignedRange(
                    timeDelay,
                    root.GetProperty("lowLimit").GetUInt32(),
                    root.GetProperty("highLimit").GetUInt32()),

                BacnetEventParameterChoice.ChangeOfCharacterstring => new BacnetEventParameter.ChangeOfCharacterstring(
                    timeDelay,
                    ParseStringList(root, "listOfAlarmValues")),

                BacnetEventParameterChoice.ChangeOfStatusFlags => new BacnetEventParameter.ChangeOfStatusFlags(
                    timeDelay,
                    Enum.Parse<BacnetStatusFlags>(root.GetProperty("selectedFlags").GetString() ?? "", true)),

                BacnetEventParameterChoice.ChangeOfDiscreteValue => new BacnetEventParameter.ChangeOfDiscreteValue(timeDelay),
                BacnetEventParameterChoice.None => BacnetEventParameter.NoneParameter.Instance,
                _ => throw new NotSupportedException($"Event parameter choice '{choice}' is not supported yet.")
            };

            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, parsed);
        }
        catch (JsonException)
        {
            throw;
        }
        catch (NotSupportedException)
        {
            throw;
        }
        catch (FormatException)
        {
            throw;
        }
        catch
        {
            return ParseLegacyToString(jsonStr, property);
        }
    }

    private static BacnetEventParameter ParseChangeOfValue(JsonElement root, uint timeDelay)
    {
        var isBitmask = root.GetProperty("isBitmask").GetBoolean();
        if (isBitmask)
        {
            var mask = BacnetBitString.Parse(root.GetProperty("bitmask").GetString() ?? "");
            return new BacnetEventParameter.ChangeOfValue(timeDelay, BacnetEventParameter.CovCriteria.FromBitmask(mask));
        }

        var inc = root.GetProperty("referencedPropertyIncrement").GetSingle();
        return new BacnetEventParameter.ChangeOfValue(timeDelay, BacnetEventParameter.CovCriteria.FromIncrement(inc));
    }

    private static BacnetPropertyStates[] ParsePropertyStates(JsonElement root)
    {
        var stateList = new List<BacnetPropertyStates>();
        if (root.TryGetProperty("listOfValues", out var valNode) && valNode.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in valNode.EnumerateArray())
            {
                var stateStr = item.GetString();
                if (string.IsNullOrEmpty(stateStr))
                    continue;

                if (bool.TryParse(stateStr, out var bVal))
                    stateList.Add(BacnetPropertyStates.FromBoolean(bVal));
                else if (uint.TryParse(stateStr, out var uVal))
                    stateList.Add(BacnetPropertyStates.FromBinaryValue((BacnetBinaryPV)uVal));
                else
                    stateList.Add(BacnetPropertyStates.FromInteger(0));
            }
        }

        return stateList.ToArray();
    }

    private static BacnetBitString[] ParseBitStringList(JsonElement root, string propertyName)
    {
        var stateList = new List<BacnetBitString>();
        if (root.TryGetProperty(propertyName, out var listNode) && listNode.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in listNode.EnumerateArray())
            {
                var itemStr = item.GetString();
                if (!string.IsNullOrEmpty(itemStr))
                    stateList.Add(BacnetBitString.Parse(itemStr));
            }
        }

        return stateList.ToArray();
    }

    private static string[] ParseStringList(JsonElement root, string propertyName)
    {
        var list = new List<string>();
        if (root.TryGetProperty(propertyName, out var listNode) && listNode.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in listNode.EnumerateArray())
                list.Add(item.GetString() ?? "");
        }

        return list.ToArray();
    }

    private static BacnetValue ParseLegacyToString(string jsonStr, BacnetPropertyBase property)
    {
        var parts = jsonStr.Split(':');
        if (parts.Length > 0 && Enum.TryParse<BacnetEventParameterChoice>(parts[0].Trim(), out var parsedChoice)
            && parsedChoice == BacnetEventParameterChoice.OutOfRange)
        {
            uint timeDelay = 0;
            if (jsonStr.Contains("(Delay ") && jsonStr.Contains("s)"))
            {
                var start = jsonStr.IndexOf("(Delay ") + 7;
                var end = jsonStr.IndexOf("s)", start);
                uint.TryParse(jsonStr.Substring(start, end - start), out timeDelay);
            }

            float low = 0, high = 0, dead = 0;
            var fields = parts[1].Split(',');
            foreach (var f in fields)
            {
                var kv = f.Split('=');
                if (kv.Length != 2) continue;
                var k = kv[0].Trim();
                var v = kv[1].Split('(')[0].Trim();
                if (k.Equals("Low", StringComparison.OrdinalIgnoreCase)) float.TryParse(v, out low);
                else if (k.Equals("High", StringComparison.OrdinalIgnoreCase)) float.TryParse(v, out high);
                else if (k.Equals("Deadband", StringComparison.OrdinalIgnoreCase)) float.TryParse(v, out dead);
            }

            return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetEventParameter.OutOfRange(timeDelay, low, high, dead));
        }

        return new DefaultTagPropertyParser().Parse(property, jsonStr);
    }
}

public class ScalePropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        using var doc = JsonDocument.Parse(jsonStr);
        var root = doc.RootElement;

        if (!root.TryGetProperty("choice", out var choiceProp) || !root.TryGetProperty("value", out var valueProp))
            throw new FormatException("Scale requires 'choice' and 'value'.");

        var choice = choiceProp.ValueKind == JsonValueKind.String
            ? choiceProp.GetString()
            : choiceProp.GetRawText();

        if (string.Equals(choice, "floatScale", StringComparison.OrdinalIgnoreCase)
            || string.Equals(choice, "0", StringComparison.Ordinal))
        {
            return new BacnetValue(
                BacnetApplicationTags.ContextSpecificEncoded,
                BacnetScale.FromFloat(valueProp.GetSingle()));
        }

        if (string.Equals(choice, "integerScale", StringComparison.OrdinalIgnoreCase)
            || string.Equals(choice, "1", StringComparison.Ordinal))
        {
            return new BacnetValue(
                BacnetApplicationTags.ContextSpecificEncoded,
                BacnetScale.FromInteger(valueProp.GetInt32()));
        }

        throw new FormatException($"Unknown Scale choice '{choice}'.");
    }
}

public class PrescalePropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        using var doc = JsonDocument.Parse(jsonStr);
        var root = doc.RootElement;

        if (!TryReadUnsigned(root, "multiplier", out var multiplier)
            || !TryReadUnsigned(root, "moduloDivide", out var moduloDivide))
        {
            throw new FormatException("Prescale requires 'multiplier' and 'moduloDivide'.");
        }

        return new BacnetValue(
            BacnetApplicationTags.ContextSpecificEncoded,
            new BacnetPrescale(multiplier, moduloDivide));
    }

    private static bool TryReadUnsigned(JsonElement root, string name, out uint value)
    {
        value = 0;
        if (!root.TryGetProperty(name, out var prop))
            return false;

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetUInt32(out value))
            return true;

        return prop.ValueKind == JsonValueKind.String && uint.TryParse(prop.GetString(), out value);
    }
}

public class AccumulatorRecordPropertyParser : IPropertyValueParser
{
    public BacnetValue Parse(BacnetPropertyBase property, string jsonStr)
    {
        using var doc = JsonDocument.Parse(jsonStr);
        var root = doc.RootElement;

        var timestamp = BacnetAccumulatorRecord.StartingUninitialized.Timestamp;
        if (root.TryGetProperty("timestamp", out var tsProp)
            && tsProp.ValueKind == JsonValueKind.String
            && DateTime.TryParse(tsProp.GetString(), out var parsed))
        {
            timestamp = BacnetDateTime.FromDateTime(parsed);
        }

        uint presentValue = ReadUnsigned(root, "presentValue");
        uint accumulatedValue = ReadUnsigned(root, "accumulatedValue");
        var status = BacnetAccumulatorStatus.Starting;
        if (root.TryGetProperty("accumulatorStatus", out var statusProp))
        {
            var statusText = statusProp.ValueKind == JsonValueKind.String
                ? statusProp.GetString()
                : statusProp.GetRawText();
            if (!Enum.TryParse(statusText, true, out status)
                && uint.TryParse(statusText, out var numeric))
            {
                status = (BacnetAccumulatorStatus)numeric;
            }
        }

        return new BacnetValue(
            BacnetApplicationTags.ContextSpecificEncoded,
            new BacnetAccumulatorRecord(timestamp, presentValue, accumulatedValue, status));
    }

    private static uint ReadUnsigned(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var prop))
            return 0;
        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetUInt32(out var n))
            return n;
        return prop.ValueKind == JsonValueKind.String && uint.TryParse(prop.GetString(), out var parsed)
            ? parsed
            : 0;
    }
}
