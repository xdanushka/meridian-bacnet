# Meridian.Bacnet.Core

The BACnet (ASHRAE 135-2020) data model for .NET 8, .NET 10 and .NET 11. It has no I/O and no package dependencies; the other Meridian BACnet packages build on it.

## What it contains

- Identifiers and addressing: `BacnetObjectId`, `BacnetAddress`, `BacnetPropertyReference` and the device/object/property reference types.
- Primitive and constructed data types: `BacnetValue`, `BacnetBitString`, `BacnetDate`, `BacnetTime`, `BacnetDateTime`, `BacnetTimeStamp`, calendar entries, schedules, log records, event and fault parameters.
- Enumerations from the standard: object types, property identifiers, engineering units, error classes and codes, reject and abort reasons, services supported, and more.
- APDU types (`BacnetPdu`) and models for confirmed and unconfirmed service requests and acks.
- `IBacnetDataLink`, the transport abstraction implemented by `Meridian.Bacnet.Net.IP`, `Meridian.Bacnet.Net.Mstp` and `Meridian.Bacnet.Net.SC`.

## Example

```csharp
using Bacnet.Core;

var ai = new BacnetObjectId(BacnetObjectType.AnalogInput, 5);
var parsed = BacnetObjectId.Parse("AnalogInput:5");   // round-trips with ToString()

var anyMonday = new BacnetDate(BacnetDate.Unspecified, BacnetDate.Unspecified, BacnetDate.Unspecified, 1);
var flags = BacnetBitString.Parse("[0100]");          // status flags: fault
```

## Related packages

| Package | Purpose |
|---|---|
| `Meridian.Bacnet.IO` | Wire encoding and decoding |
| `Meridian.Bacnet.Client` | Client transactions and a local device database |
| `Meridian.Bacnet.Net.IP` / `.Net.Mstp` / `.Net.SC` | Data links |

Source: https://github.com/xdanushka/meridian-bacnet
