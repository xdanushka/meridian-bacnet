namespace Bacnet.Client.Debug;

public interface IPropertyAccessInterceptor
{
    ValueTask<PropertyAccessResult> OnReadAsync(PropertyAccessContext context, CancellationToken cancellationToken = default);

    ValueTask<PropertyAccessResult> OnWriteAsync(PropertyAccessContext context, CancellationToken cancellationToken = default);
}
