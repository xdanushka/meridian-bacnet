namespace Bacnet.Core;


/// <summary>
/// Defines the specific state of a life safety point or life safety zone.
/// Based on ASHRAE Standard 135-2020.
/// Enumerated values 0-255 are reserved for definition by ASHRAE.
/// Enumerated values 256-65535 may be used by others subject to Clause 23 constraints.
/// </summary>
public enum BacnetLifeSafetyState : ushort
{
    /// <summary>The system is in a normal, quiet state.</summary>
    Quiet = 0,

    /// <summary>A condition exists that may lead to an alarm.</summary>
    PreAlarm = 1,

    /// <summary>A full alarm condition exists.</summary>
    Alarm = 2,

    /// <summary>A fault has been detected in the sensing or control logic.</summary>
    Fault = 3,

    /// <summary>A fault exists simultaneously with a pre-alarm condition.</summary>
    FaultPreAlarm = 4,

    /// <summary>A fault exists simultaneously with an alarm condition.</summary>
    FaultAlarm = 5,

    /// <summary>The system or point is not ready to provide life safety monitoring.</summary>
    NotReady = 6,

    /// <summary>The point or zone is active (e.g., a door is open or a motion sensor is tripped).</summary>
    Active = 7,

    /// <summary>A tamper condition (e.g., enclosure opened) has been detected.</summary>
    Tamper = 8,

    /// <summary>An alarm condition triggered during a system test.</summary>
    TestAlarm = 9,

    /// <summary>An active condition triggered during a system test.</summary>
    TestActive = 10,

    /// <summary>A fault condition detected during a system test.</summary>
    TestFault = 11,

    /// <summary>A combined fault and alarm condition detected during a system test.</summary>
    TestFaultAlarm = 12,

    /// <summary>A holdup alarm has been triggered.</summary>
    Holdup = 13,

    /// <summary>A duress condition has been signaled.</summary>
    Duress = 14,

    /// <summary>An alarm specifically resulting from a tamper event.</summary>
    TamperAlarm = 15,

    /// <summary>The system is in an abnormal state not covered by other enums.</summary>
    Abnormal = 16,

    /// <summary>The system is running on emergency/backup power.</summary>
    EmergencyPower = 17,

    /// <summary>The transition to an alarm state is being intentionally delayed.</summary>
    Delayed = 18,

    /// <summary>The sensor or device is physically or logically blocked.</summary>
    Blocked = 19,

    /// <summary>A local alarm is active (restricted to a specific area).</summary>
    LocalAlarm = 20,

    /// <summary>A general building-wide alarm is active.</summary>
    GeneralAlarm = 21,

    /// <summary>A supervisory condition exists (e.g., a valve is closed that should be open).</summary>
    Supervisory = 22,

    /// <summary>A supervisory condition triggered during a system test.</summary>
    TestSupervisory = 23,

    /// <summary>The system is operating in a mode other than its default mode.</summary>
    NonDefaultMode = 24,

    // --- OEO (Occupant Evacuation Operation) States ---

    /// <summary>OEO: Occupant Evacuation Operation is unavailable.</summary>
    OeoUnavailable = 25,

    /// <summary>OEO: Occupant Evacuation Operation alarm is active.</summary>
    OeoAlarm = 26,

    /// <summary>OEO: Elevator Phase 1 recall is active.</summary>
    OeoPhase1Recall = 27,

    /// <summary>OEO: Evacuation is in progress.</summary>
    OeoEvacuate = 28,

    /// <summary>OEO: This area/elevator is unaffected by the current OEO event.</summary>
    OeoUnaffected = 29,

    // --- OEO Test States ---

    /// <summary>OEO Unavailable state triggered during test.</summary>
    TestOeoUnavailable = 30,

    /// <summary>OEO Alarm state triggered during test.</summary>
    TestOeoAlarm = 31,

    /// <summary>OEO Phase 1 Recall triggered during test.</summary>
    TestOeoPhase1Recall = 32,

    /// <summary>OEO Evacuate state triggered during test.</summary>
    TestOeoEvacuate = 33,

    /// <summary>OEO Unaffected state triggered during test.</summary>
    TestOeoUnaffected = 34
}
