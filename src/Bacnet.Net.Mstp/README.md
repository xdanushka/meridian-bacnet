# Bacnet.Net.Mstp

BACnet MS/TP (ASHRAE 135 Clause 9) data link for .NET 8, .NET 10 and .NET 11. NuGet package: `Meridian.Bacnet.Net.Mstp`. It implements `IBacnetDataLink`, so it plugs into the same routers and nodes as `Bacnet.Net.IP` and `Bacnet.Net.SC`.

- Master and slave nodes (Clause 9.5.6 master state machine, 9.5.7 slave behaviour).
- Extended frames with COBS encoding (Clause 9.10), used only for NPDUs over 501 octets.
- A serial port link for RS-485 adapters, and an in-process virtual bus for simulation and tests.
- Raw frame capture with pcap export (`LINKTYPE_BACNET_MS_TP`, 165) for Wireshark.
- Runs on Windows, Linux and macOS.

## Quick start

```csharp
using Bacnet.Net.Mstp;

var link = BacnetMstpDataLink.CreateSerial(
    new MstpSerialOptions { PortName = "COM3" },          // "/dev/ttyUSB0", "/dev/cu.usbserial-…"
    new MstpOptions { MacAddress = 1, BaudRate = 38400, MaxMaster = 127 },
    logger);

link.MessageReceived += (_, e) => Handle(e.SourceAddress, e.Payload);  // NPDU + APDU
await link.StartAsync();
await link.SendAsync(new BacnetAddress(0, [5]), npdu);                 // MAC 5
await link.BroadcastAsync(npdu);                                       // MAC 255
```

A slave: `new MstpOptions { MacAddress = 200, Role = MstpRole.Slave }`. Slaves answer Data Expecting Reply frames within Treply_delay and drop anything they would have to send on their own.

A virtual bus (one thread runs every station; frames take their real wire time at the bus baud rate):

```csharp
using var bus = new VirtualMstpBus(baudRate: 38400);
var a = BacnetMstpDataLink.CreateVirtual(bus, MstpOptions.ForVirtualBus(1));
var b = BacnetMstpDataLink.CreateVirtual(bus, MstpOptions.ForVirtualBus(200, MstpRole.Slave));
```

## How it works

| Piece | Role |
|---|---|
| `MstpFrameCodec`, `MstpCrc`, `MstpCobs` | Frame encode/decode, header CRC-8, data CRC-16 (X-25), extended-frame CRC-32K and COBS. |
| `MstpReceiver` | Receive state machine for a serial octet stream (preamble, header, data, Tframe_abort). |
| `MstpNode` | Master/slave state machine: token passing, poll for master, reply handling, reply postponed. |
| `MstpEventLoop` | One dedicated thread per port or bus that runs the state machines at their deadlines. |
| `SerialMstpPort` | Reader thread plus loop thread on `System.IO.Ports.SerialPort`; echo detection; Tturnaround. |
| `VirtualMstpBus` | In-process bus: wire-time delivery, collision detection, line activity while a frame is on the wire. |
| `BacnetMstpDataLink` | The `IBacnetDataLink`: queues NPDUs for the token, raises received messages on a dispatcher task. |

Details:

- **Frame type.** The NPDU's data-expecting-reply bit decides between Data Expecting Reply and Data Not Expecting Reply. Set it for confirmed requests and segmented ComplexACKs.
- **Replies.** After a Data Expecting Reply frame the node waits up to `ReplyDelay` (Treply_delay, default 200 ms, at most 250 ms) for a queued NPDU whose invoke ID matches. A master then sends Reply Postponed and sends the answer when it next holds the token. A slave's late answer is dropped.
- **Received data** goes through a bounded channel to a dispatcher task, so a slow `MessageReceived` handler never delays the timing thread.
- **Max APDU.** `MaxApduLength` is 1476 with extended frames and 480 without. Use it as the device's Max_APDU_Length_Accepted.
- **Timing defaults:** Tno_token 500 ms, Treply_timeout 300 ms (255 ms on the virtual bus), Treply_delay 200 ms, Tusage_timeout 50 ms (20 ms virtual), Tslot 10 ms, Tframe_abort 100 ms, Npoll 50, Nretry_token 1, Nmin_octets 4. `MstpOptions.Validate()` checks the ranges of Clause 9.5.3.

## Platform notes

The library has no platform-specific code paths beyond the ones below. It uses `System.IO.Ports` 11.0.0, which supports all three operating systems.

| | Windows | Linux | macOS |
|---|---|---|---|
| Port names | `COM3` | `/dev/ttyUSB0`, `/dev/ttyACM0`, `/dev/ttyAMA0` | `/dev/cu.usbserial-…` (`MstpSerialPorts.List()` skips the `tty.*` dial-in devices, which block on open) |
| Permissions | none | user in the `dialout` group (`sudo usermod -aG dialout $USER`, log in again) | none |
| USB latency timer | Set **Latency Timer (msec)** to 1 in Device Manager → port → Port Settings → Advanced. The library logs this advice. | The library writes 1 to `/sys/bus/usb-serial/devices/<tty>/latency_timer` when it can (needs write access, e.g. a udev rule), and reports the value through `MstpSerialPorts.List()`. | FTDI's driver uses its own latency setting; Apple's built-in driver cannot be changed. |
| Timer resolution | The event loop calls `timeBeginPeriod(1)` while a port or bus is running. | 1 ms by default. | 1 ms by default. |

An FTDI adapter left at its 16 ms default latency holds received octets for up to 16 ms. Replies then miss Tusage_timeout and the token ring keeps breaking. Set the latency timer to 1 ms.

Baud rates: 9600, 19200, 38400, 57600, 76800 and 115200 (Clause 9.2.1; 9600 and 38400 are mandatory). 76800 is not a standard PC rate: it works on Windows with FTDI adapters, but has not been verified on Linux or macOS, where the driver must support custom divisors.

Exclusive access: Windows refuses a second open of a port. Linux and macOS do not, so two programs can open the same port and corrupt each other's frames. Meridian guards against this inside one process; with other programs, make sure only one uses the port.

## Testing without devices

`Bacnet.Net.Mstp.Tests` covers the codec (Annex G vectors, CRC residues, COBS), the receive state machine, master/slave behaviour on the virtual bus (ring formation, sole master, replies and Reply Postponed, broadcasts, slaves, ring healing, extended frames, 30 masters without collisions, long frames at 9600 baud) and the serial receive path (echo suppression, fragmented reads).

To test a serial port without a device, connect two USB RS-485 adapters A-to-A and B-to-B (plus a common reference if the adapters have one) and run two links, one on each port. With one adapter and no bus, a master declares itself sole master and passes the token to itself.

## Capture

```csharp
var capture = new MstpCaptureBuffer(capacity: 100_000);
link.AddObserver(capture);              // or bus.AddObserver(capture)
using var file = File.Create("mstp.pcap");
MstpPcapWriter.Write(file, capture.Snapshot());
```

Wireshark decodes the file as BACnet MS/TP, including tokens and polls.
