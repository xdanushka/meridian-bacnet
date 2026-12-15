using System.Collections.Generic;

namespace Bacnet.Client.Database.Properties;

public class FormattedValueResult
{
    public string PropId { get; }
    public string DataType { get; }
    public bool IsArray { get; }
    public bool IsWritable { get; }
    public object? Value { get; }
    public IReadOnlyDictionary<string, object>? Meta { get; }

    public FormattedValueResult(string propId, string dataType, bool isArray, bool isWritable, object? value, IReadOnlyDictionary<string, object>? meta = null)
    {
        PropId = propId;
        DataType = dataType;
        IsArray = isArray;
        IsWritable = isWritable;
        Value = value;
        Meta = meta;
    }

    public override string ToString()
    {
        return Value?.ToString() ?? string.Empty;
    }
}
