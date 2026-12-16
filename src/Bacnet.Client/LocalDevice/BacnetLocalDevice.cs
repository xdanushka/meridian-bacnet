using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Bacnet.Client.Database;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Client.Database.Properties.Backup;
using Bacnet.Client.Debug;
using Bacnet.Client.Network;
using Bacnet.Client.Runtime;
using Bacnet.Core;
using Bacnet.IO;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Client;

/// <summary>Options for a <see cref="BacnetLocalDevice"/>.</summary>
public sealed record BacnetLocalDeviceOptions
{
    /// <summary>Object factory (which object types exist and can be created). Default: <see cref="BacnetObjectFactory"/>.</summary>
    public IBacnetObjectFactory? ObjectFactory { get; init; }
    /// <summary>Services the Device object offers. Null uses the factory's default set.</summary>
    public IEnumerable<IDeviceServiceCapability>? Capabilities { get; init; }
    /// <summary>Hook that sees (and may change) every property read and write. Default: none.</summary>
    public IPropertyAccessInterceptor? PropertyAccessInterceptor { get; init; }
    /// <summary>Hook that can switch services off. Default: every service on.</summary>
    public IDeviceServiceDebugPolicy? ServicePolicy { get; init; }
    /// <summary>Queue options for ReadProperty and ReadPropertyMultiple.</summary>
    public ReadRequestDispatcherOptions? ReadOptions { get; init; }
    /// <summary>Settings of the device's own client (schedules writing to other devices).</summary>
    public BacnetDriverConfig? ClientConfig { get; init; }
}

/// <summary>
/// A local BACnet device (P3): its object database, the handler that answers requests for it, a
/// client for the requests it makes itself (schedules writing to other devices), and the runtime
/// that runs its objects. Put it on a node (<see cref="Attach(BacnetNode)"/>, the device is the node)
/// or on a virtual network behind a router (<see cref="Attach(BacnetVirtualNetwork, ReadOnlySpan{byte})"/>).
/// </summary>
public sealed class BacnetLocalDevice : IAsyncDisposable
{
    /// <summary>File object instance that holds the backup configuration.</summary>
    public const uint ConfigurationFileInstance = 1;

    private readonly ILogger _logger;
    private readonly ILoggerFactory _loggerFactory;
    private readonly BacnetLocalDeviceOptions _options;
    private readonly Channel<BacnetVirtualDelivery> _queue = Channel.CreateUnbounded<BacnetVirtualDelivery>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _stop = new();
    private Task? _processing;
    private IBacnetSender? _sender;
    private BacnetNode? _node;

    /// <summary>Creates the device and its Device object.</summary>
    public BacnetLocalDevice(uint instance, ILoggerFactory? loggerFactory = null, BacnetLocalDeviceOptions? options = null)
    {
        _loggerFactory = loggerFactory ?? NullLoggerFactory.Instance;
        _logger = _loggerFactory.CreateLogger<BacnetLocalDevice>();
        _options = options ?? new BacnetLocalDeviceOptions();
        DeviceId = new BacnetObjectId(BacnetObjectType.Device, instance);
        Database = new BacnetObjectDatabase(_options.ObjectFactory ?? new BacnetObjectFactory());
        RuntimeScheduler = new ObjectRuntimeScheduler(Database);
        Database.RuntimeScheduler = RuntimeScheduler;
        ReadDispatcher = new ReadRequestDispatcher(_options.ReadOptions);
        if (_options.Capabilities is { } capabilities)
        {
            Database.AddOrUpdateObject(new DeviceObject(DeviceId, Database, capabilities));
        }
        else
        {
            Database.AddOrUpdateObject(Database.ObjectFactory.CreateObject(DeviceId, Database));
        }
        Handler = new DeviceDatabaseHandler(
            _loggerFactory.CreateLogger<DeviceDatabaseHandler>(),
            Database,
            DeviceId,
            ReadDispatcher,
            _options.PropertyAccessInterceptor,
            _options.ServicePolicy);
        _sendProxy = new SenderProxy(this);
        Handler.RegisterSender(_sendProxy);
        Client = new ClientTransactionHandler(
            _loggerFactory.CreateLogger<ClientTransactionHandler>(),
            _sendProxy,
            _options.ClientConfig ?? new BacnetDriverConfig(),
            Database,
            DeviceId);
        Database.ScheduleTargetWriter = new ScheduleTargetWriter(_loggerFactory.CreateLogger<ScheduleTargetWriter>(), Database, DeviceId, Client);
    }

    private readonly SenderProxy _sendProxy;

