using System;
using System.Linq;
using Bacnet.Core;
using Bacnet.Client.Database.Behaviours;

namespace Bacnet.Client.Database;

/// <summary>The object types implemented by this library.</summary>
public class BacnetObjectFactory : IBacnetObjectFactory
{
    /// <summary>True for the object types this factory implements (and the primitive value types).</summary>
    public static bool IsImplemented(BacnetObjectType type) => type switch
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
    /// <summary>Names of the implemented object types.</summary>
    public static string[] GetImplementedTypeNames() =>
        Enum.GetNames<BacnetObjectType>()
            .Where(name => Enum.TryParse<BacnetObjectType>(name, out var type) && IsImplemented(type))
            .ToArray();
    /// <inheritdoc />
    public virtual bool IsSupported(BacnetObjectType type) => IsImplemented(type);
    /// <inheritdoc />
    public virtual bool CanCreate(BacnetObjectType type) => type != BacnetObjectType.Device && IsSupported(type);
    /// <inheritdoc />    /// <inheritdoc />
    public BacnetObjectBase CreateObject(BacnetObjectId objectId, BacnetObjectDatabase database)
    {
        if (PrimitiveValueCatalog.TryGet(objectId.Type, out var spec))
            return new PrimitiveValueObject(objectId, spec);

        return objectId.Type switch
        {
            BacnetObjectType.Device => new DeviceObject(objectId, database, new IDeviceServiceCapability[]
            {
                new TimeSyncBehaviour(),
                new BackupRestoreBehaviour(),
                new EventNotificationBehaviour(),
                new CovBehaviour(),
                new DeviceRestartBehaviour(),
                new ObjectManagementBehaviour(),
                new DeviceCommunicationControlBehaviour(),
                new TextMessageBehaviour(),
                new WhoAmIBehaviour()
            }),
            BacnetObjectType.AnalogInput => new AnalogInputObject(objectId),
            BacnetObjectType.AnalogValue => new AnalogValueObject(objectId),
            BacnetObjectType.AnalogOutput => new AnalogOutputObject(objectId),
            BacnetObjectType.BinaryInput => new BinaryInputObject(objectId),
            BacnetObjectType.BinaryOutput => new BinaryOutputObject(objectId),
            BacnetObjectType.BinaryValue => new BinaryValueObject(objectId),
            BacnetObjectType.MultiStateInput => new MultiStateInputObject(objectId),
            BacnetObjectType.MultiStateOutput => new MultiStateOutputObject(objectId),
            BacnetObjectType.MultiStateValue => new MultiStateValueObject(objectId),
            BacnetObjectType.Schedule => new ScheduleObject(objectId, database),
            BacnetObjectType.File => new FileObject(objectId, $"File_{objectId.Instance}", "Configuration File"),
            BacnetObjectType.Calendar => new CalendarObject(objectId, database),
            BacnetObjectType.NotificationClass => new NotificationClassObject(objectId, database),
            BacnetObjectType.TrendLog => new TrendLogObject(objectId, database),
            BacnetObjectType.EventEnrollment => new EventEnrollmentObject(objectId, database),
            BacnetObjectType.Accumulator => new AccumulatorObject(objectId, database),
            BacnetObjectType.NetworkPort => new NetworkPortObject(objectId),
            _ => new BacnetObjectBase(objectId)
        };
    }
}
