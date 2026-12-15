using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;
using Bacnet.Core.Enums;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.IO.Codecs;
using Bacnet.IO;
using Xunit;

namespace Bacnet.IO.Tests;

public class CalendarAndNotificationTests
{
    private readonly BacnetObjectDatabase _database;
    private readonly DeviceObject _device;

    public CalendarAndNotificationTests()
    {
        _database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 100);
        _database.AddOrUpdateObject(devId, "Test Device");
        _device = (DeviceObject)_database.GetObject(devId)!;
    }

    private void SetDeviceTime(DateTime dt)
    {
        _device.SynchronizeTime(dt, false);
    }

    [Fact]
    public void Test_CalendarObject_Evaluation()
    {
        var calId = new BacnetObjectId(BacnetObjectType.Calendar, 1);
        _database.AddOrUpdateObject(calId, "Test Calendar");
        var calObj = (CalendarObject)_database.GetObject(calId)!;

        // Set Date_List containing one Date Entry: 2026-06-24
        var entryDate = new BacnetCalendarEntry(new BacnetDate(126, 6, 24, 3)); // 2026-06-24 (Wed)
        calObj.SetProperty(BacnetPropertyIdentifier.DateList, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { entryDate }));

        // 1. Device date is 2026-06-24 -> PresentValue should be true
        SetDeviceTime(new DateTime(2026, 6, 24, 12, 0, 0));
        var presValue = calObj.GetPropertyValue(BacnetPropertyIdentifier.PresentValue);
        Assert.NotNull(presValue);
        Assert.True((bool)presValue.Value.RawValue!);

        // 2. Device date is 2026-06-25 -> PresentValue should be false
        SetDeviceTime(new DateTime(2026, 6, 25, 12, 0, 0));
        presValue = calObj.GetPropertyValue(BacnetPropertyIdentifier.PresentValue);
        Assert.NotNull(presValue);
        Assert.False((bool)presValue.Value.RawValue!);
    }

    [Fact]
    public void Test_CalendarObject_DateRange_Evaluation()
    {
        var calId = new BacnetObjectId(BacnetObjectType.Calendar, 2);
        _database.AddOrUpdateObject(calId, "Test Calendar Range");
        var calObj = (CalendarObject)_database.GetObject(calId)!;

        // Set Date_List containing a DateRange: 2026-06-10 to 2026-06-20
        var range = new BacnetDateRange(new BacnetDate(126, 6, 10, 255), new BacnetDate(126, 6, 20, 255));
        var entryRange = new BacnetCalendarEntry(range);
        calObj.SetProperty(BacnetPropertyIdentifier.DateList, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, new[] { entryRange }));

        // 1. Device date is 2026-06-15 -> PresentValue should be true
        SetDeviceTime(new DateTime(2026, 6, 15, 12, 0, 0));
        var presValue = calObj.GetPropertyValue(BacnetPropertyIdentifier.PresentValue);
        Assert.True((bool)presValue!.Value.RawValue!);

        // 2. Device date is 2026-06-21 -> PresentValue should be false
        SetDeviceTime(new DateTime(2026, 6, 21, 12, 0, 0));
        presValue = calObj.GetPropertyValue(BacnetPropertyIdentifier.PresentValue);
        Assert.False((bool)presValue!.Value.RawValue!);
    }

    [Fact]
    public void Test_NotificationClassObject_Properties()
    {
        var ncId = new BacnetObjectId(BacnetObjectType.NotificationClass, 15);
        _database.AddOrUpdateObject(ncId, "Alarm NC");
        var ncObj = (NotificationClassObject)_database.GetObject(ncId)!;

        // 1. Notification Class property returns instance ID
        var ncProp = ncObj.GetPropertyValue(BacnetPropertyIdentifier.NotificationClass);
        Assert.NotNull(ncProp);
        Assert.Equal(15u, (uint)ncProp.Value.RawValue!);

        // 2. Write Priority array
        var priorities = new uint[] { 10, 20, 30 };
        ncObj.WriteProperty(BacnetPropertyIdentifier.Priority, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, priorities));
        var ncPriorityProp = ncObj.GetProperty(BacnetPropertyIdentifier.Priority) as NCPriorityProperty;
        Assert.NotNull(ncPriorityProp);
        Assert.Equal("Array of Unsigned", ncPriorityProp.PropertyType);
        var formatted = ncPriorityProp.GetFormattedValue() as Bacnet.Client.Database.Properties.FormattedValueResult;
        Assert.NotNull(formatted);
        Assert.Equal(priorities, formatted.Value as uint[]);

        // Test SetValueFromJson
        ncPriorityProp.SetValueFromJson("[40, 50, 60]");
        Assert.Equal(new uint[] { 40, 50, 60 }, ncPriorityProp.GetValue().RawValue as uint[]);

        // 3. Write Ack Required bit string
        var ackBits = BacnetBitString.FromBits(new bool[] { true, false, true });
        ncObj.WriteProperty(BacnetPropertyIdentifier.AckRequired, new BacnetValue(BacnetApplicationTags.BitString, ackBits));
        var ncAckVal = ncObj.GetPropertyValue(BacnetPropertyIdentifier.AckRequired);
        Assert.NotNull(ncAckVal);
        Assert.Equal(ackBits, (BacnetBitString)ncAckVal.Value.RawValue!);
    }

    [Fact]
    public void Test_BacnetDestination_Serialization()
    {
        var validDays = BacnetBitString.FromBits(new bool[] { true, true, true, true, true, false, false }); // Weekdays
        var fromTime = new BacnetTime(8, 0, 0, 0);
        var toTime = new BacnetTime(18, 0, 0, 0);
        var recipient = new BacnetRecipient(new BacnetObjectId(BacnetObjectType.Device, 200));
        var transitions = BacnetBitString.FromBits(new bool[] { true, true, false });
        
        var destination = new BacnetDestination(
            validDays,
            fromTime,
            toTime,
            recipient,
            123u,
            true,
            transitions
        );

        var buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetDestinationCodec.TryEncode(ref writer, destination));
        int len = writer.WrittenBytes;

        var reader = new BacnetReader(buffer.AsSpan(0, len));
        Assert.True(BacnetDestinationCodec.TryDecode(ref reader, out var decoded));
        
        Assert.Equal(destination.ValidDays, decoded.ValidDays);
        Assert.Equal(destination.FromTime, decoded.FromTime);
        Assert.Equal(destination.ToTime, decoded.ToTime);
        Assert.Equal(destination.Recipient, decoded.Recipient);
        Assert.Equal(destination.ProcessIdentifier, decoded.ProcessIdentifier);
        Assert.Equal(destination.IssueConfirmedNotifications, decoded.IssueConfirmedNotifications);
        Assert.Equal(destination.Transitions, decoded.Transitions);
    }
}