    /// <summary>The Device object identifier.</summary>
    public BacnetObjectId DeviceId { get; }
    /// <summary>The object database.</summary>
    public BacnetObjectDatabase Database { get; }
    /// <summary>Answers requests for the device.</summary>
    public DeviceDatabaseHandler Handler { get; }
    /// <summary>The device's own client.</summary>
    public ClientTransactionHandler Client { get; }
    /// <summary>Runs the objects' periodic work (schedules, trend logs, intrinsic reporting).</summary>
    public ObjectRuntimeScheduler RuntimeScheduler { get; }
    /// <summary>Queue for read requests.</summary>
    public ReadRequestDispatcher ReadDispatcher { get; }
    /// <summary>Where the device sends from, once attached.</summary>
    public IBacnetSender? Sender => _sender;

    /// <summary>Makes the device the application of a node: the node's handlers answer for it.</summary>
    public void Attach(BacnetNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        EnsureDetached();
        _node = node;
        _sender = node;
        node.RegisterHandler(Client);
        node.RegisterHandler(Handler);
    }

    /// <summary>Puts the device on a virtual network as the station with <paramref name="mac"/>.</summary>
    public IBacnetSender Attach(BacnetVirtualNetwork network, ReadOnlySpan<byte> mac)
    {
        ArgumentNullException.ThrowIfNull(network);
        EnsureDetached();
        _sender = network.AddStation(mac, delivery =>
        {
            Enqueue(delivery);
            return Task.CompletedTask;
        });
        return _sender;
    }

    /// <summary>
    /// Queues an APDU for the device (handled in order on the device's own loop). The station
    /// callback of <see cref="Attach(BacnetVirtualNetwork, ReadOnlySpan{byte})"/> does this; an
    /// application that routes traffic to the device itself can call it too.
    /// </summary>
    /// <remarks>
    /// Replies (Simple-ACK, Complex-ACK, Segment-ACK, Error, Reject, Abort) are handled at once,
    /// not queued: the device may be waiting for one of them while it handles a request (a
    /// confirmed notification, or a segmented answer), and queuing it would block the device.
    /// </remarks>
    public void Enqueue(BacnetVirtualDelivery delivery)
    {
        if (delivery.PduType is Bacnet.Core.Apdu.BacnetPduType.ConfirmedRequest or Bacnet.Core.Apdu.BacnetPduType.UnconfirmedRequest)
        {
            _queue.Writer.TryWrite(delivery);
        }
        else
        {
            _ = Task.Run(() => HandleAsync(delivery));
        }
    }

    /// <summary>Starts the object runtime and the message loop.</summary>
    public void Start()
    {
        RuntimeScheduler.Start();
        _processing ??= Task.Run(() => ProcessAsync(_stop.Token));
    }

    /// <summary>Stops the device.</summary>
    public async Task StopAsync()
    {
        if (!_stop.IsCancellationRequested)
        {
            _stop.Cancel();
        }
        _queue.Writer.TryComplete();
        await RuntimeScheduler.StopAsync().ConfigureAwait(false);
        await ReadDispatcher.StopAsync().ConfigureAwait(false);
        if (_node != null)
        {
            _node.UnregisterHandler(Handler);
            _node.UnregisterHandler(Client);
        }
    }

