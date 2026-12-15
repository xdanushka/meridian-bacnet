using System;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles serialization and deserialization of SubscribeCOV confirmed service requests.
/// </summary>
public static class SubscribeCovCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.SubscribeCov request)
    {
        // [0] subscriberProcessIdentifier
        if (!writer.TryWriteContextUnsigned(0, request.SubscriberProcessIdentifier)) return false;

        // [1] monitoredObjectIdentifier
        if (!writer.TryWriteContextObjectId(1, request.MonitoredObjectIdentifier)) return false;

        // [2] issueConfirmedNotifications (Optional)
        if (request.IssueConfirmedNotifications.HasValue)
        {
            if (!writer.TryWriteBooleanContext(2, request.IssueConfirmedNotifications.Value)) return false;
        }

        // [3] lifetime (Optional)
        if (request.Lifetime.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(3, request.Lifetime.Value)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.SubscribeCov? request)
    {
        request = null;
        
        // [0] subscriberProcessIdentifier
        if (!reader.TryReadContextUnsigned(0, out ulong procIdVal)) return false;
        uint processId = (uint)procIdVal;

        // [1] monitoredObjectIdentifier
        if (!reader.TryReadTag(out var tag1) || tag1.TagNumber != 1 || !tag1.IsContextSpecific) return false;
        if (!reader.TryReadObjectId(out var monitoredId)) return false;

        bool? issueConfirmed = null;
        // [2] issueConfirmedNotifications (Optional)
        if (reader.TryPeekTag(out var tag2) && tag2.TagNumber == 2 && tag2.IsContextSpecific)
        {
            if (!reader.TryReadContextBoolean(2, out bool bVal)) return false;
            issueConfirmed = bVal;
        }

        uint? lifetime = null;
        // [3] lifetime (Optional)
        if (reader.TryPeekTag(out var tag3) && tag3.TagNumber == 3 && tag3.IsContextSpecific)
        {
            if (!reader.TryReadContextUnsigned(3, out ulong lifeVal)) return false;
            lifetime = (uint)lifeVal;
        }

        request = new BacnetConfirmedServiceRequest.SubscribeCov(
            processId,
            monitoredId,
            issueConfirmed,
            lifetime);
        return true;
    }
}
