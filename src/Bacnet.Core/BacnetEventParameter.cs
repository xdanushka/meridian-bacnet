using System;
using System.Collections.Generic;
using System.Linq;

namespace Bacnet.Core;

// =============================================================================
//  BACnetEventParameter — Abstract base (ASN.1 CHOICE)
// =============================================================================

/// <summary>
/// Abstract base for all BACnet event algorithm parameters.
/// Defined in ASHRAE 135-2020 as BACnetEventParameter.
/// </summary>
/// <remarks>
/// Each concrete subclass maps to exactly one CHOICE variant.
/// Use C# pattern matching to discriminate:
/// <code>
/// switch (parameter)
/// {
///     case BacnetEventParameter.OutOfRange p: ...
///     case BacnetEventParameter.ChangeOfBitstring p: ...
/// }
/// </code>
/// A sealed class hierarchy is used (rather than a struct) because every variant
/// contains at least one collection, which requires a heap allocation regardless.
/// </remarks>
public abstract class BacnetEventParameter
{
    /// <summary>Identifies the active algorithm type.</summary>
    public abstract BacnetEventParameterChoice Choice { get; }

    // Prevent external subclassing
    private BacnetEventParameter() { }

    // ==========================================================================
    // CHOICE [0] change-of-bitstring
    // ==========================================================================

