using System;
using System.Linq;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Active_COV_Subscriptions property of the Device Object.
/// </summary>
public class ActiveCovSubscriptionsProperty : GenericBacnetProperty<BacnetCOVSubscription[]>
{
    public ActiveCovSubscriptionsProperty(BacnetObjectBase parent, BacnetCOVSubscription[] defaultValue = null)
        : base(BacnetPropertyIdentifier.ActiveCovSubscriptions, parent, defaultValue ?? Array.Empty<BacnetCOVSubscription>())
    {
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;

    public override string PropertyType => "Array Of BacnetCOVSubscription";

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _value);
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetCOVSubscription[] array)
            _value = array;
        else
            _value = Array.Empty<BacnetCOVSubscription>();
    }

    public override string ToString()
    {
        if (_value == null || _value.Length == 0) return "";
        return string.Join("; ", _value.Select(s => $"Process={s.SubscriberProcessIdentifier}, Obj={s.MonitoredPropertyReference.ObjectIdentifier.Instance}, Prop={s.MonitoredPropertyReference.PropertyIdentifier}, Rem={s.TimeRemaining}s"));
    }
}
