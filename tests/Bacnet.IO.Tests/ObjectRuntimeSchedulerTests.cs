using Bacnet.Client.Database;
using Bacnet.Client.Runtime;
using Bacnet.Core;

namespace Bacnet.IO.Tests;

public class ObjectRuntimeSchedulerTests
{
    [Fact]
    public async Task Scheduler_EvaluatesRegisteredSchedule()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var scheduler = new ObjectRuntimeScheduler(database, TimeSpan.FromMilliseconds(50));
        database.RuntimeScheduler = scheduler;

        var devId = new BacnetObjectId(BacnetObjectType.Device, 1);
        database.AddOrUpdateObject(devId, "Device");
        var device = (DeviceObject)database.GetObject(devId)!;
        device.SynchronizeTime(new DateTime(2026, 6, 1, 12, 0, 0), false);

        var scheduleId = new BacnetObjectId(BacnetObjectType.Schedule, 1);
        database.AddOrUpdateObject(scheduleId, "Schedule");
        var schedule = (ScheduleObject)database.GetObject(scheduleId)!;
        schedule.SetProperty(BacnetPropertyIdentifier.ScheduleDefault, new BacnetValue(BacnetApplicationTags.Real, 42.0f));

        scheduler.Start();
        await Task.Delay(200);
        await scheduler.StopAsync();

        Assert.Equal(42.0f, (float)schedule.PresentValue.RawValue!);
    }

    [Fact]
    public void PropertySubscriptionRegistry_NotifiesTargetedSubscriberOnly()
    {
        var registry = new PropertySubscriptionRegistry();
        var target = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        var other = new BacnetObjectId(BacnetObjectType.AnalogInput, 2);
        var notified = false;

        var subscriber = new TestSubscriber(
            new BacnetDeviceObjectPropertyReference(target, BacnetPropertyIdentifier.PresentValue),
            _ => notified = true);

        registry.Subscribe(target, BacnetPropertyIdentifier.PresentValue, subscriber);
        registry.Notify(other, BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(1.0f));
        Assert.False(notified);

        registry.Notify(target, BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(2.0f));
        Assert.True(notified);
    }

    private sealed class TestSubscriber : IPropertyChangeSubscriber
    {
        private readonly Action<BacnetValue> _handler;

        public TestSubscriber(BacnetDeviceObjectPropertyReference reference, Action<BacnetValue> handler)
        {
            MonitoredReference = reference;
            _handler = handler;
        }

        public BacnetDeviceObjectPropertyReference MonitoredReference { get; }

        public void OnPropertyChanged(BacnetValue value) => _handler(value);
    }
}
