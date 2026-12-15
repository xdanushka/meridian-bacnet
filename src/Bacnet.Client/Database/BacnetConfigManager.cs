using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Collections.Generic;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.EventEnrollment;
using Bacnet.Client.Database.Properties.Trend;
using Bacnet.Client.Database.Properties.IntrinsicReporting;
using Bacnet.Client.Database.Properties.Formatting;

namespace Bacnet.Client.Database;

/// <summary>
/// Represents the persisted configuration file structure.
/// Contains only the BACnet object database — device connection
/// settings (IP, Port, Device ID) are provided at startup from the UI.
/// </summary>
public class BacnetFullConfig
{
    public List<BacnetObjectConfig> Objects { get; set; } = new();
}

public class BacnetObjectConfig
{
    public string Type { get; set; } = "";
    public uint Instance { get; set; } = 1;
    public Dictionary<string, object> Properties { get; set; } = new();
}

public static class BacnetConfigManager
{
    /// <summary>Where save and load problems are reported. Default: nowhere.</summary>
    public static Microsoft.Extensions.Logging.ILogger Logger { get; set; } = Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;
    private static readonly object _fileLock = new();

    public static byte[] ExportToBytes(BacnetObjectDatabase database)
    {
        var fullConfig = new BacnetFullConfig
        {
            Objects = ExportObjects(database)
        };

        return JsonSerializer.SerializeToUtf8Bytes(
            fullConfig,
            new JsonSerializerOptions { WriteIndented = true });
    }

    public static List<BacnetObjectConfig> ImportFromBytes(byte[] bytes)
    {
        var config = JsonSerializer.Deserialize<BacnetFullConfig>(bytes);
        return config?.Objects ?? new List<BacnetObjectConfig>();
    }

    public static List<BacnetObjectConfig> ExportObjects(BacnetObjectDatabase database)
    {
        var objectsConfig = new List<BacnetObjectConfig>();
        foreach (var obj in database.GetAllObjects())
        {
            if (obj.ObjectId.Type == BacnetObjectType.Device)
            {
                continue;
            }

            var objConfig = new BacnetObjectConfig
            {
                Type = obj.ObjectId.Type.ToString(),
                Instance = obj.ObjectId.Instance,
                Properties = new Dictionary<string, object>()
            };

            foreach (var prop in obj.GetAllProperties())
            {
                var propId = prop.Key;
                if (propId == BacnetPropertyIdentifier.ObjectIdentifier ||
                    propId == BacnetPropertyIdentifier.ObjectType ||
                    propId == BacnetPropertyIdentifier.PropertyList ||
                    propId == BacnetPropertyIdentifier.ObjectList ||
                    propId == BacnetPropertyIdentifier.LogBuffer ||
                    propId == BacnetPropertyIdentifier.EventTimeStamps ||
                    propId == BacnetPropertyIdentifier.EventMessageTexts)
                {
                    continue;
                }

                var propInstance = obj.GetProperty(propId);
                if (propInstance == null) continue;

                SerializeProperty(obj, objConfig, propId, propInstance);
            }

            objectsConfig.Add(objConfig);
        }

        return objectsConfig;
    }

    public static void SaveConfig(string filePath, BacnetObjectDatabase database)
    {
        lock (_fileLock)
        {
            try
            {
                var fullConfig = new BacnetFullConfig
                {
                    Objects = ExportObjects(database)
                };

                var options = new JsonSerializerOptions { WriteIndented = true };
                var json = JsonSerializer.Serialize(fullConfig, options);
                
                var directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(filePath, json);
            }
            catch (Exception ex)
            {
                Microsoft.Extensions.Logging.LoggerExtensions.LogError(Logger, ex, "Error saving configuration to {FilePath}", filePath);
            }
        }
    }

    private static readonly HashSet<BacnetPropertyIdentifier> FormattedComplexProperties = new()
    {
        BacnetPropertyIdentifier.WeeklySchedule,
        BacnetPropertyIdentifier.ExceptionSchedule,
        BacnetPropertyIdentifier.DateList,
        BacnetPropertyIdentifier.RecipientList,
        BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
        BacnetPropertyIdentifier.EffectivePeriod,
        BacnetPropertyIdentifier.Priority,
        BacnetPropertyIdentifier.EventParameters,
        BacnetPropertyIdentifier.EventAlgorithmInhibitRef,
        BacnetPropertyIdentifier.LogDeviceObjectProperty,
        BacnetPropertyIdentifier.ObjectPropertyReference,
        BacnetPropertyIdentifier.DeviceAddressBinding,
        BacnetPropertyIdentifier.Scale,
        BacnetPropertyIdentifier.Prescale,
        BacnetPropertyIdentifier.LoggingRecord
    };

