using System;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.IO.Codecs;

public static class ReinitializeDeviceCodec
{
    public static bool TryEncode(ref BacnetWriter writer, BacnetConfirmedServiceRequest.ReinitializeDevice request)
    {
        // [0] reinitializedStateOfDevice (ENUMERATED)
        if (!writer.TryWriteContextEnumerated(0, (uint)request.ReinitializedStateOfDevice)) return false;

        // [1] password (CharacterString, optional)
        if (request.Password != null)
        {
            if (!writer.TryWriteContextCharacterString(1, request.Password)) return false;
        }

        return true;
    }

    public static bool TryDecode(ref BacnetReader reader, out BacnetConfirmedServiceRequest.ReinitializeDevice? request)
    {
        request = null;
        BacnetReinitializedState state = default;
        string? password = null;
        bool hasState = false;

        while (reader.RemainingBytes > 0)
        {
            if (!reader.TryReadTag(out var tag)) break;

            if (tag.IsContextSpecific)
            {
                switch (tag.TagNumber)
                {
                    case 0:
                        if (!reader.TryReadEnumerated(tag.LengthValueType, out uint stateVal)) return false;
                        state = (BacnetReinitializedState)stateVal;
                        hasState = true;
                        break;
                    case 1:
                        if (!reader.TryReadCharacterString(tag.LengthValueType, out string pwd)) return false;
                        password = pwd;
                        break;
                    default:
                        if (!reader.TryReadBytes((int)tag.LengthValueType, out _)) return false;
                        break;
                }
            }
        }

        if (hasState)
        {
            request = new BacnetConfirmedServiceRequest.ReinitializeDevice(state, password);
            return true;
        }

        return false;
    }
}
