// Test copy of the Meridian.Desktop fault-injection code, used to exercise the library's debug hooks.
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.Client.Debug;

public sealed class FaultRulePropertyAccessInterceptor : IPropertyAccessInterceptor
{
    private readonly IFaultRuleStore _store;

    public FaultRulePropertyAccessInterceptor(IFaultRuleStore store)
    {
        _store = store;
    }

    public ValueTask<PropertyAccessResult> OnReadAsync(PropertyAccessContext context, CancellationToken cancellationToken = default) =>
        new(Evaluate(context, FaultRuleScope.Read));

    public ValueTask<PropertyAccessResult> OnWriteAsync(PropertyAccessContext context, CancellationToken cancellationToken = default) =>
        new(Evaluate(context, FaultRuleScope.Write));

    private PropertyAccessResult Evaluate(PropertyAccessContext context, FaultRuleScope access)
    {
        foreach (var rule in _store.GetRules(context.ObjectId))
        {
            if ((rule.Scope & access) == 0)
                continue;

            if (rule.ObjectId.HasValue && rule.ObjectId.Value != context.ObjectId)
                continue;

            if (rule.PropertyId.HasValue && rule.PropertyId.Value != context.PropertyId)
                continue;

            if (rule.PropertyArrayIndex.HasValue && rule.PropertyArrayIndex != context.PropertyArrayIndex)
                continue;

            if (rule.SuppressResponse)
                return PropertyAccessResult.Suppressed(rule.ResponseDelay);

            var result = PropertyAccessResult.FromError(rule.ErrorClass, rule.ErrorCode);
            if (rule.ResponseDelay.HasValue)
            {
                return new PropertyAccessResult
                {
                    Verdict = result.Verdict,
                    Error = result.Error,
                    Delay = rule.ResponseDelay
                };
            }

            return result;
        }

        return PropertyAccessResult.Continue;
    }
}
