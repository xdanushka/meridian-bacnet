using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Backup;

public class LastRestoreTimeProperty : GenericBacnetProperty<BacnetDateTime>
{
    public LastRestoreTimeProperty(BacnetObjectBase parent, BacnetDateTime defaultValue = default)
        : base(BacnetPropertyIdentifier.LastRestoreTime, parent, 
              (defaultValue.Date.YearOffset == 0 && defaultValue.Date.Month == 0 && defaultValue.Date.Day == 0)
              ? new BacnetDateTime(
                  new BacnetDate(BacnetDate.Unspecified, BacnetDate.Unspecified, BacnetDate.Unspecified, BacnetDate.Unspecified),
                  new BacnetTime(BacnetTime.Unspecified, BacnetTime.Unspecified, BacnetTime.Unspecified, BacnetTime.Unspecified))
              : defaultValue)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.DateTime;

    public override BacnetValue GetValue() => new BacnetValue(BacnetApplicationTags.DateTime, new BacnetTimeStamp(_value));
    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is BacnetTimeStamp ts)
            _value = ts.DateTime;
        else if (value.RawValue is BacnetDateTime dt)
            _value = dt;
    }
}
