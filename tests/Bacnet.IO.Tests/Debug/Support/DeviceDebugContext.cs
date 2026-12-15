// Test copy of the Meridian.Desktop fault-injection code, used to exercise the library's debug hooks.
namespace Bacnet.Client.Debug;

public sealed class DeviceDebugContext
{
    public DeviceDebugContext(
        IFaultRuleStore faultRules,
        IPropertyAccessInterceptor interceptor,
        IDebugStateService stateService,
        IDeviceServiceDebugPolicy servicePolicy)
    {
        FaultRules = faultRules;
        Interceptor = interceptor;
        StateService = stateService;
        ServicePolicy = servicePolicy;
    }

    public IFaultRuleStore FaultRules { get; }
    public IPropertyAccessInterceptor Interceptor { get; }
    public IDebugStateService StateService { get; }
    public IDeviceServiceDebugPolicy ServicePolicy { get; }
}
