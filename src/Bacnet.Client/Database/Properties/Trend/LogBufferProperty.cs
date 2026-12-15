using System;
using System.Collections.Generic;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Trend;

public class LogBufferProperty : BacnetPropertyBase
{
    private readonly List<BacnetLogRecord> _records = new();

    public LogBufferProperty(BacnetObjectBase parent)
        : base(BacnetPropertyIdentifier.LogBuffer, parent)
    {
    }

    public override BacnetPropertyAccess AccessType => BacnetPropertyAccess.Writable; // Writable so it can be cleared
    public override BacnetApplicationTags ApplicationTag => BacnetApplicationTags.ContextSpecificEncoded;
    public override bool CanRead() => false;
    public override string PropertyType => "Array of BacnetLogRecord";

    public List<BacnetLogRecord> Records => _records;

    public override BacnetValue GetValue()
    {
        return new BacnetValue(BacnetApplicationTags.ContextSpecificEncoded, _records.ToArray());
    }

    public override void SetValue(BacnetValue value)
    {
        // Writing to Log_Buffer usually clears it or resets it
        _records.Clear();
    }


}
