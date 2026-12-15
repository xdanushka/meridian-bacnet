using System;
using Bacnet.Core;
using Bacnet.IO;
using Bacnet.IO.Codecs;

namespace Bacnet.IO.Tests;

public class BacnetLogRecordCodecTests
{
    [Fact]
    public void LogStatusRecord_EncodesWithoutStatusFlagsField()
    {
        var record = new BacnetLogRecord(
            BacnetDateTime.FromDateTime(new DateTime(2026, 7, 18, 9, 14, 21)),
            BacnetLogStatus.LogDisabled,
            default);

        var encoded = Encode(record);
        var logStatusOnly = Encode(new BacnetLogRecord(
            BacnetDateTime.FromDateTime(new DateTime(2026, 7, 18, 9, 14, 21)),
            BacnetLogStatus.LogDisabled,
            BacnetStatusFlags.None.ToBitString(4)));

        Assert.Equal(encoded, logStatusOnly);
    }

    [Fact]
    public void ValueRecord_WithStatusFlags_IsLongerThanWithout()
    {
        var timestamp = BacnetDateTime.FromDateTime(new DateTime(2026, 7, 18, 9, 14, 8));
        var withoutFlags = Encode(new BacnetLogRecord(timestamp, BacnetValue.FromReal(0f), default));
        var withFlags = Encode(new BacnetLogRecord(
            timestamp,
            BacnetValue.FromReal(0f),
            BacnetStatusFlags.None.ToBitString(4)));

        Assert.True(withFlags.Length > withoutFlags.Length);
    }

    private static byte[] Encode(BacnetLogRecord record)
    {
        Span<byte> buffer = stackalloc byte[128];
        var writer = new BacnetWriter(buffer);
        Assert.True(BacnetLogRecordCodec.TryEncode(ref writer, record));
        return buffer[..writer.WrittenBytes].ToArray();
    }
}
