# Meridian.Bacnet.Client

A BACnet (ASHRAE 135-2020) client and device stack for .NET 8, .NET 10 and .NET 11, built on `Meridian.Bacnet.Core` and `Meridian.Bacnet.IO`.

## What it contains

- Client transactions for confirmed and unconfirmed services, with invoke-ID management, timeouts and segmented responses.
- A local device: an object database (device, analog/binary/multi-state, trend log, schedule, calendar, notification class, event enrollment, accumulator, file, command and more) that answers ReadProperty, WriteProperty, ReadRange, COV subscriptions, alarm and event services, object creation and deletion.
- Transport-independent: plug in any `IBacnetDataLink`, such as `Meridian.Bacnet.Net.IP`, `Meridian.Bacnet.Net.Mstp` or `Meridian.Bacnet.Net.SC`.
- Logging through `Microsoft.Extensions.Logging`.

Source: https://github.com/xdanushka/meridian-bacnet
