using System;
using System.Linq;

namespace Bacnet.Core;

// =============================================================================
//  BACnetFaultParameter — Abstract base (ASN.1 CHOICE)
// =============================================================================

/// <summary>
/// Abstract base for all BACnet fault algorithms.
/// Defined in ASHRAE 135-2020 as BACnetFaultParameter.
/// </summary>
public abstract class BacnetFaultParameter
{
    /// <summary>Identifies the active fault algorithm type.</summary>
    public abstract BacnetFaultType Choice { get; }

    private BacnetFaultParameter() { }

    // ==========================================================================
    // CHOICE [0] none
    // ==========================================================================
    public sealed class NoneFault : BacnetFaultParameter
    {
        public override BacnetFaultType Choice => BacnetFaultType.None;
        public static readonly NoneFault Instance = new();
        public override string ToString() => "[None]";
    }

    // ==========================================================================
    // CHOICE [1] fault-characterstring
    // ==========================================================================
    public sealed class FaultCharacterstring : BacnetFaultParameter
    {
        public override BacnetFaultType Choice => BacnetFaultType.FaultCharacterstring;
        public ReadOnlyMemory<string> ListOfFaultValues { get; }

        public FaultCharacterstring(string[] listOfFaultValues)
        {
            ListOfFaultValues = listOfFaultValues;
        }

        public override string ToString() => $"FaultCharacterstring: {{{string.Join(", ", ListOfFaultValues.ToArray())}}}";
    }

    // ==========================================================================
    // CHOICE [2] fault-extended (Skipped for now, similar to EventExtended)
    // ==========================================================================
    public sealed class FaultExtended : BacnetFaultParameter
    {
        public override BacnetFaultType Choice => BacnetFaultType.FaultExtended;
        public ushort VendorId { get; }
        public uint ExtendedFaultType { get; }
        public object?[] Parameters { get; }

        public FaultExtended(ushort vendorId, uint extendedFaultType, object?[] parameters)
        {
            VendorId = vendorId;
            ExtendedFaultType = extendedFaultType;
            Parameters = parameters;
        }

        public override string ToString() => $"FaultExtended: Vendor={VendorId}, Type={ExtendedFaultType}";
    }

    // ==========================================================================
    // CHOICE [3] fault-life-safety
    // ==========================================================================
    public sealed class FaultLifeSafety : BacnetFaultParameter
    {
        public override BacnetFaultType Choice => BacnetFaultType.FaultLifeSafety;
        public ReadOnlyMemory<BacnetLifeSafetyState> ListOfFaultValues { get; }
        public BacnetDeviceObjectPropertyReference ModePropertyReference { get; }

        public FaultLifeSafety(BacnetLifeSafetyState[] listOfFaultValues, BacnetDeviceObjectPropertyReference modePropertyReference)
        {
            ListOfFaultValues = listOfFaultValues;
            ModePropertyReference = modePropertyReference;
        }

        public override string ToString() => $"FaultLifeSafety: Values={{{string.Join(", ", ListOfFaultValues.ToArray())}}}, Mode={ModePropertyReference}";
    }

    // ==========================================================================
    // CHOICE [4] fault-state
    // ==========================================================================
    public sealed class FaultState : BacnetFaultParameter
    {
        public override BacnetFaultType Choice => BacnetFaultType.FaultState;
        public ReadOnlyMemory<BacnetPropertyStates> ListOfFaultValues { get; }

        public FaultState(BacnetPropertyStates[] listOfFaultValues)
        {
            ListOfFaultValues = listOfFaultValues;
        }

        public override string ToString() => $"FaultState: Values={{{string.Join(", ", ListOfFaultValues.ToArray())}}}";
    }

    // ==========================================================================
    // CHOICE [5] fault-status-flags
    // ==========================================================================
    public sealed class FaultStatusFlags : BacnetFaultParameter
    {
        public override BacnetFaultType Choice => BacnetFaultType.FaultStatusFlags;
        public BacnetDeviceObjectPropertyReference StatusFlagsReference { get; }

        public FaultStatusFlags(BacnetDeviceObjectPropertyReference statusFlagsReference)
        {
            StatusFlagsReference = statusFlagsReference;
        }

        public override string ToString() => $"FaultStatusFlags: Ref={StatusFlagsReference}";
    }

    // ==========================================================================
    // CHOICE [6] fault-out-of-range
    // ==========================================================================
    public readonly struct RangeLimit
    {
        public object Value { get; }
        public RangeLimit(object value) => Value = value;
        public override string ToString() => Value?.ToString() ?? "null";
    }

    public sealed class FaultOutOfRange : BacnetFaultParameter
    {
        public override BacnetFaultType Choice => BacnetFaultType.FaultOutOfRange;
        public RangeLimit MinNormalValue { get; }
        public RangeLimit MaxNormalValue { get; }

        public FaultOutOfRange(RangeLimit min, RangeLimit max)
        {
            MinNormalValue = min;
            MaxNormalValue = max;
        }

        public override string ToString() => $"FaultOutOfRange: Min={MinNormalValue}, Max={MaxNormalValue}";
    }

    // ==========================================================================
    // CHOICE [7] fault-listed
    // ==========================================================================
    public sealed class FaultListed : BacnetFaultParameter
    {
        public override BacnetFaultType Choice => BacnetFaultType.FaultListed;
        public BacnetDeviceObjectPropertyReference FaultListReference { get; }

        public FaultListed(BacnetDeviceObjectPropertyReference faultListReference)
        {
            FaultListReference = faultListReference;
        }

        public override string ToString() => $"FaultListed: Ref={FaultListReference}";
    }
}
