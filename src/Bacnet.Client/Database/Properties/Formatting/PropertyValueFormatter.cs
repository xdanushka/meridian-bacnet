using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Client.Database.Properties.EventEnrollment;
using Bacnet.Client.Database.Properties.Trend;

namespace Bacnet.Client.Database.Properties.Formatting;

public interface IPropertyValueFormatter
{
    object? FormatValue(BacnetPropertyBase property, object? rawValue);
    IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue);
}

public class PropertyValueFormatter
{
    public static readonly PropertyValueFormatter Instance = new();
    /// <summary>
    /// Formats a value read from a remote device (no local property object). Engineering units are
    /// shown by name.
    /// </summary>
    public FormattedValueResult FormatRemote(BacnetPropertyIdentifier propertyId, BacnetValue value)
    {
        object? display = value.RawValue;
        if (propertyId == BacnetPropertyIdentifier.Units && value.RawValue is uint unit)
        {
            // The enum has gaps, so look the name up by value.
            display = Enum.GetName(typeof(BacnetEngineeringUnits), unit) ?? $"Unknown unit ({unit})";
        }
        return Format(new RemoteValueProperty(propertyId, value.Tag, value), display);
    }

    private readonly Dictionary<BacnetPropertyIdentifier, IPropertyValueFormatter> _propertyFormatters = new();
    private readonly Dictionary<BacnetApplicationTags, IPropertyValueFormatter> _tagFormatters = new();
    private readonly IPropertyValueFormatter _defaultFormatter = new DefaultPropertyFormatter();

    private PropertyValueFormatter()
    {
        // Tag-based formatters
        _tagFormatters[BacnetApplicationTags.Enumerated] = new EnumPropertyFormatter();
        _tagFormatters[BacnetApplicationTags.BitString] = new BitStringPropertyFormatter();
        _tagFormatters[BacnetApplicationTags.Boolean] = new BooleanPropertyFormatter();

        // Property-specific custom formatters
        _propertyFormatters[BacnetPropertyIdentifier.ProtocolObjectTypesSupported] = new ProtocolObjectTypesSupportedFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.ProtocolServicesSupported] = new ProtocolServicesSupportedFormatter();
        
        // Complex formatters
        _propertyFormatters[BacnetPropertyIdentifier.WeeklySchedule] = new WeeklyScheduleFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.ExceptionSchedule] = new ExceptionScheduleFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.DateList] = new DateListFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.RecipientList] = new RecipientListFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.ListOfObjectPropertyReferences] = new ListOfObjectPropertyReferencesFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.EffectivePeriod] = new EffectivePeriodFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.PriorityArray] = new PriorityArrayFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.PropertyList] = new PropertyListFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.StateText] = new StateTextFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.EventMessageTexts] = new EventMessageTextsFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.EventMessageTextsConfig] = new EventMessageTextsConfigFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.EventTimeStamps] = new EventTimeStampsFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.EventParameters] = new EventParametersFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.LogBuffer] = new LogBufferFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.LogDeviceObjectProperty] = new LogDeviceObjectPropertyFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.ObjectPropertyReference] = new LogDeviceObjectPropertyFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.DeviceAddressBinding] = new DeviceAddressBindingFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.CurrentCommandPriority] = new CurrentCommandPriorityFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.Priority] = new NCPriorityFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.EventAlgorithmInhibitRef] = new EventAlgorithmInhibitRefPropertyFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.Tags] = new TagsFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.Scale] = new ScaleFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.Prescale] = new PrescaleFormatter();
        _propertyFormatters[BacnetPropertyIdentifier.LoggingRecord] = new AccumulatorRecordFormatter();
    }

    public FormattedValueResult Format(BacnetPropertyBase property, object? rawValue)
    {
        IPropertyValueFormatter formatter = _defaultFormatter;

        if (_propertyFormatters.TryGetValue(property.PropertyId, out var propFormatter))
        {
            formatter = propFormatter;
        }
        else if (_tagFormatters.TryGetValue(property.ApplicationTag, out var tagFormatter))
        {
            formatter = tagFormatter;
        }

        var formattedValue = formatter.FormatValue(property, rawValue);
        var meta = formatter.FormatMeta(property, rawValue);

        return new FormattedValueResult(
            property.PropertyId.ToString(),
            property.PropertyType,
            property.IsArray,
            property.CanWrite(),
            formattedValue,
            meta
        );
    }
}

