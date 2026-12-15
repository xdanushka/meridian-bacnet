using System;
using Bacnet.Client.Database.Properties.Backup;
using Bacnet.Client.Exceptions;
using Bacnet.Core;
using Bacnet.Core.Services;

namespace Bacnet.Client.Database;

/// <summary>
/// Shared CreateObject / DeleteObject rules for BACnet wire services and host RPC.
/// </summary>
public static class ObjectLifecycleService
{
    public static BacnetObjectId ConfigurationFileId { get; } =
        new(BacnetObjectType.File, 1);

    public static bool TryCreate(
        BacnetObjectDatabase database,
        BacnetConfirmedServiceRequest.CreateObject.ObjectSpecifier specifier,
        ReadOnlyMemory<BacnetPropertyValue> listOfInitialValues,
        IObjectLifecycleObserver? observer,
        out BacnetObjectId createdId,
        out BacnetError? error)
    {
        createdId = default;
        error = null;

        BacnetObjectType objectType;
        uint instance;
        if (specifier.IsType)
        {
            objectType = specifier.ObjectType;
            if (!database.TryAllocateNextInstance(objectType, out instance))
            {
                error = new BacnetError(BacnetErrorClass.Resources, BacnetErrorCode.NoSpaceForObject);
                return false;
            }
        }
        else
        {
            objectType = specifier.ObjectIdentifier.Type;
            instance = specifier.ObjectIdentifier.Instance;
        }

        if (!SimulatorSupportedObjectTypes.IsDynamicallyCreatable(objectType))
        {
            error = new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.UnsupportedObjectType);
            return false;
        }

        var objectId = new BacnetObjectId(objectType, instance);
        if (database.GetObject(objectId) != null)
        {
            error = new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.ObjectIdentifierAlreadyExists);
            return false;
        }

        var observerError = observer?.ValidateCreate(
            objectType,
            database.CountObjectsOfType(objectType),
            database.CountObjectsExcludingDevice());
        if (observerError.HasValue)
        {
            error = observerError;
            return false;
        }

        database.AddOrUpdateObject(objectId, $"{objectType}_{instance}", "");

        if (!TryApplyInitialValues(database, objectId, listOfInitialValues, out error))
        {
            database.RemoveObject(objectId);
            return false;
        }

        createdId = objectId;
        observer?.OnCreated(objectId);
        return true;
    }

    public static bool TryDelete(
        BacnetObjectDatabase database,
        BacnetObjectId objectId,
        IObjectLifecycleObserver? observer,
        out BacnetError? error)
    {
        error = null;

        if (objectId.Type == BacnetObjectType.Device)
        {
            error = new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.ObjectDeletionNotPermitted);
            return false;
        }

        if (objectId == ConfigurationFileId)
        {
            error = new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.ObjectDeletionNotPermitted);
            return false;
        }

        if (IsProtectedConfigurationFile(database, objectId))
        {
            error = new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.ObjectDeletionNotPermitted);
            return false;
        }

        if (database.GetObject(objectId) == null)
        {
            error = new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.UnknownObject);
            return false;
        }

        if (!database.RemoveObject(objectId))
        {
            error = new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.UnknownObject);
            return false;
        }

        observer?.OnDeleted(objectId);
        return true;
    }

    private static bool IsProtectedConfigurationFile(BacnetObjectDatabase database, BacnetObjectId objectId)
    {
        if (!database.TryGetDeviceId(out var deviceId))
        {
            return false;
        }

        if (database.GetObject(deviceId) is not DeviceObject deviceObj)
        {
            return false;
        }

        try
        {
            var configFiles = deviceObj.GetProperty<ConfigurationFilesProperty>()?.Value;
            return configFiles != null && Array.IndexOf(configFiles, objectId) >= 0;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static bool TryApplyInitialValues(
        BacnetObjectDatabase database,
        BacnetObjectId objectId,
        ReadOnlyMemory<BacnetPropertyValue> listOfInitialValues,
        out BacnetError? error)
    {
        error = null;
        var initials = listOfInitialValues.Span;
        if (initials.Length == 0)
        {
            return true;
        }

        var obj = database.GetObject(objectId);
        if (obj == null)
        {
            error = new BacnetError(BacnetErrorClass.Object, BacnetErrorCode.UnknownObject);
            return false;
        }

        for (int i = 0; i < initials.Length; i++)
        {
            var propertyValue = initials[i];
            var propertyId = propertyValue.PropertyIdentifier;

            if (propertyId is BacnetPropertyIdentifier.ObjectIdentifier
                or BacnetPropertyIdentifier.ObjectType
                or BacnetPropertyIdentifier.PropertyList)
            {
                error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.WriteAccessDenied);
                return false;
            }

            if (obj.GetProperty(propertyId) == null)
            {
                error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.UnknownProperty);
                return false;
            }

            var access = obj.GetPropertyAccess(propertyId);
            if (access == BacnetPropertyAccess.ReadOnly)
            {
                error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.WriteAccessDenied);
                return false;
            }

            var writeValue = ToWriteValue(propertyValue);
            uint? priority = propertyValue.Priority.HasValue && propertyValue.Priority.Value != BacnetPriority.None
                ? (uint)propertyValue.Priority.Value
                : null;

            try
            {
                if (propertyValue.PropertyArrayIndex.HasValue)
                {
                    obj.WritePropertyAtIndex(propertyId, propertyValue.PropertyArrayIndex.Value, writeValue, priority);
                }
                else
                {
                    obj.WriteProperty(propertyId, writeValue, priority);
                }
            }
            catch (BacnetPropertyWriteException ex)
            {
                error = new BacnetError(ex.ErrorClass, ex.ErrorCode);
                return false;
            }
            catch (Exception)
            {
                error = new BacnetError(BacnetErrorClass.Property, BacnetErrorCode.ValueOutOfRange);
                return false;
            }
        }

        return true;
    }

    private static BacnetValue ToWriteValue(BacnetPropertyValue propertyValue)
    {
        var values = propertyValue.Values.Span;
        if (values.Length == 1)
        {
            return values[0];
        }

        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, values.ToArray());
    }
}
