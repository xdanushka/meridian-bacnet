namespace Bacnet.Client.Debug;

public sealed class NullPropertyAccessInterceptor : IPropertyAccessInterceptor
{
    public static readonly NullPropertyAccessInterceptor Instance = new();

    private NullPropertyAccessInterceptor()
    {
    }

    public ValueTask<PropertyAccessResult> OnReadAsync(PropertyAccessContext context, CancellationToken cancellationToken = default) =>
        new(PropertyAccessResult.Continue);

    public ValueTask<PropertyAccessResult> OnWriteAsync(PropertyAccessContext context, CancellationToken cancellationToken = default) =>
        new(PropertyAccessResult.Continue);
}
