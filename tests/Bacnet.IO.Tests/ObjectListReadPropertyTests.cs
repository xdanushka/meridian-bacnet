using System;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Behaviours;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class ObjectListReadPropertyTests
{
    [Fact]
    public void ReadProperty_ObjectList_ReturnsComplexAck()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 101);
        var deviceObj = new DeviceObject(devId, database, Array.Empty<IDeviceServiceCapability>());
        database.AddOrUpdateObject(deviceObj);
        database.AddOrUpdateObject(new BacnetObjectId(BacnetObjectType.AnalogInput, 1), "AI-1");

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, database, devId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        var req = new BacnetConfirmedServiceRequest.ReadProperty(devId, BacnetPropertyIdentifier.ObjectList, null);
        var apdu = EncodeReadPropertyRequestApdu(req, invokeId: 3);

        var task = handler.HandleIncomingMessageAsync(
            mockSender,
            new BacnetAddress(0, new byte[] { 192, 168, 224, 6, 0xBA, 0xC0 }),
            BacnetPduType.ConfirmedRequest,
            apdu);
        Assert.True(task.IsCompletedSuccessfully ? task.Result : task.GetAwaiter().GetResult());
        Assert.NotNull(mockSender.LastSentPayload);
        Assert.Equal(BacnetPduType.ComplexAck, mockSender.LastSentPduType);

        var ackReader = new BacnetReader(mockSender.LastSentPayload.AsSpan(3));
        Assert.True(ReadPropertyAck.TryDecode(ref ackReader, out var ack));
        Assert.NotNull(ack);
        Assert.Equal(devId, ack.ObjectIdentifier);
        Assert.Equal(BacnetPropertyIdentifier.ObjectList, ack.PropertyIdentifier);
        Assert.Equal(BacnetApplicationTags.ContextSpecificEncoded, ack.PropertyValue.Tag);
        var objectIds = (BacnetObjectId[])ack.PropertyValue.RawValue!;
        Assert.Contains(devId, objectIds);
        Assert.Contains(new BacnetObjectId(BacnetObjectType.AnalogInput, 1), objectIds);
    }

    [Fact]
    public void ReadPropertyMultiple_ObjectList_ReturnsComplexAck()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 101);
        var deviceObj = new DeviceObject(devId, database, Array.Empty<IDeviceServiceCapability>());
        database.AddOrUpdateObject(deviceObj);
        database.AddOrUpdateObject(new BacnetObjectId(BacnetObjectType.BinaryInput, 2), "BI-2");

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, database, devId);
        var mockSender = new MockSender();
        handler.RegisterSender(mockSender);

        var rpmReq = new BacnetConfirmedServiceRequest.ReadPropertyMultiple(new[]
        {
            new ReadAccessSpecification(devId, new[]
            {
                new BacnetPropertyReference(BacnetPropertyIdentifier.ObjectList)
            })
        });

        var apdu = EncodeReadPropertyMultipleRequestApdu(rpmReq, invokeId: 1);
        var task = handler.HandleIncomingMessageAsync(
            mockSender,
            new BacnetAddress(0, new byte[] { 192, 168, 224, 6, 0xBA, 0xC0 }),
            BacnetPduType.ConfirmedRequest,
            apdu);
        Assert.True(task.IsCompletedSuccessfully ? task.Result : task.GetAwaiter().GetResult());
        Assert.NotNull(mockSender.LastSentPayload);
        Assert.Equal(BacnetPduType.ComplexAck, mockSender.LastSentPduType);

        var ackReader = new BacnetReader(mockSender.LastSentPayload.AsSpan(3));
        Assert.True(ReadPropertyMultipleAck.TryDecode(ref ackReader, out var ack));
        Assert.NotNull(ack);
        Assert.Single(ack.ListOfReadAccessResults.Span.ToArray());
        Assert.Equal(devId, ack.ListOfReadAccessResults.Span[0].ObjectIdentifier);
        Assert.NotEmpty(ack.ListOfReadAccessResults.Span[0].Results.Span.ToArray());
    }

    private static byte[] EncodeReadPropertyRequestApdu(BacnetConfirmedServiceRequest.ReadProperty req, byte invokeId)
    {
        var body = new byte[256];
        var writer = new BacnetWriter(body);
        Assert.True(ReadProperty.TryEncode(ref writer, req));

        var apdu = new byte[4 + writer.WrittenBytes];
        apdu[0] = 0x02;
        apdu[1] = 0x05;
        apdu[2] = invokeId;
        apdu[3] = 0x0C;
        body.AsSpan(0, writer.WrittenBytes).CopyTo(apdu.AsSpan(4));
        return apdu;
    }

    private static byte[] EncodeReadPropertyMultipleRequestApdu(BacnetConfirmedServiceRequest.ReadPropertyMultiple req, byte invokeId)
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
            {
                LastSentPduType = (BacnetPduType)(LastSentPayload[0] >> 4);
            }
            return Task.CompletedTask;
        }
    }
}
