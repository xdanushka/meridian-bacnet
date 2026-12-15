using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// Stores the recorded text for the last three event transitions
/// in slots [0]=OffNormal, [1]=Fault, [2]=Normal.
/// ASHRAE 135-2020: Event_Message_Texts (property 351)
/// </summary>
public class EventMessageTextsProperty : BacnetPropertyBase
{
    private readonly string[] _value = new string[3];

    public EventMessageTextsProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.EventMessageTexts, parent)
    {
        _value[0] = string.Empty;
        _value[1] = string.Empty;
        _value[2] = string.Empty;
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.ReadOnly;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.CharacterString;
    public override string PropertyType => "Array of CharacterString";

    public string[] Texts => _value;

    public void SetText(int index, string text)
    {
        if (index >= 0 && index < 3) _value[index] = text;
    }

    public override BacnetValue GetValue() =>
        new(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if (value.RawValue is string[] arr)
            Array.Copy(arr, _value, Math.Min(arr.Length, 3));
    }


}
