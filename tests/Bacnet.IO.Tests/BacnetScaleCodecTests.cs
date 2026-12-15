using Bacnet.Core;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Xunit;

namespace Bacnet.IO.Tests;

public class BacnetScaleCodecTests
{
    [Fact]
    public void FloatScale_RoundTrips()
    {
        var input = BacnetScale.FromFloat(1.5f);

        var buffer = new byte[64];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetScaleCodec.TryEncode(ref writer, input));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetScaleCodec.TryDecode(ref reader, out var decoded));

        Assert.Equal(BacnetScaleChoice.FloatScale, decoded.Choice);
        Assert.Equal(1.5f, decoded.FloatScale);
    }

    [Fact]
    public void IntegerScale_RoundTrips()
    {
        var input = BacnetScale.FromInteger(-3);

        var buffer = new byte[64];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetScaleCodec.TryEncode(ref writer, input));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetScaleCodec.TryDecode(ref reader, out var decoded));

        Assert.Equal(BacnetScaleChoice.IntegerScale, decoded.Choice);
        Assert.Equal(-3, decoded.IntegerScale);
    }
}
