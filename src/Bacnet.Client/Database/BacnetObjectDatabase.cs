using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using Bacnet.Client.Exceptions;
using Bacnet.Core;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Runtime;

namespace Bacnet.Client.Database;

public class BacnetObjectDatabase
{
    private readonly ConcurrentDictionary<BacnetObjectId, BacnetObjectBase> _objects = new();
    private readonly IBacnetObjectFactory _objectFactory;

    public event Action? DatabaseChanged;
    public event Action<BacnetObjectBase, BacnetPropertyIdentifier, BacnetValue>? PropertyChanged;

    public IPropertySubscriptionRegistry Subscriptions { get; } = new PropertySubscriptionRegistry();
    public IObjectRuntimeScheduler? RuntimeScheduler { get; set; }
    public IScheduleTargetWriter? ScheduleTargetWriter { get; set; }

    /// <summary>
    /// When true, Schedule objects reject List_Of_Object_Property_References entries
    /// that reference a remote device (TC7.4 / UC7.5).
    /// </summary>
    public bool ScheduleReferencesLocalOnly { get; set; }

    /// <summary>
    /// When true, Trend Log objects reject Log_DeviceObjectProperty entries
    /// that reference a remote device (TC3.4).
    /// </summary>
    /// <summary>When true, Object_Property_Reference writes to remote devices are rejected.</summary>
    public bool EventEnrollmentReferencesLocalOnly { get; set; }

    /// <summary>When true, Log_DeviceObjectProperty writes to remote devices are rejected.</summary>
    public bool TrendLogReferencesLocalOnly { get; set; }

    /// <summary>When true, Notification Class objects expose intrinsic-reporting properties.</summary>
    public bool NotificationClassSupportsIntrinsicReporting { get; set; }

    /// <summary>Controls Recipient_List write semantics for Notification Class objects.</summary>
    public NotificationClass.NotificationClassRecipientListMode NotificationClassRecipientListMode { get; set; }
        = NotificationClass.NotificationClassRecipientListMode.WritableUnrestricted;

    /// <summary>When true, read-only forwarder-backed Recipient_List mode is permitted.</summary>
    public bool HasLocalNotificationForwarder { get; set; }

    public bool TryGetDeviceId(out BacnetObjectId deviceId)
    {
        deviceId = _objects.Keys.FirstOrDefault(k => k.Type == BacnetObjectType.Device);
        return deviceId != default;
    }

    /// <summary>The factory that creates this database's objects and says which types are supported.</summary>
    public IBacnetObjectFactory ObjectFactory => _objectFactory;
    public BacnetObjectDatabase(IBacnetObjectFactory objectFactory)
    {
        _objectFactory = objectFactory;
    }

    public void AddOrUpdateObject(BacnetObjectId objectId, string name, string description = "")
    {
        var isNew = !_objects.ContainsKey(objectId);
        var obj = _objects.GetOrAdd(objectId, id => CreateAndWireObject(id));
        obj.SetProperty(BacnetPropertyIdentifier.ObjectName, BacnetValue.FromString(name));
        obj.SetProperty(BacnetPropertyIdentifier.Description, BacnetValue.FromString(description));

        if (isNew)
        {
            RegisterRuntimeParticipants(obj);
        }

        TriggerObjectListSync();
        DatabaseChanged?.Invoke();
    }

    public void AddOrUpdateObject(BacnetObjectBase obj)
    {
        var isNew = !_objects.ContainsKey(obj.ObjectId);
        _objects[obj.ObjectId] = obj;
        WirePropertyChanged(obj);

        if (isNew)
        {
            RegisterRuntimeParticipants(obj);
        }

        TriggerObjectListSync();
        DatabaseChanged?.Invoke();
    }

    private BacnetObjectBase CreateAndWireObject(BacnetObjectId objectId)
    {
        var newObj = _objectFactory.CreateObject(objectId, this);
        WirePropertyChanged(newObj);
        return newObj;
    }

    private void WirePropertyChanged(BacnetObjectBase obj)
    {
        obj.PropertyChanged += (o, p, v) =>
        {
            PropertyChanged?.Invoke(o, p, v);
            Subscriptions.Notify(o.ObjectId, p, v);
        };
    }

    private void RegisterRuntimeParticipants(BacnetObjectBase obj)
    {
        if (obj is IPropertyChangeSubscriber subscriber)
        {
            var reference = subscriber.MonitoredReference;
            Subscriptions.Subscribe(reference.ObjectIdentifier, reference.PropertyIdentifier, subscriber);
        }

        if (RuntimeScheduler == null)
        {
            return;
        }

        if (obj is IPeriodicRuntimeParticipant participant)
        {
            RuntimeScheduler.Register(participant);
        }

        if (obj is ITickable tickable)
        {
            RuntimeScheduler.RegisterTickable(tickable, obj.ObjectId);
        }
    }

