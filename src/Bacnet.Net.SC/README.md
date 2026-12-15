# Meridian.Bacnet.Net.SC

BACnet Secure Connect (ASHRAE 135 Annex AB) data link for .NET 8, .NET 10 and .NET 11.

- Node data link (`BacnetScDataLink`) over TLS WebSockets, connecting to a primary hub with optional failover and automatic reconnect.
- BVLC-SC message encoding and decoding (`ScMessageCodec`).
- An embeddable hub function (`BacnetScHub`) for hosting your own hub.
- Implements `IBacnetDataLink` from `Meridian.Bacnet.Core`.

Source: https://github.com/xdanushka/meridian-bacnet
