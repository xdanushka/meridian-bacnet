using System;
using Bacnet.Core;
using Bacnet.IO;

namespace Bacnet.IO.Codecs;

/// <summary>
/// Encodes and decodes BACnetPropertyStates CHOICE values.
/// Each variant in the choice is represented by a specific context tag.
/// </summary>
public static class BacnetPropertyStatesCodec
{
    /// <summary>
    /// Attempts to decode a BACnetPropertyStates value from the current reader position.
    /// Each variant maps to a context tag (0-49).
    /// </summary>
    public static bool TryDecode(ref BacnetReader reader, out BacnetPropertyStates result)
    {
        result = default;
        if (!reader.TryPeekTag(out var tag) || !tag.IsContextSpecific) return false;

        var choice = (BacnetPropertyStatesChoice)tag.TagNumber;
        reader.TryReadTag(out _);

        switch (choice)
        {
            case BacnetPropertyStatesChoice.BooleanValue:
                result = BacnetPropertyStates.FromBoolean(tag.LengthValueType != 0);
                return true;

            case BacnetPropertyStatesChoice.IntegerValue:
                if (!reader.TryReadSigned(tag.LengthValueType, out long sVal)) return false;
                result = BacnetPropertyStates.FromInteger((int)sVal);
                return true;

            // Most other variants are either Unsigned or Enumerated (both 4-byte max unsigned)
            default:
                if (!reader.TryReadUnsigned(tag.LengthValueType, out ulong uVal)) return false;
                
                // We use a private constructor or factory to map the raw uint back to the choice
                // Since BacnetPropertyStates is an explicit layout, we can use FromUnsigned as a catch-all
                // for the underlying union storage, but we need to ensure the Choice is correct.
                // However, BacnetPropertyStates factory methods are type-safe.
                
                // For simplicity and since they all map to uint storage in the struct:
                // We'll use a hack to create the struct with the correct Choice enum.
                result = CreateFromRaw(choice, (uint)uVal);
                return true;
        }
    }

    /// <summary>
    /// Encodes a BACnetPropertyStates value into the writer buffer.
    /// </summary>
    public static bool TryEncode(ref BacnetWriter writer, BacnetPropertyStates value)
    {
        var choice = (byte)value.Choice;
        if (value.Choice == BacnetPropertyStatesChoice.BooleanValue)
        {
            return writer.TryWriteBooleanContext(choice, value.RawUintValue != 0);
        }
        if (value.Choice == BacnetPropertyStatesChoice.IntegerValue)
        {
            return writer.TryWriteContextSigned(choice, value.RawIntValue);
        }
        
        // Everything else is treated as an Unsigned context tag
        return writer.TryWriteContextUnsigned(choice, value.RawUintValue);
    }