public class DefaultPropertyFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue == null) return null;

        var type = rawValue.GetType();
        if (type != typeof(string) && (type.IsArray || typeof(System.Collections.IEnumerable).IsAssignableFrom(type)))
        {
            var list = new List<object?>();
            foreach (var item in (System.Collections.IEnumerable)rawValue)
            {
                list.Add(FormatItemValue(item));
            }
            return list.ToArray();
        }

        return FormatItemValue(rawValue);
    }

    private object? FormatItemValue(object? val)
    {
        if (val == null) return null;

        if (val is BacnetValue bacValue)
        {
            return FormatItemValue(bacValue.RawValue);
        }

        if (val is string || val is int || val is uint || val is bool || val is float || val is double || val is decimal || val is long || val is ulong || val is short || val is ushort || val is byte)
        {
            return val;
        }

        return val.ToString();
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class EnumPropertyFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue == null) return null;
        if (property is IEnumProperty enumProp)
        {
            // If raw value is enum, we can just ToString it
            if (rawValue.GetType().IsEnum)
            {
                return rawValue.ToString();
            }
            // If it is uint, we can resolve to enum string if we have enum choices
            if (rawValue is uint uVal)
            {
                var choices = enumProp.GetChoices();
                if (uVal < choices.Length)
                {
                    return choices[uVal];
                }
            }
        }
        return rawValue.ToString();
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue)
    {
        if (property is IEnumProperty enumProp)
        {
            return new Dictionary<string, object>
            {
                { "choices", enumProp.GetChoices() }
            };
        }
        return null;
    }
}

public class BitStringPropertyFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetBitString bs)
        {
            var arr = new bool[bs.BitCount];
            for (int i = 0; i < bs.BitCount; i++)
            {
                arr[i] = bs[i];
            }
            return arr;
        }
        return null;
    }

    public virtual IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue)
    {
        if (property is IBitStringProperty bitProp)
        {
            return new Dictionary<string, object>
            {
                { "bitNames", bitProp.GetBitNames() }
            };
        }
        return null;
    }
}

public class BooleanPropertyFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue) => rawValue;
    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class ProtocolObjectTypesSupportedFormatter : BitStringPropertyFormatter
{
    public override IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue)
    {
        if (property is IBitStringProperty bitProp)
        {
            return new Dictionary<string, object>
            {
                { "bitNames", bitProp.GetBitNames() }
            };
        }
        return new Dictionary<string, object>
        {
            { "bitNames", BacnetBitStringExtensions.ToBitIndexedNames<BacnetObjectTypesSupported>(bitCount: 63) }
        };
    }
}

public class ProtocolServicesSupportedFormatter : BitStringPropertyFormatter
{
    public override IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue)
    {
        if (property is IBitStringProperty bitProp)
        {
            return new Dictionary<string, object>
            {
                { "bitNames", bitProp.GetBitNames() }
            };
        }
        return new Dictionary<string, object>
        {
            { "bitNames", BacnetBitStringExtensions.ToBitIndexedNames<BacnetServicesSupported>(bitCount: 49) }
        };
    }
}

