using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class BacnetResultFlagsTests
{
    [Fact]
    public void ToBitString_ShouldMapBitPositionsCorrectly()
    {
        var flags = BacnetResultFlags.FirstItem | BacnetResultFlags.MoreItems;
        var bs = flags.ToBitString(bitCount: 3);

        Assert.Equal(3, bs.BitCount);
        Assert.True(bs[0]);   // first-item  (bit 0)
        Assert.False(bs[1]);  // last-item   (bit 1)
        Assert.True(bs[2]);   // more-items  (bit 2)
    }

    [Fact]
    public void ToFlags_ShouldRoundTripCorrectly()
    {
        var original = BacnetResultFlags.LastItem | BacnetResultFlags.MoreItems;
        var bs = original.ToBitString(bitCount: 3);
        var roundTripped = bs.ToFlags<BacnetResultFlags>();

        Assert.Equal(original, roundTripped);
    }

    [Fact]
    public void WireEncoding_ShouldMatchBacnetStandard()
    {
        // BACnetResultFlags: first-item=1, more-items=1, last-item=0
        // Wire bits: [1, 0, 1] → byte = 1010_0000 = 0xA0, unused = 5
        var flags = BacnetResultFlags.FirstItem | BacnetResultFlags.MoreItems;
        var bs = flags.ToBitString(bitCount: 3);

        Span<byte> wireBytes = stackalloc byte[bs.ByteCount];
        bs.CopyWireBytesTo(wireBytes);

        Assert.Equal(5, bs.UnusedBits);
        Assert.Equal(0xA0, wireBytes[0]);
    }

    [Fact]
    public void None_ShouldProduceAllZeroBitString()
    {
        var bs = BacnetResultFlags.None.ToBitString(bitCount: 3);

        Assert.False(bs[0]);
        Assert.False(bs[1]);
        Assert.False(bs[2]);
    }
}
