using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties;

/// <summary>
/// Represents the Present_Value property of the Calendar Object (Boolean).
/// Evaluates dynamically based on the current date and Date_List.
/// </summary>
public class CalendarPresentValueProperty : BacnetPropertyBase
{
    private readonly CalendarObject _parentCalendar;

    public CalendarPresentValueProperty(CalendarObject parent)
        : base(BacnetPropertyIdentifier.PresentValue, parent)
    {
        _parentCalendar = parent;
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.Boolean;

    public override BacnetValue GetValue()
    {
        return BacnetValue.FromBoolean(_parentCalendar.EvaluatePresentValue());
    }

    public override void SetValue(BacnetValue value)
    {
        // Read-only
    }
}