public class WeeklyScheduleFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetDailySchedule[] weekly)
        {
            return weekly.Select(daily => daily.DaySchedule.Select(tv => new {
                time = $"{tv.Time.Hour:D2}:{tv.Time.Minute:D2}:{tv.Time.Second:D2}",
                type = tv.Value.Tag.ToString(),
                value = tv.Value.Tag == BacnetApplicationTags.BitString ? tv.Value.RawValue?.ToString() :
                        tv.Value.Tag == BacnetApplicationTags.OctetString && tv.Value.RawValue is byte[] bytes ? Convert.ToHexString(bytes) :
                        tv.Value.RawValue
            }).ToArray()).ToArray();
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class ExceptionScheduleFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetSpecialEvent[] seList)
        {
            return seList.Select(se => {
                object? periodData = null;
                int choiceVal = 0; // 0 = Date, 1 = DateRange, 2 = WeekNDay, 3 = CalendarRef

                if (se.CalendarReference.HasValue)
                {
                    choiceVal = 3;
                    periodData = new {
                        type = se.CalendarReference.Value.Type.ToString(),
                        instance = se.CalendarReference.Value.Instance
                    };
                }
                else if (se.CalendarEntry.HasValue)
                {
                    var entry = se.CalendarEntry.Value;
                    if (entry.Choice == BacnetCalendarEntryChoice.Date)
                    {
                        choiceVal = 0;
                        periodData = $"{entry.Date.YearOffset + 1900}-{entry.Date.Month:D2}-{entry.Date.Day:D2}";
                    }
                    else if (entry.Choice == BacnetCalendarEntryChoice.DateRange)
                    {
                        choiceVal = 1;
                        periodData = new {
                            start = $"{entry.DateRange.StartDate.YearOffset + 1900}-{entry.DateRange.StartDate.Month:D2}-{entry.DateRange.StartDate.Day:D2}",
                            end = $"{entry.DateRange.EndDate.YearOffset + 1900}-{entry.DateRange.EndDate.Month:D2}-{entry.DateRange.EndDate.Day:D2}"
                        };
                    }
                    else if (entry.Choice == BacnetCalendarEntryChoice.WeekNDay)
                    {
                        choiceVal = 2;
                        periodData = new {
                            month = (int)entry.WeekNDay.Month,
                            week = (int)entry.WeekNDay.WeekOfMonth,
                            dayOfWeek = (int)entry.WeekNDay.DayOfWeek
                        };
                    }
                }

                return new {
                    choice = choiceVal,
                    period = periodData,
                    priority = se.Priority,
                    timeValues = se.TimeValues.Select(tv => new {
                        time = $"{tv.Time.Hour:D2}:{tv.Time.Minute:D2}:{tv.Time.Second:D2}",
                        type = tv.Value.Tag.ToString(),
                        value = tv.Value.Tag == BacnetApplicationTags.BitString ? tv.Value.RawValue?.ToString() :
                                tv.Value.Tag == BacnetApplicationTags.OctetString && tv.Value.RawValue is byte[] bytes ? Convert.ToHexString(bytes) :
                                tv.Value.RawValue
                    }).ToArray()
                };
            }).ToArray();
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class DateListFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetCalendarEntry[] list)
        {
            return list.Select(e =>
            {
                if (e.Choice == BacnetCalendarEntryChoice.Date)
                {
                    var d = e.Date;
                    return (object)new
                    {
                        choice    = 0,
                        date      = new { yearOffset = (int)d.YearOffset, month = (int)d.Month, day = (int)d.Day, dayOfWeek = (int)d.DayOfWeek }
                    };
                }

                if (e.Choice == BacnetCalendarEntryChoice.DateRange)
                {
                    var r  = e.DateRange;
                    var sd = r.StartDate;
                    var ed = r.EndDate;
                    return (object)new
                    {
                        choice    = 1,
                        dateRange = new
                        {
                            startDate = new { yearOffset = (int)sd.YearOffset, month = (int)sd.Month, day = (int)sd.Day, dayOfWeek = (int)sd.DayOfWeek },
                            endDate   = new { yearOffset = (int)ed.YearOffset, month = (int)ed.Month, day = (int)ed.Day, dayOfWeek = (int)ed.DayOfWeek }
                        }
                    };
                }

                if (e.Choice == BacnetCalendarEntryChoice.WeekNDay)
                {
                    var w = e.WeekNDay;
                    return (object)new
                    {
                        choice   = 2,
                        weekNDay = new { month = (int)w.Month, weekOfMonth = (int)w.WeekOfMonth, dayOfWeek = (int)w.DayOfWeek }
                    };
                }

                return null;
            }).Where(item => item != null).ToArray();
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class RecipientListFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetDestination[] list)
        {
            return list.Select(d =>
            {
                var validDaysBools = new bool[d.ValidDays.BitCount];
                for (int i = 0; i < validDaysBools.Length; i++) validDaysBools[i] = d.ValidDays[i];

                var transBools = new bool[d.Transitions.BitCount];
                for (int i = 0; i < transBools.Length; i++) transBools[i] = d.Transitions[i];

                object recipientObj;
                if (d.Recipient.Choice == BacnetRecipientChoice.Device)
                {
                    recipientObj = new { choice = 0, device = d.Recipient.Device.ToString(), address = (object?)null };
                }
                else
                {
                    recipientObj = new { choice = 1, device = (string?)null, address = new { networkNumber = d.Recipient.Address.NetworkNumber, mac = Convert.ToHexString(d.Recipient.Address.GetMacBytes()) } };
                }

                return new
                {
                    validDays = validDaysBools,
                    fromTime = $"{d.FromTime.Hour:D2}:{d.FromTime.Minute:D2}:{d.FromTime.Second:D2}",
                    toTime = $"{d.ToTime.Hour:D2}:{d.ToTime.Minute:D2}:{d.ToTime.Second:D2}",
                    recipient = recipientObj,
                    processIdentifier = d.ProcessIdentifier,
                    issueConfirmedNotifications = d.IssueConfirmedNotifications,
                    transitions = transBools
                };
            }).ToArray();
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class ListOfObjectPropertyReferencesFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetDeviceObjectPropertyReference[] list)
        {
            return list.Select(r => new
            {
                deviceIdentifier = r.DeviceIdentifier?.Instance,
                objectIdentifier = new { type = (int)r.ObjectIdentifier.Type, instance = r.ObjectIdentifier.Instance },
                propertyIdentifier = new { value = (int)r.PropertyIdentifier, name = r.PropertyIdentifier.ToString() },
                propertyArrayIndex = r.PropertyArrayIndex
            }).ToArray();
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class EffectivePeriodFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetDateRange range)
        {
            return new
            {
                startDate = new
                {
                    yearOffset = range.StartDate.YearOffset,
                    month = range.StartDate.Month,
                    day = range.StartDate.Day,
                    dayOfWeek = range.StartDate.DayOfWeek
                },
                endDate = new
                {
                    yearOffset = range.EndDate.YearOffset,
                    month = range.EndDate.Month,
                    day = range.EndDate.Day,
                    dayOfWeek = range.EndDate.DayOfWeek
                }
            };
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class PriorityArrayFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetValue[] slots)
        {
            var formatted = new object?[16];
            for (int i = 0; i < 16; i++)
            {
                var val = slots[i];
                if (val.Tag == BacnetApplicationTags.Null || val.RawValue == null)
                {
                    formatted[i] = null;
                }
                else
                {
                    formatted[i] = val.RawValue?.ToString();
                }
            }
            return formatted;
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class PropertyListFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetPropertyIdentifier[] ids)
        {
            return ids.Select(id => id.ToString()).ToArray();
        }
        return rawValue?.ToString();
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class StateTextFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is string[] strings)
            return strings;

        if (rawValue is BacnetValue[] values)
            return values.Select(v => v.RawValue?.ToString() ?? string.Empty).ToArray();

        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class EventMessageTextsFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue) => rawValue;
    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class EventMessageTextsConfigFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue) => rawValue;
    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class EventTimeStampsFormatter : IPropertyValueFormatter
{
    private static readonly string[] SlotNames = { "OffNormal", "Fault", "Normal" };

    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetDateTime[] timestamps)
        {
            return timestamps.Select(dt => dt.ToString()).ToArray();
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue)
    {
        return new Dictionary<string, object>
        {
            { "slotNames", SlotNames }
        };
    }
}

