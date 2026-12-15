namespace Bacnet.Client.Debug;

public sealed class NullDeviceServiceDebugPolicy : IDeviceServiceDebugPolicy
{
    public static NullDeviceServiceDebugPolicy Instance { get; } = new();

    public bool IsReadPropertyMultipleDisabled => false;
}
