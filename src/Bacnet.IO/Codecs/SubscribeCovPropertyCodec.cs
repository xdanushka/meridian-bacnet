using System;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Handles serialization and deserialization of SubscribeCOVProperty confirmed service requests.
/// </summary>
public static class SubscribeCovPropertyCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.SubscribeCovProperty request)
    {
        if (!writer.TryWriteContextUnsigned(0, request.SubscriberProcessIdentifier)) return false;
        if (!writer.TryWriteContextObjectId(1, request.MonitoredObjectIdentifier)) return false;

        if (!writer.TryWriteOpeningTag(2)) return false;
        if (!writer.TryWriteContextEnumerated(0, (uint)request.MonitoredPropertyIdentifier.PropertyIdentifier)) return false;
        if (request.MonitoredPropertyIdentifier.PropertyArrayIndex.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(1, request.MonitoredPropertyIdentifier.PropertyArrayIndex.Value))
                return false;
        }
        if (!writer.TryWriteClosingTag(2)) return false;

        if (request.IssueConfirmedNotifications.HasValue)
        {
            if (!writer.TryWriteBooleanContext(3, request.IssueConfirmedNotifications.Value)) return false;
        }

        if (request.Lifetime.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(4, request.Lifetime.Value)) return false;
        }

        if (request.CovIncrement.HasValue)
        {
            if (!writer.TryWriteContextReal(5, request.CovIncrement.Value)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.SubscribeCovProperty? request)
    {
        request = null;

        if (!reader.TryReadContextUnsigned(0, out ulong procIdVal)) return false;
        uint processId = (uint)procIdVal;

        if (!reader.TryReadTag(out var tag1) || tag1.TagNumber != 1 || !tag1.IsContextSpecific) return false;
        if (!reader.TryReadObjectId(out var monitoredId)) return false;

        if (!reader.TryReadTag(out var propOpening) || propOpening.TagNumber != 2 || !propOpening.IsOpeningTag)
            return false;

        if (!reader.TryReadContextEnumerated(0, out uint propIdVal)) return false;
        var propertyId = (BacnetPropertyIdentifier)propIdVal;

        uint? arrayIndex = null;
        if (reader.TryPeekTag(out var arrayTag) && arrayTag.TagNumber == 1 && arrayTag.IsContextSpecific)
        {
            if (!reader.TryReadContextUnsigned(1, out ulong idxVal)) return false;
            arrayIndex = (uint)idxVal;
        }

        if (!reader.TryReadTag(out var propClosing) || !propClosing.IsClosingTagOf(2)) return false;

        BacnetPropertyReference propertyReference = arrayIndex.HasValue
            ? new BacnetPropertyReference(propertyId, arrayIndex.Value)
            : new BacnetPropertyReference(propertyId);

        bool? issueConfirmed = null;
        if (reader.TryPeekTag(out var confirmedTag) && confirmedTag.TagNumber == 3 && confirmedTag.IsContextSpecific)
        {
            if (!reader.TryReadContextBoolean(3, out bool confirmedVal)) return false;
            issueConfirmed = confirmedVal;
        }

        uint? lifetime = null;
        if (reader.TryPeekTag(out var lifetimeTag) && lifetimeTag.TagNumber == 4 && lifetimeTag.IsContextSpecific)
        {
            if (!reader.TryReadContextUnsigned(4, out ulong lifeVal)) return false;
            lifetime = (uint)lifeVal;
        }

        float? covIncrement = null;
        if (reader.TryPeekTag(out var incrementTag) && incrementTag.TagNumber == 5 && incrementTag.IsContextSpecific)
        {
            if (!reader.TryReadContextReal(5, out float incrementVal)) return false;
            covIncrement = incrementVal;
        }

        request = new BacnetConfirmedServiceRequest.SubscribeCovProperty(
            processId,
            monitoredId,
            propertyReference,
            issueConfirmed,
            lifetime,
            covIncrement);

        return true;
    }
}
