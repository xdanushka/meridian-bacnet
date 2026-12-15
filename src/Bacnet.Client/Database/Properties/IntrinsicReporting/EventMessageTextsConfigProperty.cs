using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.IntrinsicReporting;

/// <summary>
/// Configurable message text templates used to generate Event_Message_Texts on transitions.
/// Three slots: [0]=OffNormal, [1]=Fault, [2]=Normal.
/// ASHRAE 135-2020: Event_Message_Texts_Config (property 352)
/// </summary>
public class EventMessageTextsConfigProperty : BacnetPropertyBase
{
    private readonly string[] _value = new string[3];

    public EventMessageTextsConfigProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.EventMessageTextsConfig, parent)
    {
        _value[0] = "off-normal";
        _value[1] = "fault";
        _value[2] = "normal";
    }

    public override bool IsArray => true;
    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable;
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.CharacterString;
    public override string PropertyType => "Array of CharacterString";

    public string[] Templates => _value;

    public string FormatMessage(int index, string objectName)
    {
        if (index < 0 || index >= 3) return string.Empty;
        return _value[index].Replace("{object-name}", objectName);
    }

    public override BacnetValue GetValue() =>
        new(BacnetApplicationTags.ContextSpecificEncoded, _value);

    public override void SetValue(BacnetValue value)
    {
        if ((value.RawValue is BacnetValue[] arr) && arr.Length==3)
        {
            for (int i = 0; i < 3; i++)
            {
                if (arr[i].RawValue is string str)
                {
                    _value[i] = str;
                }
            }
        }
    }


}
