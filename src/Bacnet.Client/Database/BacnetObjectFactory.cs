using Bacnet.Core;
using Bacnet.Client.Database.Behaviours;

namespace Bacnet.Client.Database;

public class BacnetObjectFactory : IBacnetObjectFactory
{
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
            BacnetObjectType.File => new FileObject(objectId, $"File_{objectId.Instance}", "Simulated Configuration File"),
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
