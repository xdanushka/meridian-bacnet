# Meridian BACnet

A BACnet (ASHRAE 135-2020) protocol stack for .NET 8, .NET 10 and .NET 11: the data model, wire encoding, a client and device stack, and data links for BACnet/IP, MS/TP and BACnet Secure Connect.

[![CI](https://github.com/xdanushka/meridian-bacnet/actions/workflows/ci.yml/badge.svg)](https://github.com/xdanushka/meridian-bacnet/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

## Packages

| Package | What it does |
|---|---|
| [![NuGet](https://img.shields.io/nuget/vpre/Meridian.Bacnet.Core.svg?label=Meridian.Bacnet.Core)](https://www.nuget.org/packages/Meridian.Bacnet.Core) | Data model: object IDs, addresses, data types, enumerations, APDU and service models. No dependencies. |
| [![NuGet](https://img.shields.io/nuget/vpre/Meridian.Bacnet.IO.svg?label=Meridian.Bacnet.IO)](https://www.nuget.org/packages/Meridian.Bacnet.IO) | Wire encoding: tag reader/writer, NPDU/APDU codecs, service codecs. |
| [![NuGet](https://img.shields.io/nuget/vpre/Meridian.Bacnet.Client.svg?label=Meridian.Bacnet.Client)](https://www.nuget.org/packages/Meridian.Bacnet.Client) | Client transactions and a local device object database that answers requests. |
| [![NuGet](https://img.shields.io/nuget/vpre/Meridian.Bacnet.Net.IP.svg?label=Meridian.Bacnet.Net.IP)](https://www.nuget.org/packages/Meridian.Bacnet.Net.IP) | BACnet/IP data link (Annex J). |
| [![NuGet](https://img.shields.io/nuget/vpre/Meridian.Bacnet.Net.Mstp.svg?label=Meridian.Bacnet.Net.Mstp)](https://www.nuget.org/packages/Meridian.Bacnet.Net.Mstp) | MS/TP data link (Clause 9) over RS-485 serial ports, plus a virtual bus. |
| [![NuGet](https://img.shields.io/nuget/vpre/Meridian.Bacnet.Net.SC.svg?label=Meridian.Bacnet.Net.SC)](https://www.nuget.org/packages/Meridian.Bacnet.Net.SC) | BACnet Secure Connect data link and hub function (Annex AB). |

```
dotnet add package Meridian.Bacnet.Client --prerelease
dotnet add package Meridian.Bacnet.Net.IP --prerelease
```

The package IDs start with `Meridian.`; the assemblies and namespaces are `Bacnet.*` (for example `using Bacnet.Core;`).

## Example

```csharp
using Bacnet.Core;
using Bacnet.IO;
using Bacnet.IO.Codecs;

var ai = new BacnetObjectId(BacnetObjectType.AnalogInput, 5);

var buffer = new byte[64];
var writer = new BacnetWriter(buffer);
BacnetValueCodec.TryWriteApplicationValue(ref writer, BacnetValue.FromReal(21.5f));

var reader = new BacnetReader(buffer.AsSpan(0, writer.WrittenBytes));
BacnetValueCodec.TryReadApplicationValue(ref reader, out var value);   // [Real] 21.5
```

Each package has its own README with more detail: [Core](src/Bacnet.Core/README.md), [IO](src/Bacnet.IO/README.md), [Client](src/Bacnet.Client/README.md), [Net.IP](src/Bacnet.Net.IP/README.md), [Net.Mstp](src/Bacnet.Net.Mstp/README.md), [Net.SC](src/Bacnet.Net.SC/README.md).

## Building from source

You need the .NET 11 SDK (see `global.json`), plus the .NET 8 and .NET 10 runtimes to run the tests on every target.

```
dotnet build
dotnet test
dotnet pack --configuration Release --output artifacts
```

```
src/     the published libraries
tests/   xUnit tests, run on net8.0, net10.0 and net11.0
assets/  package icon
```

## Versioning and releases

Versions come from git tags through [MinVer](https://github.com/adamralph/minver), following [Semantic Versioning](https://semver.org/). All packages are released together with the same version. See [CONTRIBUTING.md](CONTRIBUTING.md#releasing) for how a release is made.

The public API is still settling, so 0.x releases may contain breaking changes.

## Contributing and security

Bug reports and pull requests are welcome; see [CONTRIBUTING.md](CONTRIBUTING.md). Please report security problems privately as described in [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE). BACnet is a registered trademark of ASHRAE. This project is not affiliated with or endorsed by ASHRAE.
