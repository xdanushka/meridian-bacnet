using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class BacnetAddressTests
{
    [Fact]
    public void Constructor_ShouldInitializeCorrectly()
    {
        var mac = new byte[] { 192, 168, 1, 100, 0xBA, 0xC0 }; // 6 byte IP MAC
        var address = new BacnetAddress(10, mac);

        Assert.Equal(10, address.NetworkNumber);
        Assert.Equal(6, address.MacLength);
        Assert.False(address.IsMacBroadcast);
        Assert.True(address.GetMacBytes().SequenceEqual(mac));
    }

    [Fact]
    public void Broadcast_ShouldHaveZeroLength()
    {
        var address = BacnetAddress.CreateBroadcast(5);

        Assert.Equal(5, address.NetworkNumber);
        Assert.Equal(0, address.MacLength);
        Assert.True(address.IsMacBroadcast);
        Assert.Empty(address.GetMacBytes());
    }

    [Fact]
    public void Constructor_ShouldThrow_IfMacTooLong()
    {
        var longMac = new byte[19]; // Above 18
        Assert.Throws<ArgumentOutOfRangeException>(() => new BacnetAddress(1, longMac));
    }

    [Fact]
    public void Equality_ShouldWorkProperly()
    {
        var mac = new byte[] { 0x01, 0x02 };
        var a1 = new BacnetAddress(20, mac);
        var a2 = new BacnetAddress(20, mac);
        var a3 = new BacnetAddress(21, mac);
        var a4 = new BacnetAddress(20, new byte[] { 0x01, 0x03 });

        Assert.Equal(a1, a2);
        Assert.True(a1 == a2);
        Assert.NotEqual(a1, a3);
        Assert.True(a1 != a3);
        Assert.NotEqual(a1, a4);
        Assert.True(a1 != a4);
    }
}
