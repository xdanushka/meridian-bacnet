using Bacnet.Client.Database;
using Bacnet.Client.Exceptions;
using Bacnet.Core;

namespace Bacnet.IO.Tests;

public class NetworkPortObjectTests
{
    private static NetworkPortObject CreateMstp()
    {
        var port = new NetworkPortObject(new BacnetObjectId(BacnetObjectType.NetworkPort, 1), BacnetNetworkType.Mstp);
        port.ConfigureMstp(macAddress: 5, maxMaster: 64, maxInfoFrames: 3, baudRate: 38400, networkNumber: 2001, apduLength: 1476);
        return port;
    }

    [Fact]
    public void Mstp_port_exposes_link_settings()
    {
        var port = CreateMstp();
        Assert.Equal((uint)BacnetNetworkType.Mstp, Convert.ToUInt32(port.GetPropertyValue(BacnetPropertyIdentifier.NetworkType)!.Value.RawValue));
        Assert.Equal(new byte[] { 5 }, (byte[])port.GetPropertyValue(BacnetPropertyIdentifier.MacAddress)!.Value.RawValue!);
        Assert.Equal(64u, Convert.ToUInt32(port.GetPropertyValue(BacnetPropertyIdentifier.MaxMaster)!.Value.RawValue));
        Assert.Equal(3u, Convert.ToUInt32(port.GetPropertyValue(BacnetPropertyIdentifier.MaxInfoFrames)!.Value.RawValue));
        Assert.Equal(38400f, (float)port.GetPropertyValue(BacnetPropertyIdentifier.LinkSpeed)!.Value.RawValue!);
        Assert.Equal(2001u, Convert.ToUInt32(port.GetPropertyValue(BacnetPropertyIdentifier.NetworkNumber)!.Value.RawValue));
        Assert.Equal(1476u, Convert.ToUInt32(port.GetPropertyValue(BacnetPropertyIdentifier.ApduLength)!.Value.RawValue));
        Assert.NotNull(port.GetProperty(BacnetPropertyIdentifier.ProtocolLevel));
        Assert.False((bool)port.GetPropertyValue(BacnetPropertyIdentifier.ChangesPending)!.Value.RawValue!);
    }

    [Fact]
    public void Writing_a_link_setting_sets_changes_pending_and_raises_an_event()
    {
        var port = CreateMstp();
        BacnetPropertyIdentifier? written = null;
        port.LinkSettingWritten += (_, id) => written = id;

        port.WriteProperty(BacnetPropertyIdentifier.MaxMaster, BacnetValue.FromUnsigned(32));

        Assert.Equal(BacnetPropertyIdentifier.MaxMaster, written);
        Assert.True((bool)port.GetPropertyValue(BacnetPropertyIdentifier.ChangesPending)!.Value.RawValue!);
    }

    [Fact]
    public void Out_of_range_writes_are_rejected()
    {
        var port = CreateMstp();
        Assert.Throws<BacnetPropertyWriteException>(() => port.WriteProperty(BacnetPropertyIdentifier.MaxMaster, BacnetValue.FromUnsigned(200)));
        Assert.Throws<BacnetPropertyWriteException>(() => port.WriteProperty(BacnetPropertyIdentifier.MacAddress,
            new BacnetValue(BacnetApplicationTags.OctetString, new byte[] { 255 })));
        Assert.Throws<BacnetPropertyWriteException>(() => port.WriteProperty(BacnetPropertyIdentifier.MacAddress,
            new BacnetValue(BacnetApplicationTags.OctetString, new byte[] { 1, 2 })));
    }

    [Fact]
    public void Ip_port_has_no_mstp_properties()
    {
        var port = new NetworkPortObject(new BacnetObjectId(BacnetObjectType.NetworkPort, 1));
        Assert.Null(port.GetProperty(BacnetPropertyIdentifier.MaxMaster));
        Assert.NotNull(port.GetProperty(BacnetPropertyIdentifier.MacAddress));
    }

    [Fact]
    public void Factory_creates_network_port_objects()
    {
        var factory = new BacnetObjectFactory();
        var database = new BacnetObjectDatabase(factory);
        Assert.IsType<NetworkPortObject>(factory.CreateObject(new BacnetObjectId(BacnetObjectType.NetworkPort, 3), database));
    }
}
