# Meridian.Bacnet.IO

BACnet (ASHRAE 135-2020) wire encoding for .NET 8, .NET 10 and .NET 11, built on `Meridian.Bacnet.Core`.

## What it contains

- `BacnetReader` and `BacnetWriter`: `ref struct` readers and writers for ASN.1 application and context tags over spans, with no per-value allocations.
- NPDU encoding and decoding (`BacnetNpduCodec`) and APDU header codecs (`BacnetApduCodec`).
- Codecs for service requests and acks (ReadProperty, ReadPropertyMultiple, WriteProperty, WritePropertyMultiple, ReadRange, COV, event notifications, file access, object management and more) and for the constructed data types.
- `BacnetMessageBuilder` for complete NPDU + APDU payloads (acks, errors, rejects, aborts, segments).

## Example

```csharp
using Bacnet.Core;
using Bacnet.IO;
using Bacnet.IO.Codecs;

var buffer = new byte[64];
var writer = new BacnetWriter(buffer);
BacnetValueCodec.TryWriteApplicationValue(ref writer, BacnetValue.FromReal(21.5f));

var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
BacnetValueCodec.TryReadApplicationValue(ref reader, out var value);   // [Real] 21.5
```

Source: https://github.com/xdanushka/meridian-bacnet