    private void UnregisterRuntimeParticipants(BacnetObjectBase obj)
    {
        if (obj is IPropertyChangeSubscriber subscriber)
        {
            var reference = subscriber.MonitoredReference;
            Subscriptions.Unsubscribe(reference.ObjectIdentifier, reference.PropertyIdentifier, subscriber);
        }

        if (RuntimeScheduler == null)
        {
            return;
        }

        if (obj is IPeriodicRuntimeParticipant)
        {
            RuntimeScheduler.Unregister(obj.ObjectId);
        }

        if (obj is ITickable)
        {
            RuntimeScheduler.UnregisterTickable(obj.ObjectId);
        }
    }

    /// <summary>
    /// Finds an object. Device instance 4194303 means "this device" (Clause 15.5.1.1.1), so it
    /// finds the database's Device object.
    /// </summary>
    public BacnetObjectBase? GetObject(BacnetObjectId objectId)
    {
        if (_objects.TryGetValue(objectId, out var obj))
        {
            return obj;
        }
        if (objectId.Type == BacnetObjectType.Device && objectId.Instance == WildcardDeviceInstance)
        {
            return _objects.Values.FirstOrDefault(o => o.ObjectId.Type == BacnetObjectType.Device);
        }
        return null;
    }
    /// <summary>Device instance 4194303: the device that receives the request.</summary>
    public const uint WildcardDeviceInstance = 4194303;

    public ICollection<BacnetObjectBase> GetAllObjects() => _objects.Values;

    public bool RemoveObject(BacnetObjectId objectId)
    {
        if (_objects.TryRemove(objectId, out var removed))
        {
            UnregisterRuntimeParticipants(removed);
            TriggerObjectListSync();
            DatabaseChanged?.Invoke();
            return true;
        }
        return false;
    }

    public bool TryReplaceObjectId(BacnetObjectId oldId, BacnetObjectId newId)
    {
        if (oldId == newId)
            return true;

        if (_objects.ContainsKey(newId))
            return false;

        if (!_objects.TryRemove(oldId, out var obj))
            return false;

        obj.Relocate(newId);
        _objects[newId] = obj;
        TriggerObjectListSync();
        DatabaseChanged?.Invoke();
        return true;
    }

    public int CountObjectsOfType(BacnetObjectType type) =>
        _objects.Values.Count(o => o.ObjectId.Type == type);

    public int CountObjectsExcludingDevice() =>
        _objects.Values.Count(o => o.ObjectId.Type != BacnetObjectType.Device);

    public bool TryAllocateNextInstance(BacnetObjectType type, out uint instance)
    {
        var used = new HashSet<uint>();
        foreach (var obj in _objects.Values)
        {
            if (obj.ObjectId.Type == type)
            {
                used.Add(obj.ObjectId.Instance);
            }
        }

        for (uint i = 0; i <= BacnetObjectId.MaxInstance; i++)
        {
            if (!used.Contains(i))
            {
                instance = i;
                return true;
            }
        }

        instance = 0;
        return false;
    }

    public void Clear()
    {
        _objects.Clear();
        TriggerObjectListSync();
        DatabaseChanged?.Invoke();
    }

    private void TriggerObjectListSync()
    {
        var deviceKey = _objects.Keys.FirstOrDefault(k => k.Type == BacnetObjectType.Device);
        if (deviceKey != default && _objects.TryGetValue(deviceKey, out var devObj) && devObj is DeviceObject device)
        {
            device.SyncObjectList();
        }
    }
}

public class BacnetObjectBase
{
    public BacnetObjectId ObjectId { get; private set; }
    private readonly ConcurrentDictionary<BacnetPropertyIdentifier, BacnetPropertyBase> _properties = new();

    public event Action<BacnetObjectBase, BacnetPropertyIdentifier, BacnetValue>? PropertyChanged;

    public BacnetObjectBase(BacnetObjectId objectId)
    {
        ObjectId = objectId;
        // Default required properties
        AddProperty(new ObjectTypeProperty(this, objectId.Type));
        AddProperty(new ObjectIdentifierProperty(this, objectId));
        AddProperty(new ObjectNameProperty(this, ""));
        AddProperty(new DescriptionProperty(this, ""));
        AddProperty(new ProfileLocationProperty(this, ""));
        AddProperty(new ProfileNameProperty(this, ""));
        AddProperty(new TagsProperty(this, null));        
        AddProperty(new PropertyListProperty(this));    
    }

