using System;
using System.Runtime.InteropServices;

namespace Bacnet.Core;

/// <summary>
/// Represents a BACnet property state value — one of many possible enumerated or primitive types.
/// Defined in ASHRAE 135-2020 as BACnetPropertyStates.
/// </summary>
/// <remarks>
/// Implemented as a zero-allocation explicit-layout union. All valid payload types
/// (bool, enum : ushort, uint, int) fit within 4 bytes, so no heap allocation is required.
/// Use the static factory methods (<c>From*</c>) to create instances.
/// </remarks>
[StructLayout(LayoutKind.Explicit)]
public readonly struct BacnetPropertyStates : IEquatable<BacnetPropertyStates>
{
    [FieldOffset(0)]
    private readonly BacnetPropertyStatesChoice _choice;

    // All payload types overlap at offset 4 — they all fit in 4 bytes.
    [FieldOffset(4)]
    private readonly uint _uintValue;

    [FieldOffset(4)]
    private readonly int _intValue;

    /// <summary>Gets the active CHOICE variant.</summary>
    public BacnetPropertyStatesChoice Choice => _choice;

    private BacnetPropertyStates(BacnetPropertyStatesChoice choice, uint rawValue) : this()
    {
        _choice = choice;
        _uintValue = rawValue;
    }

    private BacnetPropertyStates(BacnetPropertyStatesChoice choice, int rawValue) : this()
    {
        _choice = choice;
        _intValue = rawValue;
    }

    // -----------------------------------------------
    // Factory methods — one per CHOICE variant
    // -----------------------------------------------

    /// <summary>Creates a boolean-value state.</summary>
    public static BacnetPropertyStates FromBoolean(bool value) =>
        new(BacnetPropertyStatesChoice.BooleanValue, value ? 1u : 0u);

    /// <summary>Creates a binary-value state.</summary>
    public static BacnetPropertyStates FromBinaryValue(BacnetBinaryPV value) =>
        new(BacnetPropertyStatesChoice.BinaryValue, (uint)value);

    /// <summary>Creates an event-type state.</summary>
    public static BacnetPropertyStates FromEventType(BacnetEventType value) =>
        new(BacnetPropertyStatesChoice.EventType, (uint)value);

    /// <summary>Creates a polarity state.</summary>
    public static BacnetPropertyStates FromPolarity(BacnetPolarity value) =>
        new(BacnetPropertyStatesChoice.Polarity, (uint)value);

    /// <summary>Creates a program-change state.</summary>
    public static BacnetPropertyStates FromProgramChange(BacnetProgramRequest value) =>
        new(BacnetPropertyStatesChoice.ProgramChange, (uint)value);

    /// <summary>Creates a program-state state.</summary>
    public static BacnetPropertyStates FromProgramState(BacnetProgramState value) =>
        new(BacnetPropertyStatesChoice.ProgramState, (uint)value);

    /// <summary>Creates a reason-for-halt state.</summary>
    public static BacnetPropertyStates FromReasonForHalt(BacnetProgramError value) =>
        new(BacnetPropertyStatesChoice.ReasonForHalt, (uint)value);

    /// <summary>Creates a reliability state.</summary>
    public static BacnetPropertyStates FromReliability(BacnetReliability value) =>
        new(BacnetPropertyStatesChoice.Reliability, (uint)value);

    /// <summary>Creates an event-state state.</summary>
    public static BacnetPropertyStates FromEventState(BacnetEventState value) =>
        new(BacnetPropertyStatesChoice.State, (uint)value);

    /// <summary>Creates a system-status state.</summary>
    public static BacnetPropertyStates FromSystemStatus(BacnetDeviceStatus value) =>
        new(BacnetPropertyStatesChoice.SystemStatus, (uint)value);

    /// <summary>Creates an engineering-units state.</summary>
    public static BacnetPropertyStates FromUnits(BacnetEngineeringUnits value) =>
        new(BacnetPropertyStatesChoice.Units, (uint)value);

    /// <summary>Creates an unsigned-value state.</summary>
    public static BacnetPropertyStates FromUnsigned(uint value) =>
        new(BacnetPropertyStatesChoice.UnsignedValue, value);

    /// <summary>Creates a life-safety-mode state.</summary>
    public static BacnetPropertyStates FromLifeSafetyMode(BacnetLifeSafetyMode value) =>
        new(BacnetPropertyStatesChoice.LifeSafetyMode, (uint)value);

    /// <summary>Creates a life-safety-state state.</summary>
    public static BacnetPropertyStates FromLifeSafetyState(BacnetLifeSafetyState value) =>
        new(BacnetPropertyStatesChoice.LifeSafetyState, (uint)value);

    /// <summary>Creates a restart-reason state.</summary>
    public static BacnetPropertyStates FromRestartReason(BacnetRestartReason value) =>
        new(BacnetPropertyStatesChoice.RestartReason, (uint)value);

    /// <summary>Creates a door-alarm-state state.</summary>
    public static BacnetPropertyStates FromDoorAlarmState(BacnetDoorAlarmState value) =>
        new(BacnetPropertyStatesChoice.DoorAlarmState, (uint)value);

    /// <summary>Creates an action state.</summary>
    public static BacnetPropertyStates FromAction(BacnetAction value) =>
        new(BacnetPropertyStatesChoice.Action, (uint)value);

    /// <summary>Creates a door-secured-status state.</summary>
    public static BacnetPropertyStates FromDoorSecuredStatus(BacnetDoorSecuredStatus value) =>
        new(BacnetPropertyStatesChoice.DoorSecuredStatus, (uint)value);

    /// <summary>Creates a door-status state.</summary>
    public static BacnetPropertyStates FromDoorStatus(BacnetDoorStatus value) =>
        new(BacnetPropertyStatesChoice.DoorStatus, (uint)value);

    /// <summary>Creates a door-value state.</summary>
    public static BacnetPropertyStates FromDoorValue(BacnetDoorValue value) =>
        new(BacnetPropertyStatesChoice.DoorValue, (uint)value);

    /// <summary>Creates a file-access-method state.</summary>
    public static BacnetPropertyStates FromFileAccessMethod(BacnetFileAccessMethod value) =>
        new(BacnetPropertyStatesChoice.FileAccessMethod, (uint)value);

    /// <summary>Creates a lock-status state.</summary>
    public static BacnetPropertyStates FromLockStatus(BacnetLockStatus value) =>
        new(BacnetPropertyStatesChoice.LockStatus, (uint)value);

    /// <summary>Creates a life-safety-operation state.</summary>
    public static BacnetPropertyStates FromLifeSafetyOperation(BacnetLifeSafetyOperation value) =>
        new(BacnetPropertyStatesChoice.LifeSafetyOperation, (uint)value);

    /// <summary>Creates a maintenance state.</summary>
    public static BacnetPropertyStates FromMaintenance(BacnetMaintenance value) =>
        new(BacnetPropertyStatesChoice.Maintenance, (uint)value);

    /// <summary>Creates a node-type state.</summary>
    public static BacnetPropertyStates FromNodeType(BacnetNodeType value) =>
        new(BacnetPropertyStatesChoice.NodeType, (uint)value);

    /// <summary>Creates a notify-type state.</summary>
    public static BacnetPropertyStates FromNotifyType(BacnetNotifyType value) =>
        new(BacnetPropertyStatesChoice.NotifyType, (uint)value);

    /// <summary>Creates a shed-state state.</summary>
    public static BacnetPropertyStates FromShedState(BacnetShedState value) =>
        new(BacnetPropertyStatesChoice.ShedState, (uint)value);

    /// <summary>Creates a silenced-state state.</summary>
    public static BacnetPropertyStates FromSilencedState(BacnetSilencedState value) =>
        new(BacnetPropertyStatesChoice.SilencedState, (uint)value);

    /// <summary>Creates an access-event state.</summary>
    public static BacnetPropertyStates FromAccessEvent(BacnetAccessEvent value) =>
        new(BacnetPropertyStatesChoice.AccessEvent, (uint)value);

    /// <summary>Creates a zone-occupancy-state state.</summary>
    public static BacnetPropertyStates FromZoneOccupancyState(BacnetAccessZoneOccupancyState value) =>
        new(BacnetPropertyStatesChoice.ZoneOccupancyState, (uint)value);

    /// <summary>Creates an access-credential-disable-reason state.</summary>
    public static BacnetPropertyStates FromAccessCredentialDisableReason(BacnetAccessCredentialDisableReason value) =>
        new(BacnetPropertyStatesChoice.AccessCredentialDisableReason, (uint)value);

    /// <summary>Creates an access-credential-disable state.</summary>
    public static BacnetPropertyStates FromAccessCredentialDisable(BacnetAccessCredentialDisable value) =>
        new(BacnetPropertyStatesChoice.AccessCredentialDisable, (uint)value);

    /// <summary>Creates an authentication-status state.</summary>
    public static BacnetPropertyStates FromAuthenticationStatus(BacnetAuthenticationStatus value) =>
        new(BacnetPropertyStatesChoice.AuthenticationStatus, (uint)value);

    /// <summary>Creates a backup-state state.</summary>
    public static BacnetPropertyStates FromBackupState(BacnetBackupState value) =>
        new(BacnetPropertyStatesChoice.BackupState, (uint)value);

    /// <summary>Creates a write-status state.</summary>
    public static BacnetPropertyStates FromWriteStatus(BacnetWriteStatus value) =>
        new(BacnetPropertyStatesChoice.WriteStatus, (uint)value);

    /// <summary>Creates a lighting-in-progress state.</summary>
    public static BacnetPropertyStates FromLightingInProgress(BacnetLightingInProgress value) =>
        new(BacnetPropertyStatesChoice.LightingInProgress, (uint)value);

    /// <summary>Creates a lighting-operation state.</summary>
    public static BacnetPropertyStates FromLightingOperation(BacnetLightingOperation value) =>
        new(BacnetPropertyStatesChoice.LightingOperation, (uint)value);

    /// <summary>Creates a lighting-transition state.</summary>
    public static BacnetPropertyStates FromLightingTransition(BacnetLightingTransition value) =>
        new(BacnetPropertyStatesChoice.LightingTransition, (uint)value);

    /// <summary>Creates a signed integer-value state.</summary>
    public static BacnetPropertyStates FromInteger(int value) =>
        new(BacnetPropertyStatesChoice.IntegerValue, value);

    /// <summary>Creates a binary-lighting-value state.</summary>
    public static BacnetPropertyStates FromBinaryLightingValue(BacnetBinaryLightingPV value) =>
        new(BacnetPropertyStatesChoice.BinaryLightingValue, (uint)value);

    /// <summary>Creates a timer-state state.</summary>
    public static BacnetPropertyStates FromTimerState(BacnetTimerState value) =>
        new(BacnetPropertyStatesChoice.TimerState, (uint)value);

    /// <summary>Creates a timer-transition state.</summary>
    public static BacnetPropertyStates FromTimerTransition(BacnetTimerTransition value) =>
        new(BacnetPropertyStatesChoice.TimerTransition, (uint)value);

    /// <summary>Creates a BACnet-IP-mode state.</summary>
    public static BacnetPropertyStates FromBacnetIpMode(BacnetIPMode value) =>
        new(BacnetPropertyStatesChoice.BacnetIpMode, (uint)value);

    /// <summary>Creates a network-port-command state.</summary>
    public static BacnetPropertyStates FromNetworkPortCommand(BacnetNetworkPortCommand value) =>
        new(BacnetPropertyStatesChoice.NetworkPortCommand, (uint)value);

    /// <summary>Creates a network-type state.</summary>
    public static BacnetPropertyStates FromNetworkType(BacnetNetworkType value) =>
        new(BacnetPropertyStatesChoice.NetworkType, (uint)value);

    /// <summary>
    /// Creates a state for any enumerated or unsigned CHOICE variant from its raw value.
    /// Use this for variants without a dedicated factory (e.g. lift and escalator states)
    /// and for proprietary choices (64–254).
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Thrown for <see cref="BacnetPropertyStatesChoice.BooleanValue"/> and
    /// <see cref="BacnetPropertyStatesChoice.IntegerValue"/>, which have dedicated factories.
    /// </exception>
    public static BacnetPropertyStates FromRaw(BacnetPropertyStatesChoice choice, uint value)
    {
        if (choice is BacnetPropertyStatesChoice.BooleanValue or BacnetPropertyStatesChoice.IntegerValue)
            throw new ArgumentException($"Use the dedicated factory for {choice}.", nameof(choice));
        return new(choice, value);
    }

    // -----------------------------------------------
    // Raw accessors (used by codec)
    // -----------------------------------------------

    /// <summary>Gets the raw unsigned payload. Applies to all non-integer variants.</summary>
    public uint RawUintValue => _uintValue;

    /// <summary>Gets the raw signed payload. Applies to the IntegerValue variant.</summary>
    public int RawIntValue => _intValue;

    // -----------------------------------------------
    // Equality
    // -----------------------------------------------

    /// <inheritdoc/>
    public bool Equals(BacnetPropertyStates other) =>
        _choice == other._choice && _uintValue == other._uintValue;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is BacnetPropertyStates other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(_choice, _uintValue);

    /// <inheritdoc/>
    public override string ToString() => $"[{_choice}] {_uintValue}";

    /// <summary>Determines if two states are equal.</summary>
    public static bool operator ==(BacnetPropertyStates left, BacnetPropertyStates right) => left.Equals(right);

    /// <summary>Determines if two states are not equal.</summary>
    public static bool operator !=(BacnetPropertyStates left, BacnetPropertyStates right) => !left.Equals(right);
}
