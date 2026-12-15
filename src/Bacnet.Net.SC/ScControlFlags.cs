namespace Bacnet.Net.SC;

[Flags]
public enum ScControlFlags : byte
{
    None = 0,
    DataOptions = 0x01,
    DestinationOptions = 0x02,
    DestinationVmac = 0x04,
    OriginatingVmac = 0x08
}