    /// <summary>Parameters for the change-of-bitstring event algorithm.</summary>
    public sealed class ChangeOfBitstring : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.ChangeOfBitstring;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] Bitmask applied before comparing to alarm values.</summary>
        public BacnetBitString Bitmask { get; }

        /// <summary>[2] The set of bit string values that constitute an alarm condition.</summary>
        public ReadOnlyMemory<BacnetBitString> ListOfBitstringValues { get; }

        /// <summary>Initializes change-of-bitstring event parameters.</summary>
        public ChangeOfBitstring(uint timeDelay, BacnetBitString bitmask, BacnetBitString[] listOfBitstringValues)
        {
            TimeDelay = timeDelay;
            Bitmask = bitmask;
            ListOfBitstringValues = listOfBitstringValues;
        }

        public override string ToString() => 
            $"ChangeOfBitstring: Mask={Bitmask}, Values={{{string.Join(", ", ListOfBitstringValues.ToArray())}}} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [1] change-of-state
    // ==========================================================================

    /// <summary>Parameters for the change-of-state event algorithm.</summary>
    public sealed class ChangeOfState : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.ChangeOfState;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] The enumerated state values that constitute an alarm condition.</summary>
        public ReadOnlyMemory<BacnetPropertyStates> ListOfValues { get; }

        /// <summary>Initializes change-of-state event parameters.</summary>
        public ChangeOfState(uint timeDelay, BacnetPropertyStates[] listOfValues)
        {
            TimeDelay = timeDelay;
            ListOfValues = listOfValues;
        }

        public override string ToString() => 
            $"ChangeOfState: Values={{{string.Join(", ", ListOfValues.ToArray())}}} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [2] change-of-value
    // ==========================================================================

    /// <summary>COV criteria — either a bitmask or a real-valued increment.</summary>
    public readonly struct CovCriteria
    {
        /// <summary>True if this is a bitmask criterion; false if it is a referenced-property increment.</summary>
        public bool IsBitmask { get; }

        /// <summary>The bitmask. Valid when <see cref="IsBitmask"/> is true.</summary>
        public BacnetBitString Bitmask { get; }

        /// <summary>The increment threshold. Valid when <see cref="IsBitmask"/> is false.</summary>
        public float ReferencedPropertyIncrement { get; }

        /// <summary>Creates a bitmask COV criterion.</summary>
        public static CovCriteria FromBitmask(BacnetBitString bitmask) =>
            new(true, bitmask, 0f);

        /// <summary>Creates a referenced-property-increment COV criterion.</summary>
        public static CovCriteria FromIncrement(float increment) =>
            new(false, default, increment);

        private CovCriteria(bool isBitmask, BacnetBitString bitmask, float increment)
        {
            IsBitmask = isBitmask;
            Bitmask = bitmask;
            ReferencedPropertyIncrement = increment;
        }

        public override string ToString() => IsBitmask ? $"Mask={Bitmask}" : $"Increment={ReferencedPropertyIncrement}";
    }

    /// <summary>Parameters for the change-of-value event algorithm.</summary>
    public sealed class ChangeOfValue : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.ChangeOfValue;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] The COV detection criterion (bitmask or increment).</summary>
        public CovCriteria Criteria { get; }

        /// <summary>Initializes change-of-value event parameters.</summary>
        public ChangeOfValue(uint timeDelay, CovCriteria criteria)
        {
            TimeDelay = timeDelay;
            Criteria = criteria;
        }

        public override string ToString() => $"ChangeOfValue: {Criteria} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [3] command-failure
    // ==========================================================================

    /// <summary>Parameters for the command-failure event algorithm.</summary>
    public sealed class CommandFailure : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.CommandFailure;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] Reference to the feedback property to compare against the commanded value.</summary>
        public BacnetDeviceObjectPropertyReference FeedbackPropertyReference { get; }

        /// <summary>Initializes command-failure event parameters.</summary>
        public CommandFailure(uint timeDelay, BacnetDeviceObjectPropertyReference feedbackPropertyReference)
        {
            TimeDelay = timeDelay;
            FeedbackPropertyReference = feedbackPropertyReference;
        }

        public override string ToString() => 
            $"CommandFailure: Feedback={FeedbackPropertyReference} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [4] floating-limit
    // ==========================================================================

    /// <summary>Parameters for the floating-limit event algorithm.</summary>
    public sealed class FloatingLimit : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.FloatingLimit;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] Reference to the setpoint property.</summary>
        public BacnetDeviceObjectPropertyReference SetpointReference { get; }

        /// <summary>[2] The low differential limit.</summary>
        public float LowDiffLimit { get; }

        /// <summary>[3] The high differential limit.</summary>
        public float HighDiffLimit { get; }

        /// <summary>[4] The deadband around setpoint.</summary>
        public float Deadband { get; }

        /// <summary>Initializes floating-limit event parameters.</summary>
        public FloatingLimit(uint timeDelay, BacnetDeviceObjectPropertyReference setpointReference,
            float lowDiffLimit, float highDiffLimit, float deadband)
        {
            TimeDelay = timeDelay;
            SetpointReference = setpointReference;
            LowDiffLimit = lowDiffLimit;
            HighDiffLimit = highDiffLimit;
            Deadband = deadband;
        }

        public override string ToString() => 
            $"FloatingLimit: LowDiff={LowDiffLimit}, HighDiff={HighDiffLimit}, Deadband={Deadband}, Setpoint={SetpointReference} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [5] out-of-range
    // ==========================================================================

    /// <summary>Parameters for the out-of-range event algorithm.</summary>
    public sealed class OutOfRange : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.OutOfRange;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] Low limit threshold.</summary>
        public float LowLimit { get; }

        /// <summary>[2] High limit threshold.</summary>
        public float HighLimit { get; }

        /// <summary>[3] Deadband around the limits.</summary>
        public float Deadband { get; }

        /// <summary>Initializes out-of-range event parameters.</summary>
        public OutOfRange(uint timeDelay, float lowLimit, float highLimit, float deadband)
        {
            TimeDelay = timeDelay;
            LowLimit = lowLimit;
            HighLimit = highLimit;
            Deadband = deadband;
        }

        public override string ToString() => 
            $"OutOfRange: Low={LowLimit}, High={HighLimit}, Deadband={Deadband} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [8] change-of-life-safety
    // ==========================================================================

    /// <summary>Parameters for the change-of-life-safety event algorithm.</summary>
    public sealed class ChangeOfLifeSafety : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.ChangeOfLifeSafety;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] Life safety states that trigger a life-safety alarm.</summary>
        public ReadOnlyMemory<BacnetLifeSafetyState> ListOfLifeSafetyAlarmValues { get; }

        /// <summary>[2] Life safety states that trigger a general alarm.</summary>
        public ReadOnlyMemory<BacnetLifeSafetyState> ListOfAlarmValues { get; }

        /// <summary>[3] Reference to the mode property of the life safety object.</summary>
        public BacnetDeviceObjectPropertyReference ModePropertyReference { get; }

        /// <summary>Initializes change-of-life-safety event parameters.</summary>
        public ChangeOfLifeSafety(uint timeDelay,
            BacnetLifeSafetyState[] listOfLifeSafetyAlarmValues,
            BacnetLifeSafetyState[] listOfAlarmValues,
            BacnetDeviceObjectPropertyReference modePropertyReference)
        {
            TimeDelay = timeDelay;
            ListOfLifeSafetyAlarmValues = listOfLifeSafetyAlarmValues;
            ListOfAlarmValues = listOfAlarmValues;
            ModePropertyReference = modePropertyReference;
        }

        public override string ToString() => 
            $"ChangeOfLifeSafety: Alarms={{{string.Join(", ", ListOfLifeSafetyAlarmValues.ToArray())}}}, Mode={ModePropertyReference} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [9] extended
    // ==========================================================================

    /// <summary>Parameters for proprietary (vendor-extended) event algorithms.</summary>
    public sealed class Extended : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.Extended;

        /// <summary>[0] ASHRAE-assigned vendor identifier.</summary>
        public ushort VendorId { get; }

        /// <summary>[1] Vendor-specific event type number.</summary>
        public uint ExtendedEventType { get; }

        /// <summary>
        /// [2] Arbitrary list of parameters.
        /// Each element is a <see cref="BacnetValue"/> (for primitives) or a
        /// <see cref="BacnetDeviceObjectPropertyReference"/> (context tag 0).
        /// Stored as <c>object?</c> until the Phase 3 variant type is finalized.
        /// </summary>
        public ReadOnlyMemory<object?> Parameters { get; }

        /// <summary>Initializes extended event parameters.</summary>
        public Extended(ushort vendorId, uint extendedEventType, object?[] parameters)
        {
            VendorId = vendorId;
            ExtendedEventType = extendedEventType;
            Parameters = parameters;
        }

        public override string ToString() => $"Extended (Vendor {VendorId}, Type {ExtendedEventType})";
    }

    // ==========================================================================
    // CHOICE [10] buffer-ready
    // ==========================================================================

    /// <summary>Parameters for the buffer-ready event algorithm.</summary>
    public sealed class BufferReady : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.BufferReady;

        /// <summary>[0] Number of records that trigger the notification.</summary>
        public uint NotificationThreshold { get; }

        /// <summary>[1] Record count at the time of the previous notification.</summary>
        public uint PreviousNotificationCount { get; }

        /// <summary>Initializes buffer-ready event parameters.</summary>
        public BufferReady(uint notificationThreshold, uint previousNotificationCount)
        {
            NotificationThreshold = notificationThreshold;
            PreviousNotificationCount = previousNotificationCount;
        }

        public override string ToString() => 
            $"BufferReady: Threshold={NotificationThreshold}, Count={PreviousNotificationCount}";
    }

    // ==========================================================================
    // CHOICE [11] unsigned-range
    // ==========================================================================

    /// <summary>Parameters for the unsigned-range event algorithm.</summary>
    public sealed class UnsignedRange : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.UnsignedRange;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] Low limit threshold.</summary>
        public uint LowLimit { get; }

        /// <summary>[2] High limit threshold.</summary>
        public uint HighLimit { get; }

        /// <summary>Initializes unsigned-range event parameters.</summary>
        public UnsignedRange(uint timeDelay, uint lowLimit, uint highLimit)
        {
            TimeDelay = timeDelay;
            LowLimit = lowLimit;
            HighLimit = highLimit;
        }

        public override string ToString() => 
            $"UnsignedRange: Low={LowLimit}, High={HighLimit} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [13] access-event
    // ==========================================================================

    /// <summary>Parameters for the access-event event algorithm.</summary>
    public sealed class AccessEvent : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.AccessEvent;

        /// <summary>[0] Access events that trigger the alarm.</summary>
        public ReadOnlyMemory<BacnetAccessEvent> ListOfAccessEvents { get; }

        /// <summary>[1] Reference to the access-event-time property.</summary>
        public BacnetDeviceObjectPropertyReference AccessEventTimeReference { get; }

        /// <summary>Initializes access-event event parameters.</summary>
        public AccessEvent(BacnetAccessEvent[] listOfAccessEvents,
            BacnetDeviceObjectPropertyReference accessEventTimeReference)
        {
            ListOfAccessEvents = listOfAccessEvents;
            AccessEventTimeReference = accessEventTimeReference;
        }

        public override string ToString() => 
            $"AccessEvent: Events={{{string.Join(", ", ListOfAccessEvents.ToArray())}}}, TimeRef={AccessEventTimeReference}";
    }

    // ==========================================================================
    // CHOICE [14] double-out-of-range
    // ==========================================================================

    /// <summary>Parameters for the double-out-of-range event algorithm.</summary>
    public sealed class DoubleOutOfRange : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.DoubleOutOfRange;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] Low limit threshold (double precision).</summary>
        public double LowLimit { get; }

        /// <summary>[2] High limit threshold (double precision).</summary>
        public double HighLimit { get; }

        /// <summary>[3] Deadband around the limits (double precision).</summary>
        public double Deadband { get; }

        /// <summary>Initializes double-out-of-range event parameters.</summary>
        public DoubleOutOfRange(uint timeDelay, double lowLimit, double highLimit, double deadband)
        {
            TimeDelay = timeDelay;
            LowLimit = lowLimit;
            HighLimit = highLimit;
            Deadband = deadband;
        }

        public override string ToString() => 
            $"DoubleOutOfRange: Low={LowLimit}, High={HighLimit}, Deadband={Deadband} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [15] signed-out-of-range
    // ==========================================================================

    /// <summary>Parameters for the signed-out-of-range event algorithm.</summary>
    public sealed class SignedOutOfRange : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.SignedOutOfRange;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] Low signed limit.</summary>
        public int LowLimit { get; }

        /// <summary>[2] High signed limit.</summary>
        public int HighLimit { get; }

        /// <summary>[3] Deadband (unsigned).</summary>
        public uint Deadband { get; }

        /// <summary>Initializes signed-out-of-range event parameters.</summary>
        public SignedOutOfRange(uint timeDelay, int lowLimit, int highLimit, uint deadband)
        {
            TimeDelay = timeDelay;
            LowLimit = lowLimit;
            HighLimit = highLimit;
            Deadband = deadband;
        }

        public override string ToString() => 
            $"SignedOutOfRange: Low={LowLimit}, High={HighLimit}, Deadband={Deadband} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [16] unsigned-out-of-range
    // ==========================================================================

    /// <summary>Parameters for the unsigned-out-of-range event algorithm.</summary>
    public sealed class UnsignedOutOfRange : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.UnsignedOutOfRange;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] Low unsigned limit.</summary>
        public uint LowLimit { get; }

        /// <summary>[2] High unsigned limit.</summary>
        public uint HighLimit { get; }

        /// <summary>[3] Deadband (unsigned).</summary>
        public uint Deadband { get; }

        /// <summary>Initializes unsigned-out-of-range event parameters.</summary>
        public UnsignedOutOfRange(uint timeDelay, uint lowLimit, uint highLimit, uint deadband)
        {
            TimeDelay = timeDelay;
            LowLimit = lowLimit;
            HighLimit = highLimit;
            Deadband = deadband;
        }

        public override string ToString() => 
            $"UnsignedOutOfRange: Low={LowLimit}, High={HighLimit}, Deadband={Deadband} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [17] change-of-characterstring
    // ==========================================================================

    /// <summary>Parameters for the change-of-characterstring event algorithm.</summary>
    public sealed class ChangeOfCharacterstring : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.ChangeOfCharacterstring;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] String values that constitute an alarm condition.</summary>
        public ReadOnlyMemory<string> ListOfAlarmValues { get; }

        /// <summary>Initializes change-of-characterstring event parameters.</summary>
        public ChangeOfCharacterstring(uint timeDelay, string[] listOfAlarmValues)
        {
            TimeDelay = timeDelay;
            ListOfAlarmValues = listOfAlarmValues;
        }

        public override string ToString() => 
            $"ChangeOfCharacterstring: Values={{{string.Join(", ", ListOfAlarmValues.ToArray())}}} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [18] change-of-status-flags
    // ==========================================================================

    /// <summary>Parameters for the change-of-status-flags event algorithm.</summary>
    public sealed class ChangeOfStatusFlags : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.ChangeOfStatusFlags;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] Which status flags are monitored by this algorithm.</summary>
        public BacnetStatusFlags SelectedFlags { get; }

        /// <summary>Initializes change-of-status-flags event parameters.</summary>
        public ChangeOfStatusFlags(uint timeDelay, BacnetStatusFlags selectedFlags)
        {
            TimeDelay = timeDelay;
            SelectedFlags = selectedFlags;
        }

        public override string ToString() => $"ChangeOfStatusFlags: {SelectedFlags} (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [20] None
    // ==========================================================================

    /// <summary>Represents no event parameters (NULL). Used for change-of-reliability.</summary>
    public sealed class NoneParameter : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.None;

        /// <summary>The singleton instance.</summary>
        public static readonly NoneParameter Instance = new();

        public override string ToString() => "[None]";
    }

    // ==========================================================================
    // CHOICE [21] change-of-discrete-value
    // ==========================================================================

    /// <summary>Parameters for the change-of-discrete-value event algorithm.</summary>
    public sealed class ChangeOfDiscreteValue : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.ChangeOfDiscreteValue;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>Initializes change-of-discrete-value event parameters.</summary>
        public ChangeOfDiscreteValue(uint timeDelay)
        {
            TimeDelay = timeDelay;
        }

        public override string ToString() => $"ChangeOfDiscreteValue (Delay {TimeDelay}s)";
    }

    // ==========================================================================
    // CHOICE [22] change-of-timer
    // ==========================================================================

    /// <summary>Parameters for the change-of-timer event algorithm.</summary>
    public sealed class ChangeOfTimer : BacnetEventParameter
    {
        /// <inheritdoc/>
        public override BacnetEventParameterChoice Choice => BacnetEventParameterChoice.ChangeOfTimer;

        /// <summary>[0] Delay in seconds before the alarm is generated.</summary>
        public uint TimeDelay { get; }

        /// <summary>[1] Timer states that constitute an alarm condition.</summary>
        public ReadOnlyMemory<BacnetTimerState> AlarmValues { get; }

        /// <summary>[2] Reference to the update-time property.</summary>
        public BacnetDeviceObjectPropertyReference UpdateTimeReference { get; }

        /// <summary>Initializes change-of-timer event parameters.</summary>
        public ChangeOfTimer(uint timeDelay, BacnetTimerState[] alarmValues,
            BacnetDeviceObjectPropertyReference updateTimeReference)
        {
            TimeDelay = timeDelay;
            AlarmValues = alarmValues;
            UpdateTimeReference = updateTimeReference;
        }

        public override string ToString() => 
            $"ChangeOfTimer: Alarms={{{string.Join(", ", AlarmValues.ToArray())}}}, UpdateRef={UpdateTimeReference} (Delay {TimeDelay}s)";
    }
}