    internal void Relocate(BacnetObjectId newId)
    {
        ObjectId = newId;
        GetProperty(BacnetPropertyIdentifier.ObjectIdentifier)
            ?.SetValue(BacnetValue.FromObjectId(newId));
    }

    protected void AddProperty(BacnetPropertyBase property)
    {
        _properties[property.PropertyId] = property;
    }

    /// <summary>
    /// Internal method allowing Behaviour classes within the same assembly
    /// to register properties onto this object. Identical semantics to AddProperty.
    /// </summary>
    internal void AddPropertyInternal(BacnetPropertyBase property)
    {
        _properties[property.PropertyId] = property;
    }

    /// <summary>
    /// Internal method allowing Behaviour classes within the same assembly
    /// to remove properties from this object when unregistering.
    /// </summary>
    internal void RemovePropertyInternal(BacnetPropertyIdentifier propertyId)
    {
        _properties.TryRemove(propertyId, out _);
    }

    public T GetProperty<T>() where T : BacnetPropertyBase
    {
        var prop = _properties.Values.OfType<T>().FirstOrDefault();
        return prop ?? throw new InvalidOperationException($"Property of type {typeof(T).Name} not found.");
    }

    public BacnetPropertyBase? GetProperty(BacnetPropertyIdentifier propertyId)
    {
        return _properties.TryGetValue(propertyId, out var prop) ? prop : null;
    }

    public BacnetValue? GetPropertyValue(BacnetPropertyIdentifier propertyId)
    {
        var prop = GetProperty(propertyId);
        return prop?.GetValue();
    }

    public virtual BacnetPropertyAccess GetPropertyAccess(BacnetPropertyIdentifier propertyId)
    {
        var prop = GetProperty(propertyId);
        if (prop == null) return BacnetPropertyAccess.ReadOnly;

        if (prop.AccessType == BacnetPropertyAccess.Writable && !prop.CanWrite())
        {
            return BacnetPropertyAccess.ReadOnly;
        }

        return prop.AccessType;
    }

    public virtual void WriteProperty(BacnetPropertyIdentifier propertyId, BacnetValue value, uint? priority = null)
    {
        var prop = GetProperty(propertyId);
        if (prop == null)
            throw new InvalidOperationException($"Property '{propertyId}' not found.");

        if (value.Tag == BacnetApplicationTags.Null && !prop.IsNullable)
        {
            throw new InvalidOperationException($"Property '{propertyId}' is not nullable.");
        }

        if (!prop.CanWrite())
        {
            throw new InvalidOperationException(prop.WriteRejectedReason);
        }

        if (prop.IsCommandable())
        {
            throw new InvalidOperationException($"Property '{propertyId}' is Commandable and must be written through priority array.");
        }

        var oldValue = prop.GetValue();
        if (oldValue.Equals(value)) return;

        prop.SetValue(value);

        // Process internal dependencies
        OnPropertyChanged(propertyId, oldValue, value);

        // Notify external subscribers
        PropertyChanged?.Invoke(this, propertyId, value);
    }

    public virtual void WritePropertyAtIndex(
        BacnetPropertyIdentifier propertyId,
        uint arrayIndex,
        BacnetValue value,
        uint? priority = null)
    {
        throw new BacnetPropertyWriteException(
            BacnetErrorClass.Property,
            BacnetErrorCode.PropertyIsNotAnArray,
            $"Property '{propertyId}' does not support indexed writes.");
    }

    public virtual void SetProperty(BacnetPropertyIdentifier propertyId, BacnetValue value)
    {
        var prop = GetProperty(propertyId);
        if (prop != null)
        {
            var oldValue = prop.GetValue();
            if (oldValue.Equals(value)) return;

            prop.SetValue(value);

            // Process internal dependencies
            OnPropertyChanged(propertyId, oldValue, value);

            // Notify external subscribers
            PropertyChanged?.Invoke(this, propertyId, value);
        }
    }

    public virtual IReadOnlyDictionary<BacnetPropertyIdentifier, BacnetValue> GetAllProperties()
    {
        var dict = _properties.Values.ToDictionary(p => p.PropertyId, p => p.GetValue());
        return dict;
    }

    /// <summary>
    /// Gets all property identifiers currently defined on this object.
    /// </summary>
    public IEnumerable<BacnetPropertyIdentifier> GetPropertyIdentifiers() => _properties.Keys;

    protected virtual void OnPropertyChanged(
        BacnetPropertyIdentifier propertyId,
        BacnetValue? oldValue,
        BacnetValue newValue)
    {
        // To be overridden by specialized subclasses
    }

    protected bool IsOutOfService()
    {
        var oos = GetProperty(BacnetPropertyIdentifier.OutOfService);
        return oos?.GetValue().RawValue is bool b && b;
    }
}
