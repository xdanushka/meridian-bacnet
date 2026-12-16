using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Client.Debug;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests.Debug;

public class NullPropertyAccessInterceptorTests
{
    [Fact]
    public async Task OnReadAsync_AlwaysReturnsContinue()
    {
        var interceptor = NullPropertyAccessInterceptor.Instance;
        var context = new PropertyAccessContext(
            new BacnetObjectId(BacnetObjectType.AnalogInput, 1),
            BacnetPropertyIdentifier.PresentValue,
            null,
            BacnetConfirmedServiceChoice.ReadProperty,
            new BacnetAddress(0, new byte[] { 1, 2, 3, 4 }));

        var result = await interceptor.OnReadAsync(context);
        Assert.Equal(PropertyAccessVerdict.Continue, result.Verdict);
    }
}

public class FaultRulePropertyAccessInterceptorTests
{
    [Fact]
    public async Task OnReadAsync_WithMatchingRule_ReturnsError()
    {
        var store = new InMemoryFaultRuleStore();
        var objectId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        store.Upsert(new FaultRule(
            Guid.NewGuid(),
            objectId,
            BacnetPropertyIdentifier.PresentValue,
            null,
            FaultRuleScope.Read,
            BacnetErrorClass.Property,
            BacnetErrorCode.ReadAccessDenied,
            null,
            false));

        var interceptor = new FaultRulePropertyAccessInterceptor(store);
        var context = new PropertyAccessContext(
            objectId,
            BacnetPropertyIdentifier.PresentValue,
            null,
            BacnetConfirmedServiceChoice.ReadProperty,
            new BacnetAddress(0, new byte[] { 1, 2, 3, 4 }));

        var result = await interceptor.OnReadAsync(context);
        Assert.Equal(PropertyAccessVerdict.Error, result.Verdict);
        Assert.NotNull(result.Error);
        Assert.Equal(BacnetErrorClass.Property, result.Error.Value.ErrorClass);
        Assert.Equal(BacnetErrorCode.ReadAccessDenied, result.Error.Value.ErrorCode);
    }

    [Fact]
    public async Task OnReadAsync_WithoutRule_ReturnsContinue()
    {
        var store = new InMemoryFaultRuleStore();
        var interceptor = new FaultRulePropertyAccessInterceptor(store);
        var context = new PropertyAccessContext(
            new BacnetObjectId(BacnetObjectType.AnalogInput, 1),
            BacnetPropertyIdentifier.PresentValue,
            null,
            BacnetConfirmedServiceChoice.ReadProperty,
            new BacnetAddress(0, new byte[] { 1, 2, 3, 4 }));

        var result = await interceptor.OnReadAsync(context);
        Assert.Equal(PropertyAccessVerdict.Continue, result.Verdict);
    }
}

public class DeviceDatabaseHandlerInterceptorTests
{
    [Fact]
    public async Task ReadProperty_WithFaultRule_ReturnsInjectedError()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 101);
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        database.AddOrUpdateObject(new DeviceObject(devId, database, Array.Empty<IDeviceServiceCapability>()));
        database.AddOrUpdateObject(aiId, "AI-1");

        var store = new InMemoryFaultRuleStore();
        store.Upsert(new FaultRule(
            Guid.NewGuid(),
            aiId,
            BacnetPropertyIdentifier.PresentValue,
            null,
            FaultRuleScope.Read,
            BacnetErrorClass.Property,
            BacnetErrorCode.ReadAccessDenied,
            null,
            false));

        var interceptor = new FaultRulePropertyAccessInterceptor(store);
        var handler = new DeviceDatabaseHandler(
            NullLogger<DeviceDatabaseHandler>.Instance,
            database,
            devId,
            accessInterceptor: interceptor);
        var mockSender = new InterceptorMockSender();
        handler.RegisterSender(mockSender);

        var req = new BacnetConfirmedServiceRequest.ReadProperty(aiId, BacnetPropertyIdentifier.PresentValue, null);
        var apdu = EncodeReadPropertyRequestApdu(req, invokeId: 7);

        await handler.HandleIncomingMessageAsync(
            mockSender,
            new BacnetAddress(0, new byte[] { 192, 168, 224, 6, 0xBA, 0xC0 }),
            BacnetPduType.ConfirmedRequest,
            apdu);

        Assert.NotNull(mockSender.LastSentPayload);
        Assert.Equal(BacnetPduType.Error, mockSender.LastSentPduType);
    }

    [Fact]
    public async Task ReadProperty_WithoutFaultRule_ReturnsComplexAck()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 101);
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        database.AddOrUpdateObject(new DeviceObject(devId, database, Array.Empty<IDeviceServiceCapability>()));
        database.AddOrUpdateObject(aiId, "AI-1");

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, database, devId);
        var mockSender = new InterceptorMockSender();
        handler.RegisterSender(mockSender);

        var req = new BacnetConfirmedServiceRequest.ReadProperty(aiId, BacnetPropertyIdentifier.PresentValue, null);
        var apdu = EncodeReadPropertyRequestApdu(req, invokeId: 8);

        await handler.HandleIncomingMessageAsync(
            mockSender,
            new BacnetAddress(0, new byte[] { 192, 168, 224, 6, 0xBA, 0xC0 }),
            BacnetPduType.ConfirmedRequest,
            apdu);

        Assert.NotNull(mockSender.LastSentPayload);
        Assert.Equal(BacnetPduType.ComplexAck, mockSender.LastSentPduType);
    }

    [Fact]
    public async Task ReadProperty_WithSuppressRule_SendsNoResponse()
    {
        var database = new BacnetObjectDatabase(new BacnetObjectFactory());
        var devId = new BacnetObjectId(BacnetObjectType.Device, 101);
        var aiId = new BacnetObjectId(BacnetObjectType.AnalogInput, 1);
        database.AddOrUpdateObject(new DeviceObject(devId, database, Array.Empty<IDeviceServiceCapability>()));
        database.AddOrUpdateObject(aiId, "AI-1");

        var store = new InMemoryFaultRuleStore();
        store.Upsert(new FaultRule(
            Guid.NewGuid(),
            aiId,
            BacnetPropertyIdentifier.PresentValue,
            null,
            FaultRuleScope.Read,
            BacnetErrorClass.Property,
            BacnetErrorCode.ReadAccessDenied,
            TimeSpan.FromMilliseconds(50),
            SuppressResponse: true));

        var interceptor = new FaultRulePropertyAccessInterceptor(store);
        var handler = new DeviceDatabaseHandler(
            NullLogger<DeviceDatabaseHandler>.Instance,
            database,
            devId,
            accessInterceptor: interceptor);
        var mockSender = new InterceptorMockSender();
        handler.RegisterSender(mockSender);

        var req = new BacnetConfirmedServiceRequest.ReadProperty(aiId, BacnetPropertyIdentifier.PresentValue, null);
        var apdu = EncodeReadPropertyRequestApdu(req, invokeId: 9);

        await handler.HandleIncomingMessageAsync(
            mockSender,
            new BacnetAddress(0, new byte[] { 192, 168, 224, 6, 0xBA, 0xC0 }),
            BacnetPduType.ConfirmedRequest,
            apdu);

        Assert.Null(mockSender.LastSentPayload);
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

    private sealed class InterceptorMockSender : IBacnetSender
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