public class EventParametersFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetEventParameter _value)
        {
            switch (_value)
            {
                case BacnetEventParameter.OutOfRange p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        lowLimit = p.LowLimit,
                        highLimit = p.HighLimit,
                        deadband = p.Deadband
                    };
                case BacnetEventParameter.FloatingLimit p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        lowDiffLimit = p.LowDiffLimit,
                        highDiffLimit = p.HighDiffLimit,
                        deadband = p.Deadband,
                        setpointReference = new
                        {
                            deviceIdentifier = p.SetpointReference.DeviceIdentifier?.ToString(),
                            objectIdentifier = p.SetpointReference.ObjectIdentifier.ToString(),
                            propertyIdentifier = p.SetpointReference.PropertyIdentifier.ToString(),
                            propertyArrayIndex = p.SetpointReference.PropertyArrayIndex
                        }
                    };
                case BacnetEventParameter.CommandFailure p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        feedbackPropertyReference = new
                        {
                            deviceIdentifier = p.FeedbackPropertyReference.DeviceIdentifier?.ToString(),
                            objectIdentifier = p.FeedbackPropertyReference.ObjectIdentifier.ToString(),
                            propertyIdentifier = p.FeedbackPropertyReference.PropertyIdentifier.ToString(),
                            propertyArrayIndex = p.FeedbackPropertyReference.PropertyArrayIndex
                        }
                    };
                case BacnetEventParameter.ChangeOfState p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        listOfValues = p.ListOfValues.ToArray().Select(v => v.ToString()).ToArray()
                    };
                case BacnetEventParameter.ChangeOfBitstring p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        bitmask = p.Bitmask.ToString(),
                        listOfBitstringValues = p.ListOfBitstringValues.ToArray().Select(v => v.ToString()).ToArray()
                    };
                case BacnetEventParameter.ChangeOfValue p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        isBitmask = p.Criteria.IsBitmask,
                        bitmask = p.Criteria.IsBitmask ? p.Criteria.Bitmask.ToString() : null,
                        referencedPropertyIncrement = p.Criteria.IsBitmask ? 0f : p.Criteria.ReferencedPropertyIncrement
                    };
                case BacnetEventParameter.BufferReady p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        notificationThreshold = p.NotificationThreshold,
                        previousNotificationCount = p.PreviousNotificationCount
                    };
                case BacnetEventParameter.UnsignedRange p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        lowLimit = p.LowLimit,
                        highLimit = p.HighLimit
                    };
                case BacnetEventParameter.DoubleOutOfRange p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        lowLimit = p.LowLimit,
                        highLimit = p.HighLimit,
                        deadband = p.Deadband
                    };
                case BacnetEventParameter.SignedOutOfRange p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        lowLimit = p.LowLimit,
                        highLimit = p.HighLimit,
                        deadband = p.Deadband
                    };
                case BacnetEventParameter.UnsignedOutOfRange p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        lowLimit = p.LowLimit,
                        highLimit = p.HighLimit,
                        deadband = p.Deadband
                    };
                case BacnetEventParameter.ChangeOfLifeSafety p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        listOfLifeSafetyAlarmValues = p.ListOfLifeSafetyAlarmValues.ToArray().Select(v => v.ToString()).ToArray(),
                        listOfAlarmValues = p.ListOfAlarmValues.ToArray().Select(v => v.ToString()).ToArray(),
                        modePropertyReference = new
                        {
                            deviceIdentifier = p.ModePropertyReference.DeviceIdentifier?.ToString(),
                            objectIdentifier = p.ModePropertyReference.ObjectIdentifier.ToString(),
                            propertyIdentifier = p.ModePropertyReference.PropertyIdentifier.ToString(),
                            propertyArrayIndex = p.ModePropertyReference.PropertyArrayIndex
                        }
                    };
                case BacnetEventParameter.ChangeOfTimer p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        alarmValues = p.AlarmValues.ToArray().Select(v => v.ToString()).ToArray(),
                        updateTimeReference = new
                        {
                            deviceIdentifier = p.UpdateTimeReference.DeviceIdentifier?.ToString(),
                            objectIdentifier = p.UpdateTimeReference.ObjectIdentifier.ToString(),
                            propertyIdentifier = p.UpdateTimeReference.PropertyIdentifier.ToString(),
                            propertyArrayIndex = p.UpdateTimeReference.PropertyArrayIndex
                        }
                    };
                case BacnetEventParameter.ChangeOfCharacterstring p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        listOfAlarmValues = p.ListOfAlarmValues.ToArray()
                    };
                case BacnetEventParameter.ChangeOfStatusFlags p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay,
                        selectedFlags = p.SelectedFlags.ToString()
                    };
                case BacnetEventParameter.ChangeOfDiscreteValue p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        timeDelay = p.TimeDelay
                    };
                case BacnetEventParameter.NoneParameter:
                    return new
                    {
                        choice = (int)BacnetEventParameterChoice.None,
                        choiceName = BacnetEventParameterChoice.None.ToString()
                    };
                case BacnetEventParameter.AccessEvent p:
                    return new
                    {
                        choice = (int)p.Choice,
                        choiceName = p.Choice.ToString(),
                        listOfAccessEvents = p.ListOfAccessEvents.ToArray().Select(e => e.ToString()).ToArray(),
                        accessEventTimeReference = new
                        {
                            deviceIdentifier = p.AccessEventTimeReference.DeviceIdentifier?.ToString(),
                            objectIdentifier = p.AccessEventTimeReference.ObjectIdentifier.ToString(),
                            propertyIdentifier = p.AccessEventTimeReference.PropertyIdentifier.ToString(),
                            propertyArrayIndex = p.AccessEventTimeReference.PropertyArrayIndex
                        }
                    };
            }
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class LogBufferFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is IEnumerable<BacnetLogRecord> records)
        {
            return records.Select(r => new
            {
                timestamp = r.Timestamp.ToString(),
                value = r.Value?.RawValue,
                logStatus = r.LogStatus?.ToString(),
                statusFlags = r.StatusFlags.ToString()
            }).ToArray();
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class LogDeviceObjectPropertyFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetDeviceObjectPropertyReference _value)
        {
            return new
            {
                deviceIdentifier = _value.DeviceIdentifier?.ToString(),
                objectIdentifier = _value.ObjectIdentifier.ToString(),
                propertyIdentifier = _value.PropertyIdentifier.ToString(),
                propertyArrayIndex = _value.PropertyArrayIndex
            };
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class DeviceAddressBindingFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is IEnumerable<BacnetAddressBinding> bindings)
        {
            var result = new List<string>();
            foreach (var b in bindings)
                result.Add($"{b.DeviceIdentifier.Instance}:{b.DeviceAddress}");
            return result.ToArray();
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class CurrentCommandPriorityFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (property is CurrentCommandPriorityProperty ccpProp)
        {
            var value = ccpProp.Value;
            if (value.IsNull) return "Null";
            return value.Value is >= 1 and <= 16
                ? $"Priority {value.Value}"
                : value.Value.ToString();
        }
        return rawValue?.ToString();
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class NCPriorityFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        return rawValue; // rawValue is uint[]
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class EventAlgorithmInhibitRefPropertyFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (property is EventAlgorithmInhibitRefProperty prop)
        {
            var value = prop.Value;
            return new
            {
                objectIdentifier   = value.ObjectIdentifier.ToString(),
                propertyIdentifier = value.PropertyIdentifier.ToString(),
                propertyArrayIndex = value.PropertyArrayIndex,
                isInitialized      = prop.IsInitialized
            };
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class TagsFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is BacnetNameValue[] array)
        {
            return array.Select(nv => new
            {
                name = nv.Name,
                value = nv.Value?.RawValue?.ToString()
            }).ToArray();
        }
        return null;
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class ScaleFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is not BacnetScale scale)
            return null;

        return new Dictionary<string, object>
        {
            ["choice"] = scale.Choice == BacnetScaleChoice.FloatScale ? "floatScale" : "integerScale",
            ["value"] = scale.Choice == BacnetScaleChoice.FloatScale
                ? scale.FloatScale
                : scale.IntegerScale
        };
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class PrescaleFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is not BacnetPrescale prescale)
            return null;

        return new Dictionary<string, object>
        {
            ["multiplier"] = prescale.Multiplier,
            ["moduloDivide"] = prescale.ModuloDivide
        };
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}

public class AccumulatorRecordFormatter : IPropertyValueFormatter
{
    public object? FormatValue(BacnetPropertyBase property, object? rawValue)
    {
        if (rawValue is not BacnetAccumulatorRecord record)
            return null;

        return new Dictionary<string, object?>
        {
            ["timestamp"] = record.Timestamp.IsUnspecified ? null : record.Timestamp.ToString(),
            ["presentValue"] = record.PresentValue,
            ["accumulatedValue"] = record.AccumulatedValue,
            ["accumulatorStatus"] = record.AccumulatorStatus.ToString()
        };
    }

    public IReadOnlyDictionary<string, object>? FormatMeta(BacnetPropertyBase property, object? rawValue) => null;
}