    private static readonly HashSet<BacnetPropertyIdentifier> ParsedComplexProperties = new()
    {
        BacnetPropertyIdentifier.WeeklySchedule,
        BacnetPropertyIdentifier.ExceptionSchedule,
        BacnetPropertyIdentifier.DateList,
        BacnetPropertyIdentifier.RecipientList,
        BacnetPropertyIdentifier.ListOfObjectPropertyReferences,
        BacnetPropertyIdentifier.EffectivePeriod,
        BacnetPropertyIdentifier.Priority,
        BacnetPropertyIdentifier.EventAlgorithmInhibitRef,
        BacnetPropertyIdentifier.Scale,
        BacnetPropertyIdentifier.Prescale,
        BacnetPropertyIdentifier.LoggingRecord
    };

    private static void SerializeProperty(
        BacnetObjectBase obj,
        BacnetObjectConfig objConfig,
        BacnetPropertyIdentifier propId,
        BacnetPropertyBase propInstance)
    {
        if (propId == BacnetPropertyIdentifier.PriorityArray && propInstance is PriorityArrayProperty paProp)
        {
            var slots = paProp.Slots.Select(s => s.Tag == BacnetApplicationTags.Null ? null : s.RawValue).ToArray();
            objConfig.Properties[propId.ToString()] = slots;
        }
        else if (propId == BacnetPropertyIdentifier.StateText && propInstance is StateTextProperty stProp)
        {
            objConfig.Properties[propId.ToString()] = stProp.Value;
        }
        else if (propId == BacnetPropertyIdentifier.ActionText && propInstance is SimpleBacnetProperty<string[]> atProp)
        {
            objConfig.Properties[propId.ToString()] = atProp.Value;
        }
        else if (propId == BacnetPropertyIdentifier.Action && propInstance is ActionProperty actionProp)
        {
            var actionListsJson = new List<List<Dictionary<string, object>>>();
            foreach (var list in actionProp.Value)
            {
                var listJson = new List<Dictionary<string, object>>();
                foreach (var cmd in list.Commands)
                {
                    var cmdJson = new Dictionary<string, object>
                    {
                        ["ObjectIdentifier"] = cmd.ObjectIdentifier.ToString(),
                        ["PropertyIdentifier"] = cmd.PropertyIdentifier.ToString(),
                        ["PropertyValue"] = cmd.PropertyValue.RawValue ?? "",
                        ["QuitOnFailure"] = cmd.QuitOnFailure,
                        ["WriteSuccessful"] = cmd.WriteSuccessful
                    };
                    if (cmd.DeviceIdentifier.HasValue)
                    {
                        cmdJson["DeviceIdentifier"] = cmd.DeviceIdentifier.Value.ToString();
                    }
                    if (cmd.PropertyArrayIndex.HasValue)
                    {
                        cmdJson["PropertyArrayIndex"] = cmd.PropertyArrayIndex.Value;
                    }
                    if (cmd.Priority.HasValue && cmd.Priority.Value != BacnetPriority.None)
                    {
                        cmdJson["Priority"] = (uint)cmd.Priority.Value;
                    }
                    if (cmd.PostDelay.HasValue)
                    {
                        cmdJson["PostDelay"] = cmd.PostDelay.Value;
                    }
                    listJson.Add(cmdJson);
                }
                actionListsJson.Add(listJson);
            }
            objConfig.Properties[propId.ToString()] = actionListsJson;
        }
        else if (propId == BacnetPropertyIdentifier.EventMessageTextsConfig && propInstance is EventMessageTextsConfigProperty emtcProp)
        {
            objConfig.Properties[propId.ToString()] = emtcProp.Templates;
        }
        else if (propId == BacnetPropertyIdentifier.AlarmValues && propInstance is AlarmValuesProperty avsProp)
        {
            objConfig.Properties[propId.ToString()] = avsProp.Values.ToArray();
        }
        else if (propId == BacnetPropertyIdentifier.Tags && propInstance is TagsProperty tagsProp)
        {
            objConfig.Properties[propId.ToString()] = tagsProp.Value.Select(nv => nv.ToString()).ToArray();
        }
        else if (FormattedComplexProperties.Contains(propId))
        {
            var formatted = PropertyValueFormatter.Instance.Format(propInstance, propInstance.GetValue().RawValue);
            if (formatted.Value != null)
            {
                objConfig.Properties[propId.ToString()] = formatted.Value;
            }
        }
        else if (propInstance.ApplicationTag == BacnetApplicationTags.Enumerated)
        {
            var val = propInstance.GetValue().RawValue;
            if (val != null)
            {
                var enumName = GetEnumName(propId, Convert.ToUInt32(val));
                objConfig.Properties[propId.ToString()] = enumName;
            }
        }
        else
        {
            var val = propInstance.GetValue().RawValue;
            if (val != null)
            {
                if (val is BacnetBitString bs)
                {
                    objConfig.Properties[propId.ToString()] = bs.ToString();
                }
                else
                {
                    objConfig.Properties[propId.ToString()] = val;
                }
            }
        }
    }

