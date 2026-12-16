// Test copy of the Meridian.Desktop fault-injection code, used to exercise the library's debug hooks.
namespace Bacnet.Client.Debug;

[Flags]
public enum FaultRuleScope
{
    None = 0,
    Read = 1,
    Write = 2,
    ReadWrite = Read | Write
}
