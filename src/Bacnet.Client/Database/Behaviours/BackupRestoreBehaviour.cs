using System;
using System.Threading;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Database.Properties.Backup;

namespace Bacnet.Client.Database.Behaviours;

public class BackupRestoreBehaviour : IDeviceServiceCapability
{
    private DeviceObject? _owner;
    private ProtocolServicesSupportedProperty? _servicesProperty;
    private Timer? _backupTimer;

    private BackupStateProperty? _backupState;
    private BackupFailureTimeoutProperty? _backupFailureTimeout;
    private LastRestoreTimeProperty? _lastRestoreTime;
    private ConfigurationFilesProperty? _configurationFiles;

    public BacnetServicesSupported AdvertisedServices =>
        BacnetServicesSupported.ReinitializeDevice |
        BacnetServicesSupported.AtomicReadFile |
        BacnetServicesSupported.AtomicWriteFile;

    public BacnetBackupState BackupState
    {
        get => _backupState?.Value ?? BacnetBackupState.Idle;
        set
        {
            if (_backupState != null)
            {
                _backupState.Value = value;
            }
        }
    }

    public void Register(DeviceObject owner, ProtocolServicesSupportedProperty servicesProperty)
    {
        _owner = owner;
        _servicesProperty = servicesProperty;

        _backupState = new BackupStateProperty(owner);
        _backupFailureTimeout = new BackupFailureTimeoutProperty(owner);
        _lastRestoreTime = new LastRestoreTimeProperty(owner);
        _configurationFiles = new ConfigurationFilesProperty(owner);

        owner.AddPropertyInternal(_backupState);
        owner.AddPropertyInternal(_backupFailureTimeout);
        owner.AddPropertyInternal(_lastRestoreTime);
        owner.AddPropertyInternal(_configurationFiles);

        _servicesProperty.EnableServices(AdvertisedServices);
    }

    public void Unregister()
    {
        StopBackupTimer();

        if (_owner != null)
        {
            if (_backupState != null) _owner.RemovePropertyInternal(_backupState.PropertyId);
            if (_backupFailureTimeout != null) _owner.RemovePropertyInternal(_backupFailureTimeout.PropertyId);
            if (_lastRestoreTime != null) _owner.RemovePropertyInternal(_lastRestoreTime.PropertyId);
            if (_configurationFiles != null) _owner.RemovePropertyInternal(_configurationFiles.PropertyId);
        }

        _servicesProperty?.DisableServices(AdvertisedServices);
    }

    public void StartBackup()
    {
        BackupState = BacnetBackupState.PreparingForBackup;
        ResetBackupTimeout();
    }

    public void StartRestore()
    {
        BackupState = BacnetBackupState.PreparingForRestore;
        ResetBackupTimeout();
    }

    public void EndBackup()
    {
        StopBackupTimer();
        BackupState = BacnetBackupState.Idle;
    }

    public void EndRestore(BacnetDateTime restoreTime)
    {
        StopBackupTimer();
        BackupState = BacnetBackupState.Idle;
        if (_lastRestoreTime != null)
        {
            _lastRestoreTime.Value = restoreTime;
        }
    }

    public void CancelBackupRestore(bool isBackup)
    {
        StopBackupTimer();
        BackupState = isBackup ? BacnetBackupState.BackupFailure : BacnetBackupState.RestoreFailure;
    }

    public void TouchBackupActivity()
    {
        var current = BackupState;
        if (current == BacnetBackupState.PreparingForBackup)
        {
            BackupState = BacnetBackupState.PerformingABackup;
        }
        else if (current == BacnetBackupState.PreparingForRestore)
        {
            BackupState = BacnetBackupState.PerformingARestore;
        }
        ResetBackupTimeout();
    }

    private void ResetBackupTimeout()
    {
        StopBackupTimer();
        uint timeoutSecs = _backupFailureTimeout?.Value ?? 300;
        _backupTimer = new Timer(_ => {
            if (_owner == null) return;
            lock (_owner)
            {
                var currentState = BackupState;
                if (currentState == BacnetBackupState.PreparingForBackup || currentState == BacnetBackupState.PerformingABackup)
                {
                    BackupState = BacnetBackupState.BackupFailure;
                }
                else if (currentState == BacnetBackupState.PreparingForRestore || currentState == BacnetBackupState.PerformingARestore)
                {
                    BackupState = BacnetBackupState.RestoreFailure;
                }
                _backupTimer = null;
            }
        }, null, (int)timeoutSecs * 1000, Timeout.Infinite);
    }

    private void StopBackupTimer()
    {
        _backupTimer?.Dispose();
        _backupTimer = null;
    }

    public void Dispose()
    {
        Unregister();
    }
}