    public static List<BacnetObjectConfig>? TryLoadObjectsFromFile(string filePath)
    {
        lock (_fileLock)
        {
            if (!File.Exists(filePath))
            {
                return null;
            }

            var jsonText = File.ReadAllText(filePath);
            var config = JsonSerializer.Deserialize<BacnetFullConfig>(jsonText);
            return config?.Objects;
        }
    }

    public static void WriteObjectsToFile(string filePath, IReadOnlyList<BacnetObjectConfig> objects)
    {
        lock (_fileLock)
        {
            var fullConfig = new BacnetFullConfig
            {
                Objects = objects.ToList()
            };

            var options = new JsonSerializerOptions { WriteIndented = true };
            var json = JsonSerializer.Serialize(fullConfig, options);

            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(filePath, json);
        }
    }

    /// <summary>
    /// Loads objects from the config file into the database.
    /// Device connection settings are provided externally (from the UI),
    /// not read from the config file.
    /// </summary>
    public static void LoadConfig(string filePath, BacnetObjectDatabase database, uint deviceId, string deviceName, string deviceDescription)
    {
        lock (_fileLock)
        {
            if (!File.Exists(filePath))
            {
                var defaultConfig = GetDefaultConfig();
                var options = new JsonSerializerOptions { WriteIndented = true };
                var json = JsonSerializer.Serialize(defaultConfig, options);
                
                var directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(filePath, json);
            }

            var jsonText = File.ReadAllText(filePath);
            var config = JsonSerializer.Deserialize<BacnetFullConfig>(jsonText);
            if (config == null)
            {
                throw new InvalidOperationException("Invalid configuration file.");
            }

            ImportObjects(database, config.Objects ?? new List<BacnetObjectConfig>(), deviceId, deviceName, deviceDescription, mergeDefaults: true);
        }
    }

    public static void ImportObjects(
        BacnetObjectDatabase database,
        List<BacnetObjectConfig> objects,
        uint deviceId,
        string deviceName,
        string deviceDescription,
        bool mergeDefaults = false)
    {
        lock (_fileLock)
        {
            if (mergeDefaults)
            {
                var defaultObjects = GetDefaultConfig().Objects;
                foreach (var defObj in defaultObjects)
                {
                    if (!objects.Any(o => string.Equals(o.Type, defObj.Type, StringComparison.OrdinalIgnoreCase) && o.Instance == defObj.Instance))
                    {
                        objects.Add(defObj);
                    }
                }
            }

            database.Clear();

            database.AddOrUpdateObject(new BacnetObjectId(BacnetObjectType.Device, deviceId), deviceName, deviceDescription);

            foreach (var objConfig in objects)
            {
                if (!Enum.TryParse<BacnetObjectType>(objConfig.Type, out var objType))
                {
                    continue;
                }

                if (!database.ObjectFactory.IsSupported(objType))
                {
                    continue;
                }

                var objId = new BacnetObjectId(objType, objConfig.Instance);
                
                string name = "";
                string desc = "";

                if (objConfig.Properties.TryGetValue("ObjectName", out var nameVal))
                {
                    name = GetJsonStringValue(nameVal);
                }
                if (objConfig.Properties.TryGetValue("Description", out var descVal))
                {
                    desc = GetJsonStringValue(descVal);
                }

                database.AddOrUpdateObject(objId, name, desc);
                var obj = database.GetObject(objId);
                if (obj == null) continue;

                ApplyObjectProperties(obj, objConfig);
            }
        }
    }

    private static void ApplyObjectProperties(BacnetObjectBase obj, BacnetObjectConfig objConfig)
    {
        foreach (var pair in objConfig.Properties)
        {
            if (!Enum.TryParse<BacnetPropertyIdentifier>(pair.Key, out var propId))
            {
                continue;
            }

            if (propId == BacnetPropertyIdentifier.ObjectName || 
                propId == BacnetPropertyIdentifier.Description ||
                propId == BacnetPropertyIdentifier.EventTimeStamps ||
                propId == BacnetPropertyIdentifier.EventMessageTexts)
            {
                continue;
            }

            var prop = obj.GetProperty(propId);
            if (prop == null) continue;

            try
            {
                ApplyPropertyValue(obj, propId, prop, pair.Value);
            }
            catch (Exception ex)
            {
                Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(Logger, ex, "Skipped property {Property} on {Object}", propId, obj.ObjectId);
            }
        }
    }

