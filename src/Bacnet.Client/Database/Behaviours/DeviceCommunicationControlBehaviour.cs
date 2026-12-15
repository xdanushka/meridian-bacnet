using System;
using Bacnet.Client.Database.Properties;
using Bacnet.Core;

namespace Bacnet.Client.Database.Behaviours;

/// <summary>
/// Advertises DeviceCommunicationControl and holds enable/disable state.
/// </summary>
public class DeviceCommunicationControlBehaviour : IDeviceServiceCapability
{
    public const string RequiredPassword = "meridian";

    private ProtocolServicesSupportedProperty? _servicesProperty;
    private BacnetEnableDisableChoice _state = BacnetEnableDisableChoice.Enable;
    private DateTime? _restoreAtUtc;

    public BacnetServicesSupported AdvertisedServices =>
        BacnetServicesSupported.DeviceCommunicationControl;

    public BacnetEnableDisableChoice State
    {
        get
        {
            RestoreIfExpired();
            return _state;
        }
    }

    public void Register(DeviceObject owner, ProtocolServicesSupportedProperty servicesProperty)
    {
        _servicesProperty = servicesProperty;
        _servicesProperty.EnableServices(AdvertisedServices);
    }

    public void Unregister()
    {
        _servicesProperty?.DisableServices(AdvertisedServices);
    }

    public bool TryApply(string? password, BacnetEnableDisableChoice enableDisable, ushort? timeDurationMinutes, out BacnetError? error)
    {
        if (!string.Equals(password, RequiredPassword, StringComparison.Ordinal))
        {
            error = new BacnetError(BacnetErrorClass.Security, BacnetErrorCode.PasswordFailure);
            return false;
        }

        _state = enableDisable;
        _restoreAtUtc = timeDurationMinutes.HasValue
            ? DateTime.UtcNow.AddMinutes(timeDurationMinutes.Value)
            : null;
        error = null;
        return true;
    }

    public void RestoreIfExpired()
    {
        if (_restoreAtUtc.HasValue && DateTime.UtcNow >= _restoreAtUtc.Value)
        {
            _state = BacnetEnableDisableChoice.Enable;
            _restoreAtUtc = null;
        }
    }

    public bool CanRespondToConfirmed(BacnetConfirmedServiceChoice serviceChoice)
    {
        RestoreIfExpired();
        if (_state != BacnetEnableDisableChoice.Disable)
            return true;

        return serviceChoice == BacnetConfirmedServiceChoice.DeviceCommunicationControl;
    }

    public bool CanRespondToUnconfirmed
    {
        get
        {
            RestoreIfExpired();
            return _state != BacnetEnableDisableChoice.Disable;
        }
    }

    public bool CanReplyIAm
    {
        get
        {
            RestoreIfExpired();
            return _state != BacnetEnableDisableChoice.Disable;
        }
    }

    public bool CanReplyIHave
    {
        get
        {
            RestoreIfExpired();
            return _state == BacnetEnableDisableChoice.Enable;
        }
    }

    public bool CanInitiate
    {
        get
        {
            RestoreIfExpired();
            return _state == BacnetEnableDisableChoice.Enable;
        }
    }

    public void Dispose()
    {
        Unregister();
    }
}
