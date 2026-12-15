namespace Bacnet.Net.Mstp;

/// <summary>
/// Decides whether a queued NPDU is the reply to a received Data Expecting Reply frame, so a
/// node in ANSWER_DATA_REQUEST can send it at once (Clause 9.5.6.10, "the mechanism used to
/// determine this is a local matter"). Matches on the confirmed request's invoke ID.
/// </summary>
public static class MstpReplyMatcher
{
    public static bool IsReply(ReadOnlySpan<byte> requestNpdu, ReadOnlySpan<byte> candidateNpdu)
    {
        if (!TryGetApdu(candidateNpdu, out var candidate, out var candidateIsNetworkMessage) || candidateIsNetworkMessage)
        {
            return false;
        }

        if (!TryGetApdu(requestNpdu, out var request, out var requestIsNetworkMessage) || requestIsNetworkMessage || request.Length < 3)
        {
            // Not a decodable confirmed request: any non-request reply to the requester qualifies.
            return candidate.Length > 0 && (candidate[0] >> 4) != 0;
        }

        var requestType = request[0] >> 4;
        if (requestType != 0)
        {
            return false;
        }

        var invokeId = request[2];
        if (candidate.Length < 2)
        {
            return false;
        }

        return (candidate[0] >> 4) switch
        {
            2 or 3 or 5 or 6 or 7 => candidate[1] == invokeId, // SimpleACK, ComplexACK, Error, Reject, Abort
            4 => candidate[1] == invokeId,                     // SegmentACK for a segmented request
            _ => false
        };
    }

    /// <summary>Skips the NPDU header (Clause 6.2).</summary>
    public static bool TryGetApdu(ReadOnlySpan<byte> npdu, out ReadOnlySpan<byte> apdu, out bool isNetworkMessage)
    {
        apdu = default;
        isNetworkMessage = false;
        if (npdu.Length < 2 || npdu[0] != 0x01)
        {
            return false;
        }

        var control = npdu[1];
        var offset = 2;
        if ((control & 0x20) != 0)
        {
            if (npdu.Length < offset + 3)
            {
                return false;
            }

            offset += 3 + npdu[offset + 2];
        }

        if ((control & 0x08) != 0)
        {
            if (npdu.Length < offset + 3)
            {
                return false;
            }

            offset += 3 + npdu[offset + 2];
        }

        if ((control & 0x20) != 0)
        {
            offset++;
        }

        if (offset > npdu.Length)
        {
            return false;
        }

        isNetworkMessage = (control & 0x80) != 0;
        apdu = npdu[offset..];
        return true;
    }

    /// <summary>True when the NPDU's control octet has the data-expecting-reply bit set.</summary>
    public static bool ExpectsReply(ReadOnlySpan<byte> npdu) => npdu.Length >= 2 && npdu[0] == 0x01 && (npdu[1] & 0x04) != 0;
}
