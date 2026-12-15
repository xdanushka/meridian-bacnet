using Bacnet.Core;

namespace Bacnet.Client.Runtime;

public interface IPropertySubscriptionRegistry
{
    void Subscribe(BacnetObjectId target, BacnetPropertyIdentifier property, IPropertyChangeSubscriber subscriber);
    void Unsubscribe(BacnetObjectId target, BacnetPropertyIdentifier property, IPropertyChangeSubscriber subscriber);
    void Notify(BacnetObjectId source, BacnetPropertyIdentifier property, BacnetValue value);
}
