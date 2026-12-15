using System;
using Bacnet.Core;

namespace Bacnet.Client.Database.Properties.Accumulator;

internal static class AccumulatorCount
{
    public const uint DefaultMaxPresValue = 1_000_000;

    public static uint ToUnsigned(BacnetValue value)
    {
        if (value.RawValue is uint u) return u;
        if (value.RawValue is int i && i >= 0) return (uint)i;
        return Convert.ToUInt32(value.RawValue);
    }

    public static uint Wrap(uint raw, BacnetObjectBase parent) => Wrap((ulong)raw, parent);

    public static uint Wrap(ulong raw, BacnetObjectBase parent)
    {
        uint max = DefaultMaxPresValue;
        var maxProp = parent.GetProperty(BacnetPropertyIdentifier.MaxPresValue);
        if (maxProp?.GetValue().RawValue is uint stored)
            max = stored;

        return (uint)(raw % ((ulong)max + 1UL));
    }

    public static BacnetValue WrapValue(BacnetValue value, BacnetObjectBase parent) =>
        BacnetValue.FromUnsigned(Wrap(ToUnsigned(value), parent));

    public static uint ForwardDelta(uint from, uint to, BacnetObjectBase parent)
    {
        uint max = DefaultMaxPresValue;
        var maxProp = parent.GetProperty(BacnetPropertyIdentifier.MaxPresValue);
        if (maxProp?.GetValue().RawValue is uint stored)
            max = stored;

        ulong mod = (ulong)max + 1UL;
        return (uint)(((ulong)to + mod - from) % mod);
    }
}
