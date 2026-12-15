using System;
using Bacnet.Core;
using Xunit;

namespace Bacnet.Core.Tests;

public class BacnetBitStringTests
{
    [Fact]
    public void FromBits_ShouldSetBitCountCorrectly()
    {
        var bs = BacnetBitString.FromBits([true, false, true, false]);

        Assert.Equal(4, bs.BitCount);
        Assert.Equal(1, bs.ByteCount);   // 4 bits = 1 byte
        Assert.Equal(4, bs.UnusedBits);  // 8 - 4 = 4 unused bits in last byte
    }

    [Fact]
    public void Indexer_ShouldReturnCorrectBits()
    {
        // BACnet StatusFlags: {in-alarm=1, fault=0, overridden=1, out-of-service=0}
        var bs = BacnetBitString.FromBits([true, false, true, false]);

        Assert.True(bs[0]);  // in-alarm
        Assert.False(bs[1]); // fault
        Assert.True(bs[2]);  // overridden
        Assert.False(bs[3]); // out-of-service
    }

    [Fact]
    public void FromWireBytes_ShouldRoundTripCorrectly()
    {
        // Wire encoding of 4-bit "1010": unused=4, data=0xA0
        var bs = BacnetBitString.FromWireBytes(unusedBits: 4, data: [0xA0]);

        Assert.Equal(4, bs.BitCount);
        Assert.True(bs[0]);
        Assert.False(bs[1]);
        Assert.True(bs[2]);
        Assert.False(bs[3]);
    }

    [Fact]
    public void CopyWireBytesTo_ShouldProduceCorrectBytes()
    {
        // Build "1010" (4 bits), expect wire byte = 0xA0 with 4 unused bits
        var bs = BacnetBitString.FromBits([true, false, true, false]);
        Span<byte> wireBytes = stackalloc byte[bs.ByteCount];

        bs.CopyWireBytesTo(wireBytes);

        Assert.Equal(0xA0, wireBytes[0]);
        Assert.Equal((byte)4, bs.UnusedBits);
    }

    [Fact]
    public void MultiByteString_ShouldRoundTripCorrectly()
    {
        // 10 bits: "1100110011" → 2 bytes, 6 unused in last
        bool[] sourceBits = [true, true, false, false, true, true, false, false, true, true];
        var bs = BacnetBitString.FromBits(sourceBits);

        Assert.Equal(10, bs.BitCount);
        Assert.Equal(2, bs.ByteCount);
        Assert.Equal(6, bs.UnusedBits);

        for (int i = 0; i < sourceBits.Length; i++)
            Assert.Equal(sourceBits[i], bs[i]);
    }

    [Fact]
    public void WithBitSet_ShouldReturnNewInstance()
    {
        var bs = BacnetBitString.FromBits([false, false, false, false]);
        var modified = bs.WithBitSet(2);

        Assert.False(bs[2]);     // original unchanged (immutable)
        Assert.True(modified[2]);
    }

    [Fact]
    public void WithBitCleared_ShouldReturnNewInstance()
    {
        var bs = BacnetBitString.FromBits([true, true, true, true]);
        var modified = bs.WithBitCleared(1);

        Assert.True(bs[1]);       // original unchanged
        Assert.False(modified[1]);
    }

    [Fact]
    public void Equality_ShouldObeyBitsAndCount()
    {
        var a = BacnetBitString.FromBits([true, false, true]);
        var b = BacnetBitString.FromBits([true, false, true]);
        var c = BacnetBitString.FromBits([true, true, true]);

        Assert.Equal(a, b);
        Assert.True(a == b);
        Assert.NotEqual(a, c);
        Assert.True(a != c);
    }

    [Fact]
    public void MoreThan64Bits_IsSupported()
    {
        var bits = new bool[65];
        bits[0] = true;
        bits[64] = true;

        var bs = BacnetBitString.FromBits(bits);

        Assert.Equal(65, bs.BitCount);
        Assert.True(bs[0]);
        Assert.True(bs[64]);
        Assert.False(bs[63]);
    }
}