    /// <summary>
    /// Uses reflection-free "hack" (since it's internal to the assembly) or just a big switch.
    /// A switch is safer and more performant.
    /// </summary>
    private static BacnetPropertyStates CreateFromRaw(BacnetPropertyStatesChoice choice, uint value)
    {
        return choice switch
        {
            BacnetPropertyStatesChoice.BinaryValue => BacnetPropertyStates.FromBinaryValue((BacnetBinaryPV)value),
            BacnetPropertyStatesChoice.EventType => BacnetPropertyStates.FromEventType((BacnetEventType)value),
            BacnetPropertyStatesChoice.Polarity => BacnetPropertyStates.FromPolarity((BacnetPolarity)value),
            BacnetPropertyStatesChoice.ProgramChange => BacnetPropertyStates.FromProgramChange((BacnetProgramRequest)value),
            BacnetPropertyStatesChoice.ProgramState => BacnetPropertyStates.FromProgramState((BacnetProgramState)value),
            BacnetPropertyStatesChoice.ReasonForHalt => BacnetPropertyStates.FromReasonForHalt((BacnetProgramError)value),
            BacnetPropertyStatesChoice.Reliability => BacnetPropertyStates.FromReliability((BacnetReliability)value),
            BacnetPropertyStatesChoice.State => BacnetPropertyStates.FromEventState((BacnetEventState)value),
            BacnetPropertyStatesChoice.SystemStatus => BacnetPropertyStates.FromSystemStatus((BacnetDeviceStatus)value),
            BacnetPropertyStatesChoice.Units => BacnetPropertyStates.FromUnits((BacnetEngineeringUnits)value),
            BacnetPropertyStatesChoice.UnsignedValue => BacnetPropertyStates.FromUnsigned(value),
            BacnetPropertyStatesChoice.LifeSafetyMode => BacnetPropertyStates.FromLifeSafetyMode((BacnetLifeSafetyMode)value),
            BacnetPropertyStatesChoice.LifeSafetyState => BacnetPropertyStates.FromLifeSafetyState((BacnetLifeSafetyState)value),
            BacnetPropertyStatesChoice.RestartReason => BacnetPropertyStates.FromRestartReason((BacnetRestartReason)value),
            BacnetPropertyStatesChoice.DoorAlarmState => BacnetPropertyStates.FromDoorAlarmState((BacnetDoorAlarmState)value),
            BacnetPropertyStatesChoice.Action => BacnetPropertyStates.FromAction((BacnetAction)value),
            BacnetPropertyStatesChoice.DoorSecuredStatus => BacnetPropertyStates.FromDoorSecuredStatus((BacnetDoorSecuredStatus)value),
            BacnetPropertyStatesChoice.DoorStatus => BacnetPropertyStates.FromDoorStatus((BacnetDoorStatus)value),
            BacnetPropertyStatesChoice.DoorValue => BacnetPropertyStates.FromDoorValue((BacnetDoorValue)value),
            BacnetPropertyStatesChoice.FileAccessMethod => BacnetPropertyStates.FromFileAccessMethod((BacnetFileAccessMethod)value),
            BacnetPropertyStatesChoice.LockStatus => BacnetPropertyStates.FromLockStatus((BacnetLockStatus)value),
            BacnetPropertyStatesChoice.LifeSafetyOperation => BacnetPropertyStates.FromLifeSafetyOperation((BacnetLifeSafetyOperation)value),
            BacnetPropertyStatesChoice.Maintenance => BacnetPropertyStates.FromMaintenance((BacnetMaintenance)value),
            BacnetPropertyStatesChoice.NodeType => BacnetPropertyStates.FromNodeType((BacnetNodeType)value),
            BacnetPropertyStatesChoice.NotifyType => BacnetPropertyStates.FromNotifyType((BacnetNotifyType)value),
            BacnetPropertyStatesChoice.ShedState => BacnetPropertyStates.FromShedState((BacnetShedState)value),
            BacnetPropertyStatesChoice.SilencedState => BacnetPropertyStates.FromSilencedState((BacnetSilencedState)value),
            BacnetPropertyStatesChoice.AccessEvent => BacnetPropertyStates.FromAccessEvent((BacnetAccessEvent)value),
            BacnetPropertyStatesChoice.ZoneOccupancyState => BacnetPropertyStates.FromZoneOccupancyState((BacnetAccessZoneOccupancyState)value),
            BacnetPropertyStatesChoice.AccessCredentialDisableReason => BacnetPropertyStates.FromAccessCredentialDisableReason((BacnetAccessCredentialDisableReason)value),
            BacnetPropertyStatesChoice.AccessCredentialDisable => BacnetPropertyStates.FromAccessCredentialDisable((BacnetAccessCredentialDisable)value),
            BacnetPropertyStatesChoice.AuthenticationStatus => BacnetPropertyStates.FromAuthenticationStatus((BacnetAuthenticationStatus)value),
            BacnetPropertyStatesChoice.BackupState => BacnetPropertyStates.FromBackupState((BacnetBackupState)value),
            BacnetPropertyStatesChoice.WriteStatus => BacnetPropertyStates.FromWriteStatus((BacnetWriteStatus)value),
            BacnetPropertyStatesChoice.LightingInProgress => BacnetPropertyStates.FromLightingInProgress((BacnetLightingInProgress)value),
            BacnetPropertyStatesChoice.LightingOperation => BacnetPropertyStates.FromLightingOperation((BacnetLightingOperation)value),
            BacnetPropertyStatesChoice.LightingTransition => BacnetPropertyStates.FromLightingTransition((BacnetLightingTransition)value),
            BacnetPropertyStatesChoice.BinaryLightingValue => BacnetPropertyStates.FromBinaryLightingValue((BacnetBinaryLightingPV)value),
            BacnetPropertyStatesChoice.TimerState => BacnetPropertyStates.FromTimerState((BacnetTimerState)value),
            BacnetPropertyStatesChoice.TimerTransition => BacnetPropertyStates.FromTimerTransition((BacnetTimerTransition)value),
            BacnetPropertyStatesChoice.BacnetIpMode => BacnetPropertyStates.FromBacnetIpMode((BacnetIPMode)value),
            BacnetPropertyStatesChoice.NetworkPortCommand => BacnetPropertyStates.FromNetworkPortCommand((BacnetNetworkPortCommand)value),
            BacnetPropertyStatesChoice.NetworkType => BacnetPropertyStates.FromNetworkType((BacnetNetworkType)value),
            // Variants without a dedicated factory keep their own choice tag.
            _ => BacnetPropertyStates.FromRaw(choice, value)
        };
    }
}
