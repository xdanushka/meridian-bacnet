# Meridian.Bacnet.Net.IP

BACnet/IP (ASHRAE 135 Annex J) data link for .NET 8, .NET 10 and .NET 11.

- UDP transport with BVLC framing (`BvlcCodec`).
- Local broadcast and unicast; NPDUs forwarded by a BBMD are accepted.
- Implements `IBacnetDataLink` from `Meridian.Bacnet.Core`, so it plugs into `Meridian.Bacnet.Client` the same way as the MS/TP and Secure Connect links.

Source: https://github.com/xdanushka/meridian-bacnet