    /// <summary>
    /// Sends I-Am (Clause 16.10.3) with the Device object's Max_APDU_Length_Accepted,
    /// Segmentation_Supported and Vendor_Identifier. <paramref name="destination"/> null broadcasts
    /// on the local network.
    /// </summary>
    public async Task AnnounceAsync(BacnetAddress? destination = null, BacnetSendOptions options = default, CancellationToken cancellationToken = default)
    {
        var sender = _sender ?? throw new InvalidOperationException("Attach the device to a node or a virtual network first.");
        var iAm = BuildIAm();
        if (iAm != null)
        {
            await sender.SendAsync(destination ?? BacnetAddress.CreateBroadcast(), iAm, options, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>The device's I-Am APDU.</summary>
    public byte[]? BuildIAm()
    {
        uint maxApdu = 1476;
        var segmentation = BacnetSegmentation.SegmentedBoth;
        ushort vendor = 999;
        var device = Database.GetObject(DeviceId);
        if (device?.GetPropertyValue(BacnetPropertyIdentifier.MaxApduLengthAccepted)?.RawValue is { } m)
        {
            maxApdu = Convert.ToUInt32(m);
        }
        if (device?.GetPropertyValue(BacnetPropertyIdentifier.SegmentationSupported)?.RawValue is { } s)
        {
            segmentation = (BacnetSegmentation)Convert.ToUInt32(s);
        }
        if (device?.GetPropertyValue(BacnetPropertyIdentifier.VendorIdentifier)?.RawValue is { } v)
        {
            vendor = (ushort)Convert.ToUInt32(v);
        }
        return BacnetMessageBuilder.BuildIAmPayload(DeviceId, (int)maxApdu, segmentation, vendor);
    }

    /// <summary>
    /// Creates (or refreshes) File object 1 with the device's configuration and lists it in
    /// Configuration_Files, so backup and restore (Clause 19.1) work. <paramref name="content"/> null
    /// exports the current database.
    /// </summary>
    public void RefreshConfigurationFile(byte[]? content = null)
    {
        var fileId = new BacnetObjectId(BacnetObjectType.File, ConfigurationFileInstance);
        Database.AddOrUpdateObject(fileId, "ConfigurationFile", "Configuration File");
        if (Database.GetObject(fileId) is FileObject file)
        {
            file.SetContent(content ?? BacnetConfigManager.ExportToBytes(Database));
        }
        if (Database.GetObject(DeviceId) is DeviceObject device)
        {
            try
            {
                if (device.GetProperty<ConfigurationFilesProperty>() is { } files)
                {
                    files.Value = new[] { fileId };
                }
            }
            catch (InvalidOperationException)
            {
                // Backup and restore are not among the device's capabilities.
            }
        }
    }

    /// <summary>Sets Device_Address_Binding: the devices this device knows, for example from a <see cref="BacnetDeviceRegistry"/>.</summary>
    public void SetAddressBindings(IEnumerable<(BacnetObjectId Device, BacnetAddress Address)> bindings)
    {
        if (Database.GetObject(DeviceId) is DeviceObject device)
        {
            device.SetAddressBindings(bindings.Select(b => new BacnetAddressBinding(b.Device, b.Address)).ToArray());
        }
    }

    /// <summary>True when the device is sending a segmented answer to <paramref name="peer"/> with that invoke ID.</summary>
    public bool HasPendingSegmentedTransfer(BacnetAddress peer, byte invokeId) => Handler.HasPendingSegmentedTransfer(peer, invokeId);

    private async Task ProcessAsync(CancellationToken token)
    {
        var reader = _queue.Reader;
        try
        {
            while (await reader.WaitToReadAsync(token).ConfigureAwait(false))
            {
                while (reader.TryRead(out var delivery))
                {
                    await HandleAsync(delivery).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Stopped.
        }
    }

    private async Task HandleAsync(BacnetVirtualDelivery delivery)
    {
        try
        {
            if (delivery.PduType is Bacnet.Core.Apdu.BacnetPduType.ConfirmedRequest or Bacnet.Core.Apdu.BacnetPduType.UnconfirmedRequest)
            {
                await Handler.HandleIncomingMessageAsync(_sendProxy, delivery.Source, delivery.PduType, delivery.Apdu).ConfigureAwait(false);
                return;
            }
            // A reply: to the device's own client, or to the handler (acknowledgements of its
            // confirmed notifications, Segment-ACKs of its segmented answers).
            if (!await Client.HandleIncomingMessageAsync(_sendProxy, delivery.Source, delivery.PduType, delivery.Apdu).ConfigureAwait(false)
                || delivery.PduType is Bacnet.Core.Apdu.BacnetPduType.SimpleAck or Bacnet.Core.Apdu.BacnetPduType.Error or Bacnet.Core.Apdu.BacnetPduType.Reject or Bacnet.Core.Apdu.BacnetPduType.Abort or Bacnet.Core.Apdu.BacnetPduType.SegmentAck)
            {
                await Handler.HandleIncomingMessageAsync(_sendProxy, delivery.Source, delivery.PduType, delivery.Apdu).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Device {DeviceId}: error processing a message", DeviceId);
        }
    }

    private void EnsureDetached()
    {
        if (_sender != null)
        {
            throw new InvalidOperationException("The device is already attached.");
        }
    }

    /// <summary>Stops the device.</summary>
    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _stop.Dispose();
    }

    /// <summary>Sends through whatever the device is attached to (set after construction).</summary>
    private sealed class SenderProxy(BacnetLocalDevice owner) : IBacnetSender
    {
        public Task SendAsync(BacnetAddress destination, ReadOnlyMemory<byte> apdu, BacnetSendOptions options = default, CancellationToken cancellationToken = default) =>
            (owner._sender ?? throw new InvalidOperationException("Attach the device to a node or a virtual network first."))
                .SendAsync(destination, apdu, options, cancellationToken);
    }
}