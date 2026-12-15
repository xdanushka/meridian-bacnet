using System;
using System.Linq;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.Client;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Properties;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Bacnet.IO.Tests;

public class DeviceAddressBindingTests
{
    [Fact]
    public void Property_InitializationAndRetrieval_ShouldWork()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 1111);
        db.AddOrUpdateObject(deviceId, "Test Device", "Test Decription");

        var deviceObj = db.GetObject(deviceId) as DeviceObject;
        Assert.NotNull(deviceObj);

        // Retrieve initial property value (should be empty array)
        var propVal = deviceObj.GetPropertyValue(BacnetPropertyIdentifier.DeviceAddressBinding);
        Assert.NotNull(propVal);
        var bindings = propVal.Value.RawValue as BacnetAddressBinding[];
        Assert.NotNull(bindings);
        Assert.Empty(bindings);

        // Add binding
        var remoteId = new BacnetObjectId(BacnetObjectType.Device, 2222);
        var remoteAddr = new BacnetAddress(0, new byte[] { 192, 168, 1, 50, 0xBA, 0xC0 });
        deviceObj.AddOrUpdateAddressBinding(remoteId, remoteAddr);

        // Verify updated bindings
        propVal = deviceObj.GetPropertyValue(BacnetPropertyIdentifier.DeviceAddressBinding);
        bindings = propVal.Value.RawValue as BacnetAddressBinding[];
        Assert.NotNull(bindings);
        Assert.Single(bindings);
        Assert.Equal(remoteId, bindings[0].DeviceIdentifier);
        Assert.Equal(remoteAddr, bindings[0].DeviceAddress);
    }

    [Fact]
    public void IAm_TryDecode_ShouldWorkCorrectly()
    {
        var deviceId = new BacnetObjectId(BacnetObjectType.Device, 555);
        var payload = BacnetMessageBuilder.BuildIAmPayload(deviceId, 1476, BacnetSegmentation.NoSegmentation, 999);
        Assert.NotNull(payload);

        // Skip NPDU
        Assert.True(BacnetNpduCodec.TryDecode(payload, out _, out int npduConsumed));
        var apdu = new ReadOnlyMemory<byte>(payload).Slice(npduConsumed);

        Assert.True(BacnetMessageBuilder.TryDecodeIAm(apdu, out var iAmReq));
        Assert.NotNull(iAmReq);
        Assert.Equal(deviceId, iAmReq.IAmDeviceIdentifier);
        Assert.Equal((uint)1476, iAmReq.MaxApduLengthAccepted);
        Assert.Equal(BacnetSegmentation.NoSegmentation, iAmReq.SegmentationSupported);
        Assert.Equal((ushort)999, iAmReq.VendorId);
    }

    [Fact]
    public async Task DeviceDatabaseHandler_ShouldUpdateBindings_OnIAmReceived()
    {
        var db = new BacnetObjectDatabase(new BacnetObjectFactory());
        var localDeviceId = new BacnetObjectId(BacnetObjectType.Device, 100);
        db.AddOrUpdateObject(localDeviceId, "Local Device", "Local Desc");

        var deviceObj = db.GetObject(localDeviceId) as DeviceObject;
        Assert.NotNull(deviceObj);

        var handler = new DeviceDatabaseHandler(NullLogger<DeviceDatabaseHandler>.Instance, db, localDeviceId);
        
        // Build I-Am payload from remote device 200
        var remoteDeviceId = new BacnetObjectId(BacnetObjectType.Device, 200);
        var payload = BacnetMessageBuilder.BuildIAmPayload(remoteDeviceId, 1476, BacnetSegmentation.NoSegmentation, 999);
        Assert.NotNull(payload);

        Assert.True(BacnetNpduCodec.TryDecode(payload, out _, out int npduConsumed));
        var apdu = new ReadOnlyMemory<byte>(payload).Slice(npduConsumed);

        var remoteAddr = new BacnetAddress(0, new byte[] { 10, 0, 0, 10, 0xBA, 0xC0 });

        // Simulate incoming message
        var handled = await handler.HandleIncomingMessageAsync(null!, remoteAddr, BacnetPduType.UnconfirmedRequest, apdu);
        Assert.True(handled);

        // Verify that DeviceAddressBinding got updated on local device
        var bindingsVal = deviceObj.GetPropertyValue(BacnetPropertyIdentifier.DeviceAddressBinding);
        Assert.NotNull(bindingsVal);
        var bindings = bindingsVal.Value.RawValue as BacnetAddressBinding[];
        Assert.NotNull(bindings);
        Assert.Single(bindings);
        Assert.Equal(remoteDeviceId, bindings[0].DeviceIdentifier);
        Assert.Equal(remoteAddr, bindings[0].DeviceAddress);
    }

    [Fact]
    public void DeviceAddressBinding_RoundtripEncodingDecoding_ShouldWork()
    {
        var originalBindings = new[]
        {
            new BacnetAddressBinding(new BacnetObjectId(BacnetObjectType.Device, 1001), new BacnetAddress(0, new byte[] { 192, 168, 1, 10, 0xBA, 0xC0 })),
            new BacnetAddressBinding(new BacnetObjectId(BacnetObjectType.Device, 1002), new BacnetAddress(2, new byte[] { 5 }))
        };

        var value = new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, originalBindings);

        // Encode using BacnetValueCodec
        var buffer = new byte[1024];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetValueCodec.TryWriteApplicationValue(ref writer, value));

        var encodedBytes = buffer.AsSpan(0, writer.WrittenBytes);

        // Decode using BacnetContextValueCodec
        var reader = new BacnetReader(encodedBytes);
        var decodedValue = BacnetContextValueCodec.TryDecode(ref reader, BacnetPropertyIdentifier.DeviceAddressBinding, out var decodedVal) ? decodedVal : null;

        Assert.NotNull(decodedValue);
        var decodedBindings = decodedValue.Value.RawValue as BacnetAddressBinding[];
        Assert.NotNull(decodedBindings);
        Assert.Equal(originalBindings.Length, decodedBindings.Length);

        for (int i = 0; i < originalBindings.Length; i++)
        {
            Assert.Equal(originalBindings[i].DeviceIdentifier, decodedBindings[i].DeviceIdentifier);
            Assert.Equal(originalBindings[i].DeviceAddress, decodedBindings[i].DeviceAddress);
        }
    }
}