    private static void ApplyPropertyValue(
        BacnetObjectBase obj,
        BacnetPropertyIdentifier propId,
        BacnetPropertyBase prop,
        object pairValue)
    {
        if (propId == BacnetPropertyIdentifier.LogDeviceObjectProperty || propId == BacnetPropertyIdentifier.ObjectPropertyReference)
        {
            if (pairValue is JsonElement jsonElem
                && jsonElem.ValueKind == JsonValueKind.Object
                && TryParseDeviceObjectPropertyReference(jsonElem, out var refVal))
            {
                if (prop is LogDeviceObjectPropertyProperty lDopProp)
                {
                    lDopProp.SetValue(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, refVal));
                }
                else if (prop is ObjectPropertyReferenceProperty oprProp)
                {
                    oprProp.SetValue(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, refVal));
                }
            }
        }
        else if (propId == BacnetPropertyIdentifier.EventParameters && prop is EventParametersProperty epProp)
        {
            if (pairValue is JsonElement jsonElem)
            {
                if (jsonElem.TryGetProperty("choice", out _) || jsonElem.TryGetProperty("Choice", out _))
                {
                    var parser = new EventParametersPropertyParser();
                    epProp.SetValue(parser.Parse(epProp, jsonElem.GetRawText()));
                }
                else if ((jsonElem.TryGetProperty("LowLimit", out var lowElem) || jsonElem.TryGetProperty("lowLimit", out lowElem))
                    && (jsonElem.TryGetProperty("HighLimit", out var highElem) || jsonElem.TryGetProperty("highLimit", out highElem)))
                {
                    var timeDelay = jsonElem.TryGetProperty("TimeDelay", out var tdElem) || jsonElem.TryGetProperty("timeDelay", out tdElem)
                        ? tdElem.GetUInt32()
                        : 10;
                    var deadband = jsonElem.TryGetProperty("Deadband", out var dbElem) || jsonElem.TryGetProperty("deadband", out dbElem)
                        ? dbElem.GetSingle()
                        : 0f;
                    var oorParams = new BacnetEventParameter.OutOfRange(
                        timeDelay,
                        lowElem.GetSingle(),
                        highElem.GetSingle(),
                        deadband);
                    epProp.SetValue(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, oorParams));
                }
            }
        }
        else if (propId == BacnetPropertyIdentifier.PriorityArray && prop is PriorityArrayProperty paProp)
        {
            if (pairValue is JsonElement arrayElem && arrayElem.ValueKind == JsonValueKind.Array)
            {
                var slots = new BacnetValue[16];
                int i = 0;
                foreach (var item in arrayElem.EnumerateArray())
                {
                    if (i >= 16) break;
                    if (item.ValueKind == JsonValueKind.Null)
                    {
                        slots[i] = BacnetValue.Null;
                    }
                    else
                    {
                        var pvProp = obj.GetProperty(BacnetPropertyIdentifier.PresentValue);
                        var tag = pvProp?.ApplicationTag ?? BacnetApplicationTags.Real;
                        slots[i] = ConvertJsonElementToBacnetValue(item, tag);
                    }
                    i++;
                }
                for (; i < 16; i++)
                {
                    slots[i] = BacnetValue.Null;
                }
                paProp.SetValue(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, slots));
            }
        }
        else if (propId == BacnetPropertyIdentifier.StateText && prop is StateTextProperty stProp)
        {
            if (pairValue is JsonElement arrayElem && arrayElem.ValueKind == JsonValueKind.Array)
            {
                var list = arrayElem.EnumerateArray().Select(item => item.GetString() ?? "").ToArray();
                stProp.SetValue(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, list.Select(BacnetValue.FromString).ToArray()));
            }
        }
        else if (propId == BacnetPropertyIdentifier.ActionText && prop is SimpleBacnetProperty<string[]> atProp)
        {
            if (pairValue is JsonElement arrayElem && arrayElem.ValueKind == JsonValueKind.Array)
            {
                var list = arrayElem.EnumerateArray().Select(item => item.GetString() ?? "").ToArray();
                atProp.SetValue(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, list));
            }
        }
        else if (propId == BacnetPropertyIdentifier.EventMessageTextsConfig && prop is EventMessageTextsConfigProperty emtcProp)
        {
            if (pairValue is JsonElement arrayElem && arrayElem.ValueKind == JsonValueKind.Array)
            {
                var list = arrayElem.EnumerateArray().Select(item => item.GetString() ?? "").ToArray();
                emtcProp.SetValue(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, list));
            }
        }
        else if (propId == BacnetPropertyIdentifier.AlarmValues && prop is AlarmValuesProperty avsProp)
        {
            if (pairValue is JsonElement arrayElem && arrayElem.ValueKind == JsonValueKind.Array)
            {
                var list = arrayElem.EnumerateArray().Select(item => item.GetUInt32()).ToArray();
                avsProp.SetValue(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, list));
            }
        }
        else if (propId == BacnetPropertyIdentifier.Action && prop is ActionProperty actionProp)
        {
            if (pairValue is JsonElement arrayElem && arrayElem.ValueKind == JsonValueKind.Array)
            {
                var actionLists = new List<BacnetActionList>();
                foreach (var listElem in arrayElem.EnumerateArray())
                {
                    var commands = new List<BacnetActionCommand>();
                    if (listElem.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var cmdElem in listElem.EnumerateArray())
                        {
                            if (cmdElem.ValueKind == JsonValueKind.Object)
                            {
                                if (!cmdElem.TryGetProperty("ObjectIdentifier", out var objIdElem)
                                    || !cmdElem.TryGetProperty("PropertyIdentifier", out var propIdElem)
                                    || !cmdElem.TryGetProperty("QuitOnFailure", out var quitElem)
                                    || !cmdElem.TryGetProperty("WriteSuccessful", out var successElem)
                                    || !cmdElem.TryGetProperty("PropertyValue", out var valElem))
                                {
                                    continue;
                                }

                                var objIdStr = objIdElem.GetString();
                                var propIdStr = propIdElem.GetString();
                                if (string.IsNullOrWhiteSpace(objIdStr) || string.IsNullOrWhiteSpace(propIdStr))
                                {
                                    continue;
                                }

                                var targetObjId = ParseObjectId(objIdStr);
                                var cmdPropId = Enum.Parse<BacnetPropertyIdentifier>(propIdStr);
                                
                                BacnetObjectId? devId = null;
                                if (cmdElem.TryGetProperty("DeviceIdentifier", out var devElem) && devElem.ValueKind == JsonValueKind.String)
                                {
                                    devId = ParseObjectId(devElem.GetString()!);
                                }

                                uint? arrIdx = null;
                                if (cmdElem.TryGetProperty("PropertyArrayIndex", out var arrElem) && arrElem.ValueKind == JsonValueKind.Number)
                                {
                                    arrIdx = arrElem.GetUInt32();
                                }

                                BacnetPriority? prio = null;
                                if (cmdElem.TryGetProperty("Priority", out var prioElem) && prioElem.ValueKind == JsonValueKind.Number)
                                {
                                    prio = (BacnetPriority)prioElem.GetByte();
                                }

                                uint? delay = null;
                                if (cmdElem.TryGetProperty("PostDelay", out var delayElem) && delayElem.ValueKind == JsonValueKind.Number)
                                {
                                    delay = delayElem.GetUInt32();
                                }

                                var quit = quitElem.GetBoolean();
                                var success = successElem.GetBoolean();

                                BacnetValue propVal = ConvertJsonElementToBacnetValue(valElem, BacnetApplicationTags.CharacterString);
                                if (valElem.ValueKind == JsonValueKind.Number)
                                {
                                    propVal = BacnetValue.FromReal(valElem.GetSingle());
                                }
                                else if (valElem.ValueKind == JsonValueKind.True || valElem.ValueKind == JsonValueKind.False)
                                {
                                    propVal = BacnetValue.FromBoolean(valElem.GetBoolean());
                                }
                                else if (valElem.ValueKind == JsonValueKind.String)
                                {
                                    var str = valElem.GetString()!;
                                    if (TryParseObjectId(str, out var parsedOid))
                                    {
                                        propVal = BacnetValue.FromObjectId(parsedOid);
                                    }
                                    else
                                    {
                                        propVal = BacnetValue.FromString(str);
                                    }
                                }

                                var cmd = new BacnetActionCommand(targetObjId, cmdPropId, propVal, quit, success, devId, arrIdx, prio, delay);
                                commands.Add(cmd);
                            }
                        }
                    }
                    actionLists.Add(new BacnetActionList(commands.ToArray()));
                }
                actionProp.SetValue(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, actionLists.ToArray()));
            }
        }
        else if (propId == BacnetPropertyIdentifier.Tags && prop is TagsProperty tagsProp)
        {
            if (pairValue is JsonElement arrayElem && arrayElem.ValueKind == JsonValueKind.Array)
            {
                var list = arrayElem.EnumerateArray().Select(item => item.GetString() ?? "").ToArray();
                tagsProp.SetValue(new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, list.Select(BacnetValue.FromString).ToArray()));
            }
        }
        else if (ParsedComplexProperties.Contains(propId))
        {
            if (pairValue is JsonElement jsonElem)
            {
                prop.SetValue(PropertyValueParser.Instance.Parse(prop, jsonElem.GetRawText()));
            }
        }
        else if (pairValue is JsonElement jsonElem)
        {
            BacnetValue bacVal;
            if (prop.ApplicationTag == BacnetApplicationTags.Enumerated)
            {
                bacVal = ParseEnumBacnetValue(propId, jsonElem);
            }
            else
            {
                bacVal = ConvertJsonElementToBacnetValue(jsonElem, prop.ApplicationTag);
            }
            obj.SetProperty(propId, bacVal);
        }
    }

    private static string GetJsonStringValue(object valObj)
    {
        if (valObj is JsonElement elem)
        {
            return elem.GetString() ?? "";
        }
        return valObj?.ToString() ?? "";
    }

    private static bool TryParseDeviceObjectPropertyReference(
        JsonElement jsonElem,
        out BacnetDeviceObjectPropertyReference reference)
    {
        reference = default;

        try
        {
            reference = JsonBacnetParsingHelpers.ParseDeviceObjectPropertyReference(jsonElem);
            return true;
        }
        catch
        {
            // Fall through to legacy PascalCase format.
        }

        if (!jsonElem.TryGetProperty("ObjectIdentifier", out var objIdElem))
        {
            return false;
        }

        try
        {
            BacnetObjectId targetObjId;
            if (objIdElem.ValueKind == JsonValueKind.String)
            {
                targetObjId = ParseObjectId(objIdElem.GetString()!);
            }
            else if (objIdElem.ValueKind == JsonValueKind.Object)
            {
                BacnetObjectType targetType = BacnetObjectType.AnalogInput;
                if (objIdElem.TryGetProperty("Type", out var typeElem) || objIdElem.TryGetProperty("type", out typeElem))
                {
                    if (typeElem.ValueKind == JsonValueKind.Number)
                    {
                        targetType = (BacnetObjectType)typeElem.GetInt32();
                    }
                    else if (typeElem.ValueKind == JsonValueKind.String)
                    {
                        Enum.TryParse(typeElem.GetString() ?? "", out targetType);
                    }
                }

                if (!objIdElem.TryGetProperty("Instance", out var instElem) && !objIdElem.TryGetProperty("instance", out instElem))
                {
                    return false;
                }

                targetObjId = new BacnetObjectId(targetType, instElem.GetUInt32());
            }
            else
            {
                return false;
            }

            BacnetPropertyIdentifier targetPropId = BacnetPropertyIdentifier.PresentValue;
            if (jsonElem.TryGetProperty("PropertyIdentifier", out var propIdElem) || jsonElem.TryGetProperty("propertyIdentifier", out propIdElem))
            {
                if (propIdElem.ValueKind == JsonValueKind.Number)
                {
                    targetPropId = (BacnetPropertyIdentifier)propIdElem.GetInt32();
                }
                else if (propIdElem.ValueKind == JsonValueKind.String)
                {
                    Enum.TryParse(propIdElem.GetString() ?? "", out targetPropId);
                }
            }

            uint? arrayIdx = null;
            if ((jsonElem.TryGetProperty("PropertyArrayIndex", out var arrayIdxElem) || jsonElem.TryGetProperty("propertyArrayIndex", out arrayIdxElem))
                && arrayIdxElem.ValueKind == JsonValueKind.Number)
            {
                arrayIdx = arrayIdxElem.GetUInt32();
            }

            BacnetObjectId? devId = null;
            if ((jsonElem.TryGetProperty("DeviceIdentifier", out var devIdElem) || jsonElem.TryGetProperty("deviceIdentifier", out devIdElem))
                && devIdElem.ValueKind == JsonValueKind.Object)
            {
                BacnetObjectType devType = BacnetObjectType.Device;
                if (devIdElem.TryGetProperty("Type", out var devTypeElem) || devIdElem.TryGetProperty("type", out devTypeElem))
                {
                    if (devTypeElem.ValueKind == JsonValueKind.Number)
                    {
                        devType = (BacnetObjectType)devTypeElem.GetInt32();
                    }
                    else if (devTypeElem.ValueKind == JsonValueKind.String)
                    {
                        Enum.TryParse(devTypeElem.GetString() ?? "", out devType);
                    }
                }

                if (!devIdElem.TryGetProperty("Instance", out var devInstElem) && !devIdElem.TryGetProperty("instance", out devInstElem))
                {
                    return false;
                }

                devId = new BacnetObjectId(devType, devInstElem.GetUInt32());
            }

            reference = new BacnetDeviceObjectPropertyReference(devId, targetObjId, targetPropId, arrayIdx);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string GetEnumName(BacnetPropertyIdentifier propId, uint value)
    {
        switch (propId)
        {
            case BacnetPropertyIdentifier.SystemStatus:
                return Enum.GetName(typeof(BacnetDeviceStatus), value) ?? value.ToString();
            case BacnetPropertyIdentifier.Reliability:
                return Enum.GetName(typeof(BacnetReliability), value) ?? value.ToString();
            case BacnetPropertyIdentifier.Polarity:
                return Enum.GetName(typeof(BacnetPolarity), value) ?? value.ToString();
            case BacnetPropertyIdentifier.Units:
                return Enum.GetName(typeof(BacnetEngineeringUnits), value) ?? value.ToString();
            default:
                return value.ToString();
        }
    }

    private static BacnetValue ConvertJsonElementToBacnetValue(JsonElement element, BacnetApplicationTags tag)
    {
        switch (tag)
        {
            case BacnetApplicationTags.Null:
                return BacnetValue.Null;
            case BacnetApplicationTags.Boolean:
                return BacnetValue.FromBoolean(element.GetBoolean());
            case BacnetApplicationTags.UnsignedInt:
                return BacnetValue.FromUnsigned(element.GetUInt32());
            case BacnetApplicationTags.SignedInt:
                return BacnetValue.FromSigned(element.GetInt32());
            case BacnetApplicationTags.Real:
                return BacnetValue.FromReal(element.GetSingle());
            case BacnetApplicationTags.Double:
                return BacnetValue.FromDouble(element.GetDouble());
            case BacnetApplicationTags.CharacterString:
                return BacnetValue.FromString(element.GetString() ?? "");
            case BacnetApplicationTags.BitString:
                if (element.ValueKind == JsonValueKind.String)
                {
                    var str = element.GetString() ?? "";
                    if (str.StartsWith("[") && str.EndsWith("]"))
                    {
                        var bitList = new System.Collections.Generic.List<bool>();
                        for (int idx = 1; idx < str.Length - 1; idx++)
                        {
                            bitList.Add(str[idx] == '1');
                        }
                        return BacnetValue.FromBitString(BacnetBitString.FromBits(bitList.ToArray()));
                    }
                }
                // Fallback for old object format or zeroed bitstring
                return BacnetValue.FromBitString(BacnetBitString.FromBits(new[] { false, false, false, false }));
            default:
                return BacnetValue.FromString(element.ToString());
        }
    }

    private static BacnetValue ParseEnumBacnetValue(BacnetPropertyIdentifier propId, JsonElement element)
    {
        string valStr = element.ToString();
        uint val = 0;
        switch (propId)
        {
            case BacnetPropertyIdentifier.SystemStatus:
                if (Enum.TryParse<BacnetDeviceStatus>(valStr, out var status))
                    val = (uint)status;
                else
                    uint.TryParse(valStr, out val);
                break;
            case BacnetPropertyIdentifier.Reliability:
                if (Enum.TryParse<BacnetReliability>(valStr, out var reliability))
                    val = (uint)reliability;
                else
                    uint.TryParse(valStr, out val);
                break;
            case BacnetPropertyIdentifier.Polarity:
                if (Enum.TryParse<BacnetPolarity>(valStr, out var polarity))
                    val = (uint)polarity;
                else
                    uint.TryParse(valStr, out val);
                break;
            case BacnetPropertyIdentifier.Units:
                if (Enum.TryParse<BacnetEngineeringUnits>(valStr, out var units))
                    val = (uint)units;
                else
                    uint.TryParse(valStr, out val);
                break;
            default:
                uint.TryParse(valStr, out val);
                break;
        }
        return BacnetValue.FromEnumerated(val);
    }

    public static BacnetFullConfig GetDefaultConfig()
    {
        return new BacnetFullConfig
        {
            Objects = new List<BacnetObjectConfig>
            {
                // 1. Analog Input
                new BacnetObjectConfig
                {
                    Type = "AnalogInput",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "AnalogInput_1" },
                        { "Description", "Temperature Sensor" },
                        { "PresentValue", 22.5 },
                        { "OutOfService", false },
                        { "Units", "DegreesCelsius" }
                    }
                },
                // 2. Analog Output
                new BacnetObjectConfig
                {
                    Type = "AnalogOutput",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "AnalogOutput_1" },
                        { "Description", "Damper Actuator" },
                        { "RelinquishDefault", 50.0 },
                        { "OutOfService", false },
                        { "Units", "Percent" }
                    }
                },
                // 3. Analog Value
                new BacnetObjectConfig
                {
                    Type = "AnalogValue",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "AnalogValue_1" },
                        { "Description", "Temperature Setpoint" },
                        { "RelinquishDefault", 21.0 },
                        { "OutOfService", false },
                        { "Units", "DegreesCelsius" }
                    }
                },
                // 4. Binary Input
                new BacnetObjectConfig
                {
                    Type = "BinaryInput",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "BinaryInput_1" },
                        { "Description", "Motion Detector" },
                        { "PresentValue", 0 },
                        { "OutOfService", false },
                        { "ActiveText", "Motion" },
                        { "InactiveText", "No Motion" }
                    }
                },
                // 5. Binary Output
                new BacnetObjectConfig
                {
                    Type = "BinaryOutput",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "BinaryOutput_1" },
                        { "Description", "Fan Relay" },
                        { "RelinquishDefault", 0 },
                        { "OutOfService", false },
                        { "ActiveText", "On" },
                        { "InactiveText", "Off" }
                    }
                },
                // 6. Binary Value
                new BacnetObjectConfig
                {
                    Type = "BinaryValue",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "BinaryValue_1" },
                        { "Description", "Enable Switch" },
                        { "RelinquishDefault", 1 },
                        { "OutOfService", false },
                        { "ActiveText", "Enabled" },
                        { "InactiveText", "Disabled" }
                    }
                },
                // 7. MultiState Input
                new BacnetObjectConfig
                {
                    Type = "MultiStateInput",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "MultiStateInput_1" },
                        { "Description", "Fan Speed Sensor" },
                        { "PresentValue", 1 },
                        { "NumberOfStates", 3 },
                        { "StateText", new[] { "Off", "Low", "High" } },
                        { "OutOfService", false }
                    }
                },
                // 8. MultiState Output
                new BacnetObjectConfig
                {
                    Type = "MultiStateOutput",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "MultiStateOutput_1" },
                        { "Description", "Multi-state Speed Control Actuator" },
                        { "RelinquishDefault", 1 },
                        { "NumberOfStates", 3 },
                        { "StateText", new[] { "Off", "Low", "High" } },
                        { "OutOfService", false }
                    }
                },
                // 9. MultiState Value
                new BacnetObjectConfig
                {
                    Type = "MultiStateValue",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "MultiStateValue_1" },
                        { "Description", "Operating Mode Status" },
                        { "RelinquishDefault", 1 },
                        { "NumberOfStates", 3 },
                        { "StateText", new[] { "Off", "Low", "High" } },
                        { "OutOfService", false }
                    }
                },
                // 10. Schedule
                new BacnetObjectConfig
                {
                    Type = "Schedule",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "Schedule_1" },
                        { "Description", "Weekly Operational Schedule" },
                        { "OutOfService", false }
                    }
                },
                // 11. Calendar
                new BacnetObjectConfig
                {
                    Type = "Calendar",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "Calendar_1" },
                        { "Description", "Holiday Calendar" },
                        { "OutOfService", false }
                    }
                },
                // 12. NotificationClass
                new BacnetObjectConfig
                {
                    Type = "NotificationClass",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "NotificationClass_1" },
                        { "Description", "General Alarms" },
                        { "OutOfService", false }
                    }
                },
                // 13. TrendLog
                new BacnetObjectConfig
                {
                    Type = "TrendLog",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "TrendLog_1" },
                        { "Description", "AnalogInput_1 Present Value Log" },
                        { "OutOfService", false }
                    }
                },
                // 14. EventEnrollment
                new BacnetObjectConfig
                {
                    Type = "EventEnrollment",
                    Instance = 1,
                    Properties = new Dictionary<string, object>
                    {
                        { "ObjectName", "EventEnrollment_1" },
                        { "Description", "AnalogInput_1 Temperature Alarm" },
                        { "OutOfService", false }
                    }
                },
            }
        };
    }

    private static BacnetObjectId ParseObjectId(string str)
    {
        var parts = str.Split(':');
        var type = Enum.Parse<BacnetObjectType>(parts[0]);
        var inst = uint.Parse(parts[1]);
        return new BacnetObjectId(type, inst);
    }

    private static bool TryParseObjectId(string str, out BacnetObjectId oid)
    {
        oid = default;
        try
        {
            var parts = str.Split(':');
            if (parts.Length != 2) return false;
            if (!Enum.TryParse<BacnetObjectType>(parts[0], out var type)) return false;
            if (!uint.TryParse(parts[1], out var inst)) return false;
            oid = new BacnetObjectId(type, inst);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
