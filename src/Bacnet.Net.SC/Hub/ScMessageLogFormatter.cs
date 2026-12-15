namespace Bacnet.Net.SC.Hub;

internal static class ScMessageLogFormatter
{
    public static string FormatSummary(ScMessage message)
    {
        var originating = message.Originating?.ToString() ?? "-";
        var destination = message.Destination?.ToString() ?? "-";
        return $"{message.Function} msgId=0x{message.MessageId:X4} ctrl={message.Control} orig={originating} dest={destination} payload={message.Payload.Length}B";
    }

    public static string FormatHex(ReadOnlySpan<byte> data, int maxBytes = 64)
    {
        if (data.IsEmpty)
        {
            return "(empty)";
        }

        var length = Math.Min(data.Length, maxBytes);
        var hex = Convert.ToHexString(data[..length]);
        return data.Length > maxBytes ? $"{hex}... (+{data.Length - maxBytes}B)" : hex;
    }
}
