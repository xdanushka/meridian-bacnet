using Bacnet.Client.Database.Properties;
using Bacnet.Core;

namespace Bacnet.Client.Database.Behaviours;

/// <summary>
/// Advertises Confirmed/Unconfirmed Text Message and records the last received payload.
/// </summary>
public class TextMessageBehaviour : IDeviceServiceCapability
{
    private ProtocolServicesSupportedProperty? _servicesProperty;

    public BacnetServicesSupported AdvertisedServices =>
        BacnetServicesSupported.ConfirmedTextMessage |
        BacnetServicesSupported.UnconfirmedTextMessage;

    public ReceivedTextMessage? LastReceived { get; private set; }

    public void Register(DeviceObject owner, ProtocolServicesSupportedProperty servicesProperty)
    {
        _servicesProperty = servicesProperty;
        _servicesProperty.EnableServices(AdvertisedServices);
    }

    public void Unregister()
    {
        _servicesProperty?.DisableServices(AdvertisedServices);
    }

    public void Record(
        BacnetObjectId sourceDevice,
        BacnetMessagePriority priority,
        string message,
        bool confirmed,
        bool? classIsNumeric = null,
        uint? classNumeric = null,
        string? classCharacter = null)
    {
        LastReceived = new ReceivedTextMessage(
            sourceDevice,
            priority,
            message,
            confirmed,
            classIsNumeric,
            classNumeric,
            classCharacter);
    }

    public void Dispose()
    {
        Unregister();
    }

    public readonly record struct ReceivedTextMessage(
        BacnetObjectId SourceDevice,
        BacnetMessagePriority Priority,
        string Message,
        bool Confirmed,
        bool? ClassIsNumeric,
        uint? ClassNumeric,
        string? ClassCharacter);
}
