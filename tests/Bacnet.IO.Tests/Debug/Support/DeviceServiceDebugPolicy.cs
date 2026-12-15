// Test copy of the Meridian.Desktop fault-injection code, used to exercise the library's debug hooks.
namespace Bacnet.Client.Debug;

public sealed class DeviceServiceDebugPolicy : IDeviceServiceDebugPolicy
{
    public bool IsReadPropertyMultipleDisabled { get; set; }
}
