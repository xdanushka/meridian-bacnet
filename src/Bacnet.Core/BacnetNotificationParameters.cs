using System;

namespace Bacnet.Core;

/// <summary>
/// Represents BACnetNotificationParameters Choice type.
/// Defined in ASHRAE 135-2020.
/// </summary>
public class BacnetNotificationParameters
{
    public BacnetEventParameterChoice Choice { get; }

    // out-of-range fields:
    public float? ExceedingValue { get; }
    public BacnetBitString? OutOfRangeStatusFlags { get; }
    public float? Deadband { get; }
    public float? ExceededLimit { get; }

    // change-of-state fields:
    public uint? NewState { get; }
    public BacnetBitString? ChangeOfStateStatusFlags { get; }

    // buffer-ready fields:
    public uint? BufferReadyNotificationThreshold { get; }
    public uint? BufferReadyPreviousNotificationCount { get; }

    // raw fallback:
    public ReadOnlyMemory<byte> Payload { get; }

    public BacnetNotificationParameters(ReadOnlyMemory<byte> payload)
    {
        Choice = BacnetEventParameterChoice.None;
        Payload = payload;
    }

    private BacnetNotificationParameters(
        BacnetEventParameterChoice choice,
        float? exceedingValue = null,
        BacnetBitString? outOfRangeStatusFlags = null,
        float? deadband = null,
        float? exceededLimit = null,
        uint? newState = null,
        BacnetBitString? changeOfStateStatusFlags = null,
        uint? bufferReadyNotificationThreshold = null,
        uint? bufferReadyPreviousNotificationCount = null)
    {
        Choice = choice;
        ExceedingValue = exceedingValue;
        OutOfRangeStatusFlags = outOfRangeStatusFlags;
        Deadband = deadband;
        ExceededLimit = exceededLimit;
        NewState = newState;
        ChangeOfStateStatusFlags = changeOfStateStatusFlags;
        BufferReadyNotificationThreshold = bufferReadyNotificationThreshold;
        BufferReadyPreviousNotificationCount = bufferReadyPreviousNotificationCount;
        Payload = ReadOnlyMemory<byte>.Empty;
    }

    public static BacnetNotificationParameters CreateOutOfRange(float exceedingValue, BacnetBitString statusFlags, float deadband, float exceededLimit)
    {
        return new BacnetNotificationParameters(
            BacnetEventParameterChoice.OutOfRange,
            exceedingValue: exceedingValue,
            outOfRangeStatusFlags: statusFlags,
            deadband: deadband,
            exceededLimit: exceededLimit
        );
    }

    public static BacnetNotificationParameters CreateChangeOfState(uint newState, BacnetBitString statusFlags)
    {
        return new BacnetNotificationParameters(
            BacnetEventParameterChoice.ChangeOfState,
            newState: newState,
            changeOfStateStatusFlags: statusFlags
        );
    }

    public static BacnetNotificationParameters CreateBufferReady(
        uint notificationThreshold,
        uint previousNotificationCount)
    {
        return new BacnetNotificationParameters(
            BacnetEventParameterChoice.BufferReady,
            bufferReadyNotificationThreshold: notificationThreshold,
            bufferReadyPreviousNotificationCount: previousNotificationCount);
    }
}
