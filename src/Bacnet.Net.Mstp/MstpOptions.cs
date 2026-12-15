namespace Bacnet.Net.Mstp;

public enum MstpRole
{
    /// <summary>Takes part in token passing; can start conversations.</summary>
    Master,

    /// <summary>Only answers requests addressed to it; cannot start conversations.</summary>
    Slave
}

/// <summary>Settings of one MS/TP node (Clause 9 parameters).</summary>
public sealed class MstpOptions
{
    /// <summary>This station's address (TS): 0-127 for masters, 0-254 for slaves.</summary>
    public byte MacAddress { get; set; } = 1;

    public MstpRole Role { get; set; } = MstpRole.Master;

    /// <summary>Highest master address polled for (Nmax_master).</summary>
    public byte MaxMaster { get; set; } = MstpConstants.MaxMasterAddress;

    /// <summary>Data frames sent per token (Nmax_info_frames).</summary>
    public byte MaxInfoFrames { get; set; } = 1;

    /// <summary>Line speed. On a virtual bus, 0 delivers frames without line delay.</summary>
    public int BaudRate { get; set; } = MstpConstants.DefaultBaudRate;

    /// <summary>
    /// Send NPDUs longer than 501 octets as extended (COBS) frames, Clause 9.10. Extended frames
    /// are always accepted on receive.
    /// </summary>
    public bool ExtendedFrames { get; set; } = true;

    /// <summary>Tno_token: bus silence after which the token is assumed lost.</summary>
    public TimeSpan NoTokenTimeout { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>Treply_timeout: wait for the start of a reply (255-300 ms).</summary>
    public TimeSpan ReplyTimeout { get; set; } = TimeSpan.FromMilliseconds(300);

    /// <summary>Treply_delay: time the upper layer has to produce a reply before Reply Postponed (max 250 ms).</summary>
    public TimeSpan ReplyDelay { get; set; } = TimeSpan.FromMilliseconds(200);

    /// <summary>Tusage_timeout: wait for a successor to use the token or answer a poll (20-100 ms).</summary>
    public TimeSpan UsageTimeout { get; set; } = TimeSpan.FromMilliseconds(50);

    /// <summary>Tslot: time per address when generating a token.</summary>
    public TimeSpan SlotTime { get; set; } = TimeSpan.FromMilliseconds(10);

    /// <summary>Tframe_abort: maximum gap between octets of one frame (max 100 ms).</summary>
    public TimeSpan FrameAbort { get; set; } = TimeSpan.FromMilliseconds(100);

    /// <summary>Frames waiting for the token; further sends fail.</summary>
    public int MaxQueueLength { get; set; } = 512;

    /// <summary>Outgoing frames older than this are dropped instead of sent.</summary>
    public TimeSpan MaxQueueAge { get; set; } = TimeSpan.FromSeconds(10);

    public MstpOptions Clone() => (MstpOptions)MemberwiseClone();

    /// <summary>Settings tuned for an in-process virtual bus (exact timing, no USB latency).</summary>
    public static MstpOptions ForVirtualBus(byte macAddress, MstpRole role = MstpRole.Master) => new()
    {
        MacAddress = macAddress,
        Role = role,
        UsageTimeout = TimeSpan.FromMilliseconds(20),
        ReplyTimeout = TimeSpan.FromMilliseconds(255)
    };

    /// <summary>Validation problems, empty when the settings are usable.</summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (Role == MstpRole.Master && MacAddress > MstpConstants.MaxMasterAddress)
        {
            errors.Add($"A master's MAC address must be 0-127 (is {MacAddress}).");
        }

        if (MacAddress == MstpConstants.Broadcast)
        {
            errors.Add("MAC address 255 is the broadcast address.");
        }

        if (MaxMaster is 0 or > MstpConstants.MaxMasterAddress)
        {
            errors.Add($"Max_Master must be 1-127 (is {MaxMaster}).");
        }

        if (Role == MstpRole.Master && MacAddress > MaxMaster)
        {
            errors.Add($"A master's MAC address ({MacAddress}) must not exceed Max_Master ({MaxMaster}).");
        }

        if (MaxInfoFrames == 0)
        {
            errors.Add("Max_Info_Frames must be at least 1.");
        }

        if (BaudRate < 0)
        {
            errors.Add("Baud rate must not be negative.");
        }

        if (ReplyDelay > TimeSpan.FromMilliseconds(250))
        {
            errors.Add("Treply_delay must not exceed 250 ms.");
        }

        if (UsageTimeout < TimeSpan.FromMilliseconds(20) || UsageTimeout > TimeSpan.FromMilliseconds(100))
        {
            errors.Add("Tusage_timeout must be 20-100 ms.");
        }

        if (ReplyTimeout < TimeSpan.FromMilliseconds(255) || ReplyTimeout > TimeSpan.FromMilliseconds(300))
        {
            errors.Add("Treply_timeout must be 255-300 ms.");
        }

        return errors;
    }

    /// <summary>Largest NPDU this node can send.</summary>
    public int MaxNpduLength => ExtendedFrames ? MstpConstants.MaxExtendedNpduLength : MstpConstants.MaxNpduLength;

    /// <summary>Max_APDU_Length_Accepted that devices on this port should advertise.</summary>
    public int MaxApduLength => ExtendedFrames ? 1476 : 480;

    /// <summary>Wire time of one octet (start bit, 8 data bits, stop bit).</summary>
    public TimeSpan OctetTime => BaudRate <= 0 ? TimeSpan.Zero : TimeSpan.FromTicks(TimeSpan.TicksPerSecond * 10 / BaudRate);

    /// <summary>Tturnaround: 40 bit times between receiving the last octet and transmitting.</summary>
    public TimeSpan Turnaround => BaudRate <= 0 ? TimeSpan.Zero : TimeSpan.FromTicks(TimeSpan.TicksPerSecond * 40 / BaudRate);
}
