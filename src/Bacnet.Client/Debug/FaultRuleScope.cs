namespace Bacnet.Client.Debug;

[Flags]
public enum FaultRuleScope
{
    None = 0,
    Read = 1,
    Write = 2,
    ReadWrite = Read | Write
}
