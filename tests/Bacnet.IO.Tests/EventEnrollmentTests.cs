using System;
using System.Collections.Generic;
using System.Linq;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Enums;
using Bacnet.Core.Services;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.EventEnrollment;
using Bacnet.Client.Database.Properties.Formatting;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class EventEnrollmentTests
{
    private readonly BacnetObjectDatabase _database;
    private readonly DeviceObject _device;

    public EventEnrollmentTests()
    {
        _database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 100);
        _database.AddOrUpdateObject(devId, "Test Device");
        _device = (DeviceObject)_database.GetObject(devId)!;
        _device.SynchronizeTime(new DateTime(2026, 6, 23, 10, 0, 0), false);
    }

    [Fact]
    public void Test_EventEnrollment_OutOfRangeTransition()
    {
        // 1. Create Analog Input and Event Enrollment
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        _database.AddOrUpdateObject(aiId, "Temp Sensor");
        var aiObj = _database.GetObject(aiId)!;
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(22.0f));

        var eeId = new BacnetObjectId(BacnetObjectType.EventEnrollment, 1);
        _database.AddOrUpdateObject(eeId, "Temp Alarm");
        var eeObj = (EventEnrollmentObject)_database.GetObject(eeId)!;

        // Configure Event Enrollment target reference and limits
        var targetRef = new BacnetDeviceObjectPropertyReference(aiId, BacnetPropertyIdentifier.PresentValue);
        eeObj.SetProperty(BacnetPropertyIdentifier.ObjectPropertyReference, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, targetRef));
        
        // Limits: Low = 15.0f, High = 30.0f, Deadband = 2.0f, no debounce delay
        var limits = new BacnetEventParameter.OutOfRange(0, 15.0f, 30.0f, 2.0f);
        eeObj.SetProperty(BacnetPropertyIdentifier.EventParameters, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, limits));

        // 2. Target PresentValue is 22.0f -> EventState should be Normal
        Assert.Equal(BacnetEventState.Normal, GetEventState(eeObj));

        // 3. Update target PresentValue to 35.0f (exceeds HighLimit) -> EventState should transition to OffNormal
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(35.0f));
        Assert.Equal(BacnetEventState.Offnormal, GetEventState(eeObj));

        // Check To-OffNormal Timestamp is populated (index 0)
        var timestampsProp = eeObj.GetPropertyValue(BacnetPropertyIdentifier.EventTimeStamps);
        var timestamps = (BacnetDateTime[])timestampsProp!.Value.RawValue!;
        Assert.False(timestamps[0].IsUnspecified);
        Assert.True(timestamps[2].IsUnspecified); // To-Normal still unspecified

        // 4. Update PresentValue to 29.0f -> Should stay OffNormal because of deadband (HighLimit - Deadband = 28.0f)
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(29.0f));
        Assert.Equal(BacnetEventState.Offnormal, GetEventState(eeObj));

        // 5. Update PresentValue to 25.0f (fully within limits) -> EventState should transition back to Normal
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(25.0f));
        Assert.Equal(BacnetEventState.Normal, GetEventState(eeObj));

        // To-Normal timestamp should be populated (index 2)
        timestampsProp = eeObj.GetPropertyValue(BacnetPropertyIdentifier.EventTimeStamps);
        timestamps = (BacnetDateTime[])timestampsProp!.Value.RawValue!;
        Assert.False(timestamps[2].IsUnspecified);
    }

    private static BacnetEventState GetEventState(BacnetObjectBase obj) =>
        (BacnetEventState)(uint)obj.GetPropertyValue(BacnetPropertyIdentifier.EventState)!.Value.RawValue!;

    [Fact]
    public void ReadPropertyMultiple_SignedOutOfRangeEventParameters_ReturnsComplexAck()
    {
        var eeId = new BacnetObjectId(BacnetObjectType.EventEnrollment, 2);
        _database.AddOrUpdateObject(eeId, "Signed EE");
        var eeObj = (EventEnrollmentObject)_database.GetObject(eeId)!;

        eeObj.SetProperty(BacnetPropertyIdentifier.EventParameters,
            new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded,
                new BacnetEventParameter.SignedOutOfRange(5, -10, 100, 2)));

        var handler = new DeviceDatabaseHandler(NullLogger.Instance, _database, _device.ObjectId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        var rpmReq = new BacnetConfirmedServiceRequest.ReadPropertyMultiple(new[]
        {
            new ReadAccessSpecification(eeId, new[]
            {
                new BacnetPropertyReference(BacnetPropertyIdentifier.All)
            })
        });

        var apdu = EncodeReadPropertyMultipleRequestApdu(rpmReq, invokeId: 8);
        var completed = handler.HandleIncomingMessageAsync(
            mockSender,
            new BacnetAddress(0, new byte[] { 192, 168, 0, 1, 0xBA, 0xC0 }),
            BacnetPduType.ConfirmedRequest,
            apdu).GetAwaiter().GetResult();

        Assert.True(completed);
        Assert.NotNull(mockSender.LastSentPayload);
        Assert.Equal(BacnetPduType.ComplexAck, mockSender.LastSentPduType);

        var ackReader = new BacnetReader(mockSender.LastSentPayload.AsSpan(3));
        Assert.True(ReadPropertyMultipleAck.TryDecode(ref ackReader, out var ack));
        Assert.NotNull(ack);

        var results = ack!.ListOfReadAccessResults.Span[0].Results.Span.ToArray();
        var eventParams = results.First(r => r.PropertyIdentifier == BacnetPropertyIdentifier.EventParameters);
        Assert.Equal(BacnetReadResultChoice.PropertyValue, eventParams.ReadResult.Choice);
        Assert.IsType<BacnetEventParameter.SignedOutOfRange>(eventParams.ReadResult.PropertyValue.RawValue);
    }

    [Fact]
    public void EventParametersFormatter_SignedOutOfRange_ReturnsDisplayPayload()
    {
        var eeId = new BacnetObjectId(BacnetObjectType.EventEnrollment, 1);
        _database.AddOrUpdateObject(eeId, "Temp Alarm");
        var eeObj = (EventEnrollmentObject)_database.GetObject(eeId)!;
        var prop = eeObj.GetProperty<EventParametersProperty>();
        prop.Value = new BacnetEventParameter.SignedOutOfRange(1, -5, 50, 1);

        var formatted = prop.GetFormattedValue() as FormattedValueResult;
        Assert.NotNull(formatted);
        Assert.NotNull(formatted!.Value);

        var payload = Assert.IsType<System.Collections.Generic.Dictionary<string, object>>(
            System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, object>>(
                System.Text.Json.JsonSerializer.Serialize(formatted.Value)));

        Assert.Equal("15", payload["choice"].ToString());
        Assert.Equal("SignedOutOfRange", payload["choiceName"].ToString());
        Assert.Equal("1", payload["timeDelay"].ToString());
        Assert.Equal("-5", payload["lowLimit"].ToString());
        Assert.Equal("50", payload["highLimit"].ToString());
        Assert.Equal("1", payload["deadband"].ToString());
    }

    [Fact]
    public void EventParameterCodec_SignedOutOfRange_RoundTrip()
    {
        var original = new BacnetEventParameter.SignedOutOfRange(5, -10, 100, 2);
        var buffer = new byte[256];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetEventParameterCodec.TryEncode(ref writer, original));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetEventParameterCodec.TryDecode(ref reader, out var decoded));
        var roundTripped = Assert.IsType<BacnetEventParameter.SignedOutOfRange>(decoded);
        Assert.Equal(original.TimeDelay, roundTripped.TimeDelay);
        Assert.Equal(original.LowLimit, roundTripped.LowLimit);
        Assert.Equal(original.HighLimit, roundTripped.HighLimit);
        Assert.Equal(original.Deadband, roundTripped.Deadband);
    }

    [Fact]
    public void ReadPropertyMultiple_AllProperties_ReturnsComplexAck()
    {
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        _database.AddOrUpdateObject(aiId, "Temp Sensor");

        var eeId = new BacnetObjectId(BacnetObjectType.EventEnrollment, 1);
        _database.AddOrUpdateObject(eeId, "Temp Alarm");
        var eeObj = (EventEnrollmentObject)_database.GetObject(eeId)!;

        var handler = new DeviceDatabaseHandler(NullLogger.Instance, _database, _device.ObjectId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        var rpmReq = new BacnetConfirmedServiceRequest.ReadPropertyMultiple(new[]
        {
            new ReadAccessSpecification(eeId, new[]
            {
                new BacnetPropertyReference(BacnetPropertyIdentifier.All)
            })
        });

        var apdu = EncodeReadPropertyMultipleRequestApdu(rpmReq, invokeId: 7);
        var completed = handler.HandleIncomingMessageAsync(
            mockSender,
            new BacnetAddress(0, new byte[] { 192, 168, 0, 1, 0xBA, 0xC0 }),
            BacnetPduType.ConfirmedRequest,
            apdu).GetAwaiter().GetResult();

        Assert.True(completed);
        Assert.NotNull(mockSender.LastSentPayload);
        Assert.Equal(BacnetPduType.ComplexAck, mockSender.LastSentPduType);

        var ackReader = new BacnetReader(mockSender.LastSentPayload.AsSpan(3));
        Assert.True(ReadPropertyMultipleAck.TryDecode(ref ackReader, out var ack));
        Assert.NotNull(ack);

        var results = ack!.ListOfReadAccessResults.Span[0].Results.Span.ToArray();
        Assert.Contains(results, r => r.PropertyIdentifier == BacnetPropertyIdentifier.FaultParameters);
        Assert.Contains(results, r => r.PropertyIdentifier == BacnetPropertyIdentifier.EventParameters);

        var faultResult = results.First(r => r.PropertyIdentifier == BacnetPropertyIdentifier.FaultParameters);
        Assert.Equal(BacnetReadResultChoice.PropertyValue, faultResult.ReadResult.Choice);
        Assert.IsType<BacnetFaultParameter.NoneFault>(faultResult.ReadResult.PropertyValue.RawValue);
    }

    private static byte[] EncodeReadPropertyMultipleRequestApdu(
        BacnetConfirmedServiceRequest.ReadPropertyMultiple req,
        byte invokeId)
    {
        var body = new byte[512];
        var writer = new BacnetWriter(body);
        Assert.True(ReadPropertyMultiple.TryEncode(ref writer, req));

        var apdu = new byte[4 + writer.WrittenBytes];
        apdu[0] = 0x02;
        apdu[1] = 0x05;
        apdu[2] = invokeId;
        apdu[3] = 0x0E;
        body.AsSpan(0, writer.WrittenBytes).CopyTo(apdu.AsSpan(4));
        return apdu;
    }

    private sealed class MockSender : IBacnetSender
    {
        public byte[]? LastSentPayload { get; private set; }
        public BacnetPduType LastSentPduType { get; private set; }

        public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> payload, BacnetSendOptions options = default, CancellationToken cancellationToken = default)
        {
            LastSentPayload = payload.ToArray();
            if (LastSentPayload.Length > 0)
                LastSentPduType = (BacnetPduType)(LastSentPayload[0] >> 4);
            return Task.CompletedTask;
        }
    }
}
