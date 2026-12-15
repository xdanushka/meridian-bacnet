using System;
using System.IO;
using Bacnet.Core;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Xunit;

namespace Bacnet.IO.Tests;

public class BacnetNameValueCodecTests
{
    [Fact]
    public void Test_BacnetNameValue_RoundTrip_WithoutValue()
    {
        var input = new BacnetNameValue("semantic-tag-only", null);

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetNameValueCodec.TryEncode(ref writer, input));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetNameValueCodec.TryDecode(ref reader, out var decoded));

        Assert.Equal(input.Name, decoded.Name);
        Assert.Null(decoded.Value);
    }

    [Fact]
    public void Test_BacnetNameValue_RoundTrip_WithValue()
    {
        var input = new BacnetNameValue("zone-temp", BacnetValue.FromReal(22.5f));

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetNameValueCodec.TryEncode(ref writer, input));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetNameValueCodec.TryDecode(ref reader, out var decoded));

        Assert.Equal(input.Name, decoded.Name);
        Assert.NotNull(decoded.Value);
        Assert.Equal(BacnetApplicationTags.Real, decoded.Value.Value.Tag);
        Assert.Equal(22.5f, (float)decoded.Value.Value.RawValue!);
    }

    [Fact]
    public void Test_BacnetNameValue_Wrapped_RoundTrip()
    {
        var input = new BacnetNameValue("device-tag", BacnetValue.FromString("hvac-chiller"));

        var buffer = new byte[512];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetNameValueCodec.TryEncodeWrapped(ref writer, 3, input));

        var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
        Assert.True(BacnetNameValueCodec.TryDecodeWrapped(ref reader, 3, out var decoded));

        Assert.Equal(input.Name, decoded.Name);
        Assert.NotNull(decoded.Value);
        Assert.Equal(BacnetApplicationTags.CharacterString, decoded.Value.Value.Tag);
        Assert.Equal("hvac-chiller", decoded.Value.Value.RawValue?.ToString());
    }
}
