using Bacnet.Core;

namespace Bacnet.Client.Database;

/// <summary>
/// Object types the Meridian simulator supports in this phase.
/// </summary>
public static class SimulatorSupportedObjectTypes
{
    public static bool IsSupported(BacnetObjectType type) => type switch
    {
        BacnetObjectType.Device => true,
        BacnetObjectType.AnalogInput => true,
        BacnetObjectType.AnalogOutput => true,
        BacnetObjectType.AnalogValue => true,
        BacnetObjectType.BinaryInput => true,
        BacnetObjectType.BinaryOutput => true,
        BacnetObjectType.BinaryValue => true,
        BacnetObjectType.MultiStateInput => true,
        BacnetObjectType.MultiStateOutput => true,
        BacnetObjectType.MultiStateValue => true,
        BacnetObjectType.Schedule => true,
        BacnetObjectType.File => true,
        BacnetObjectType.Calendar => true,
        BacnetObjectType.NotificationClass => true,
        BacnetObjectType.TrendLog => true,
        BacnetObjectType.EventEnrollment => true,
        BacnetObjectType.Accumulator => true,
        _ => PrimitiveValueCatalog.TryGet(type, out _)
    };

    public static bool IsDynamicallyCreatable(BacnetObjectType type) =>
        type != BacnetObjectType.Device && IsSupported(type);

    public static string[] GetSupportedTypeNames() =>
        Enum.GetNames<BacnetObjectType>()
            .Where(name => Enum.TryParse<BacnetObjectType>(name, out var type) && IsSupported(type))
            .ToArray();
}
