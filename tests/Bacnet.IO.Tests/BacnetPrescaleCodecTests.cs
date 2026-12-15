using Bacnet.Core;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Xunit;

namespace Bacnet.IO.Tests;

public class BacnetPrescaleCodecTests
{
    [Fact]
    public void Prescale_RoundTrips()
    {
        var input = new BacnetPrescale(2, 15);

        var buffer = new byte[64];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetPrescaleCodec.TryEncode(ref writer, input));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetPrescaleCodec.TryDecode(ref reader, out var decoded));

        Assert.Equal(2u, decoded.Multiplier);
        Assert.Equal(15u, decoded.ModuloDivide);
    }
}

public class BacnetAccumulatorRecordCodecTests
{
    [Fact]
    public void AccumulatorRecord_RoundTrips()
    {
        var timestamp = BacnetDateTime.FromDateTime(new DateTime(2026, 9, 13, 8, 30, 0));
        var input = new BacnetAccumulatorRecord(
            timestamp,
            presentValue: 42,
            accumulatedValue: 7,
            BacnetAccumulatorStatus.Normal);

        var buffer = new byte[128];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetAccumulatorRecordCodec.TryEncode(ref writer, input));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetAccumulatorRecordCodec.TryDecode(ref reader, out var decoded));

        Assert.Equal(timestamp, decoded.Timestamp);
        Assert.Equal(42u, decoded.PresentValue);
        Assert.Equal(7u, decoded.AccumulatedValue);
        Assert.Equal(BacnetAccumulatorStatus.Normal, decoded.AccumulatorStatus);
    }
}
