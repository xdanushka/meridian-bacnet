using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnet DeviceCommunicationControl requests (ASHRAE 135 Clause 16.1).
/// </summary>
public static class DeviceCommunicationControlCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.DeviceCommunicationControl request)
    {
        if (request.TimeDuration.HasValue)
        {
            if (!writer.TryWriteContextUnsigned(0, request.TimeDuration.Value)) return false;
        }

        if (!writer.TryWriteContextEnumerated(1, (uint)request.EnableDisable)) return false;

        if (request.Password != null)
        {
            if (!writer.TryWriteContextCharacterString(2, request.Password)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.DeviceCommunicationControl? request)
    {
        request = null;
        ushort? timeDuration = null;
        BacnetEnableDisableChoice enableDisable = default;
        string? password = null;
        bool hasEnableDisable = false;

        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryReadTag(out var tag)) break;

            if (!tag.IsContextSpecific)
                continue;

            switch (tag.TagNumber)
            {
                case 0:
                    if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong duration)) return false;
                    timeDuration = (ushort)duration;
                    break;
                case 1:
                    if (!reader.TryReadEnumerated(tag.LengthValueType, out uint choice)) return false;
                    enableDisable = (BacnetEnableDisableChoice)choice;
                    hasEnableDisable = true;
                    break;
                case 2:
                    if (!reader.TryReadCharacterString(tag.LengthValueType, out string pwd)) return false;
                    password = pwd;
                    break;
                default:
                    if (!reader.TryReadBytes((int)tag.LengthValueType, out _)) return false;
                    break;
            }
        }

        if (!hasEnableDisable)
            return false;

        request = new BacnetConfirmedServiceRequest.DeviceCommunicationControl(enableDisable, timeDuration, password);
        return true;
    }
}
