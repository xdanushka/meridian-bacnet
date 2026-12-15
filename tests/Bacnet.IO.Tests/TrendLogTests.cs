using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Linq;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Enums;
using Bacnet.Core.Services;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.Trend;
using Xunit;

namespace Bacnet.IO.Tests;

public class TrendLogTests
{
    private readonly BacnetObjectDatabase _database;
    private readonly DeviceObject _device;

    public TrendLogTests()
    {
        _database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 100);
        _database.AddOrUpdateObject(devId, "Test Device");
        _device = (DeviceObject)_database.GetObject(devId)!;
    }

    [Fact]
    public void Test_TrendLog_PeriodicLogging()
    {
        // 1. Create Analog Input and Trend Log
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        _database.AddOrUpdateObject(aiId, "Temp Sensor");
        var aiObj = _database.GetObject(aiId)!;
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(25.5f));

        var tlId = new BacnetObjectId(BacnetObjectType.TrendLog, 1);
        _database.AddOrUpdateObject(tlId, "Temp Log");
        var tlObj = (TrendLogObject)_database.GetObject(tlId)!;

        // Configure Trend Log target reference
        var targetRef = new BacnetDeviceObjectPropertyReference(aiId, BacnetPropertyIdentifier.PresentValue);
        tlObj.SetProperty(BacnetPropertyIdentifier.LogDeviceObjectProperty, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, targetRef));

        // 2. Perform manual log record check
        tlObj.PerformLogRecord();

        var bufferProp = tlObj.GetProperty<LogBufferProperty>();
        Assert.Single(bufferProp.Records);

        var record = bufferProp.Records[0];
        Assert.Equal(25.5f, (float)record.Value!.Value.RawValue!);
        
        var recordCount = tlObj.GetPropertyValue(BacnetPropertyIdentifier.RecordCount);
        Assert.Equal(1u, (uint)recordCount!.Value.RawValue!);

        var totalCount = tlObj.GetPropertyValue(BacnetPropertyIdentifier.TotalRecordCount);
        Assert.Equal(1u, (uint)totalCount!.Value.RawValue!);
    }

    [Fact]
    public void Test_TrendLog_FIFOWrapping()
    {
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        _database.AddOrUpdateObject(aiId, "Temp Sensor");
        var aiObj = _database.GetObject(aiId)!;

        var tlId = new BacnetObjectId(BacnetObjectType.TrendLog, 2);
        _database.AddOrUpdateObject(tlId, "Temp Log FIFO");
        var tlObj = (TrendLogObject)_database.GetObject(tlId)!;

        // Set small buffer size of 3 and target reference
        tlObj.SetProperty(BacnetPropertyIdentifier.BufferSize, BacnetValue.FromUnsigned(3));
        var targetRef = new BacnetDeviceObjectPropertyReference(aiId, BacnetPropertyIdentifier.PresentValue);
        tlObj.SetProperty(BacnetPropertyIdentifier.LogDeviceObjectProperty, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, targetRef));

        // Perform 4 logs with different values
        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(1.0f));
        tlObj.PerformLogRecord();

        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(2.0f));
        tlObj.PerformLogRecord();

        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(3.0f));
        tlObj.PerformLogRecord();

        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(4.0f));
        tlObj.PerformLogRecord();

        var bufferProp = tlObj.GetProperty<LogBufferProperty>();
        // Buffer size limit is 3, so count must be 3
        Assert.Equal(3, bufferProp.Records.Count);

        // Values should be FIFO: 2.0f, 3.0f, 4.0f
        Assert.Equal(2.0f, (float)bufferProp.Records[0].Value!.Value.RawValue!);
        Assert.Equal(3.0f, (float)bufferProp.Records[1].Value!.Value.RawValue!);
        Assert.Equal(4.0f, (float)bufferProp.Records[2].Value!.Value.RawValue!);

        // Total record count keeps accumulating
        var totalCount = tlObj.GetPropertyValue(BacnetPropertyIdentifier.TotalRecordCount);
        Assert.Equal(4u, (uint)totalCount!.Value.RawValue!);
    }

    [Fact]
    public void Test_TrendLog_StopWhenFull()
    {
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        _database.AddOrUpdateObject(aiId, "Temp Sensor");
        var aiObj = _database.GetObject(aiId)!;

        var tlId = new BacnetObjectId(BacnetObjectType.TrendLog, 3);
        _database.AddOrUpdateObject(tlId, "Temp Log StopWhenFull");
        var tlObj = (TrendLogObject)_database.GetObject(tlId)!;

        // Set small buffer size of 2, StopWhenFull = true, and target reference
        tlObj.SetProperty(BacnetPropertyIdentifier.BufferSize, BacnetValue.FromUnsigned(2));
        tlObj.SetProperty(BacnetPropertyIdentifier.StopWhenFull, BacnetValue.FromBoolean(true));
        tlObj.WriteProperty(BacnetPropertyIdentifier.RecordCount, BacnetValue.FromUnsigned(0));
        var targetRef = new BacnetDeviceObjectPropertyReference(aiId, BacnetPropertyIdentifier.PresentValue);
        tlObj.SetProperty(BacnetPropertyIdentifier.LogDeviceObjectProperty, new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, targetRef));

        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(10.0f));
        tlObj.PerformLogRecord();

        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(20.0f));
        tlObj.PerformLogRecord();

        aiObj.SetProperty(BacnetPropertyIdentifier.PresentValue, BacnetValue.FromReal(30.0f));
        tlObj.PerformLogRecord();

        var logEnable = tlObj.GetPropertyValue(BacnetPropertyIdentifier.Enable);
        Assert.False((bool)logEnable!.Value.RawValue!);

        var bufferProp = tlObj.GetProperty<LogBufferProperty>();
        Assert.Equal(1, bufferProp.Records.Count(r => r.Value != null));
    }

    [Fact]
    public async System.Threading.Tasks.Task Test_TrendLog_LogBufferVisibilityAndErrorHandling()
    {
        // 1. Verify LogBuffer is returned by GetAllProperties
        var tlId = new BacnetObjectId(BacnetObjectType.TrendLog, 4);
        _database.AddOrUpdateObject(tlId, "Temp Log Visibility");
        var tlObj = (TrendLogObject)_database.GetObject(tlId)!;

        var allProps = tlObj.GetAllProperties();
        Assert.True(allProps.ContainsKey(BacnetPropertyIdentifier.LogBuffer));

        // 2. Verify LogBuffer's CanRead() is false
        var logBufferProp = tlObj.GetProperty(BacnetPropertyIdentifier.LogBuffer);
        Assert.NotNull(logBufferProp);
        Assert.False(logBufferProp.CanRead());

        // 3. Verify ReadProperty returns ReadAccessDenied error
        var handler = new DeviceDatabaseHandler(Microsoft.Extensions.Logging.Abstractions.NullLogger<DeviceDatabaseHandler>.Instance, _database, _device.ObjectId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        var rpReq = new BacnetConfirmedServiceRequest.ReadProperty(tlId, BacnetPropertyIdentifier.LogBuffer, null);
        var rpApdu = EncodeReadPropertyRequestApdu(rpReq);

        var remoteAddr = new BacnetAddress(0, new byte[] { 192, 168, 1, 5 });
        var rpTask = handler.HandleIncomingMessageAsync(mockSender, remoteAddr, BacnetPduType.ConfirmedRequest, rpApdu);
        Assert.True(await rpTask);

        // Verify RP error response
        Assert.NotNull(mockSender.LastSentPayload);
        var rpPduType = (BacnetPduType)(mockSender.LastSentPayload[2] >> 4);
        Assert.Equal(BacnetPduType.Error, rpPduType);

        // 4. Verify ReadPropertyMultiple (All) contains LogBuffer with ReadAccessDenied error
        var rpmReq = new BacnetConfirmedServiceRequest.ReadPropertyMultiple(new[]
        {
            new ReadAccessSpecification(tlId, new[] { new BacnetPropertyReference(BacnetPropertyIdentifier.All) })
        });
        var rpmApdu = EncodeReadPropertyMultipleRequestApdu(rpmReq);

        var rpmTask = handler.HandleIncomingMessageAsync(mockSender, remoteAddr, BacnetPduType.ConfirmedRequest, rpmApdu);
        Assert.True(await rpmTask);

        // Verify RPM ComplexAck response
        Assert.NotNull(mockSender.LastSentPayload);
        var rpmPduType = (BacnetPduType)(mockSender.LastSentPayload[2] >> 4);
        Assert.Equal(BacnetPduType.ComplexAck, rpmPduType);

        // Decode the ComplexAck response body
        var ackAck = DecodeReadPropertyMultipleAckResponse(mockSender.LastSentPayload);
        var result = ackAck.ListOfReadAccessResults.Span[0];
        Assert.Equal(tlId, result.ObjectIdentifier);

        BacnetPropertyResult? logBufferResult = null;
        for (int i = 0; i < result.Results.Length; i++)
        {
            if (result.Results.Span[i].PropertyIdentifier == BacnetPropertyIdentifier.LogBuffer)
            {
                logBufferResult = result.Results.Span[i];
                break;
            }
        }

        Assert.NotNull(logBufferResult);
        Assert.Equal(BacnetReadResultChoice.PropertyAccessError, logBufferResult.Value.ReadResult.Choice);
        Assert.Equal(BacnetErrorClass.Property, logBufferResult.Value.ReadResult.PropertyAccessError.ErrorClass);
        Assert.Equal(BacnetErrorCode.ReadAccessDenied, logBufferResult.Value.ReadResult.PropertyAccessError.ErrorCode);
    }

    private byte[] EncodeReadPropertyRequestApdu(BacnetConfirmedServiceRequest.ReadProperty req)
    {
        var rpBuffer = new byte[2048];
        var rpWriter = new BacnetWriter(rpBuffer);
        Assert.True(Bacnet.IO.Codecs.ReadProperty.TryEncode(ref rpWriter, req));

        var rpApdu = new byte[4 + rpWriter.WrittenBytes];
        rpApdu[0] = 0x02; // Confirmed Request, SA=true
        rpApdu[1] = 0x05; // Max APDU
        rpApdu[2] = 0x01; // Invoke ID
        rpApdu[3] = 0x0C; // Service Choice: ReadProperty (12)
        rpBuffer.AsSpan(0, rpWriter.WrittenBytes).CopyTo(rpApdu.AsSpan(4));
        return rpApdu;
    }

    private byte[] EncodeReadPropertyMultipleRequestApdu(BacnetConfirmedServiceRequest.ReadPropertyMultiple req)
    {
        var rpmBuffer = new byte[2048];
        var rpmWriter = new BacnetWriter(rpmBuffer);
        Assert.True(Bacnet.IO.Codecs.ReadPropertyMultiple.TryEncode(ref rpmWriter, req));

        var rpmApdu = new byte[4 + rpmWriter.WrittenBytes];
        rpmApdu[0] = 0x02; // Confirmed Request, SA=true
        rpmApdu[1] = 0x05; // Max APDU
        rpmApdu[2] = 0x01; // Invoke ID
        rpmApdu[3] = 0x0E; // Service Choice: ReadPropertyMultiple (14)
        rpmBuffer.AsSpan(0, rpmWriter.WrittenBytes).CopyTo(rpmApdu.AsSpan(4));
        return rpmApdu;
    }

    private BacnetConfirmedServiceAck.ReadPropertyMultiple DecodeReadPropertyMultipleAckResponse(byte[] payload)
    {
        // Skip 2 bytes of NPDU header, 1 byte of ComplexAck type (0x30), 1 byte of Invoke ID, and 1 byte of Service Choice (0x0E)
        var payloadSpan = payload.AsSpan(5);
        var reader = new BacnetReader(payloadSpan);
        Assert.True(Bacnet.IO.Codecs.ReadPropertyMultipleAck.TryDecode(ref reader, out var ackAck));
        Assert.NotNull(ackAck);
        return ackAck;
    }
}
