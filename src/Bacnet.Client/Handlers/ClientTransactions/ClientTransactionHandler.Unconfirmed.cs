using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging;
using Bacnet.Client.Database;



namespace Bacnet.Client;

public partial class ClientTransactionHandler
{
    public async Task UnconfirmedTextMessageAsync(
        BacnetDevice device,
        BacnetObjectId textMessageSourceDevice,
        string message,
        BacnetMessagePriority messagePriority = BacnetMessagePriority.Normal,
        BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage.MessageClassChoice? messageClass = null,
        CancellationToken cancellationToken = default)
    {
        var req = new BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage(
            textMessageSourceDevice,
            messagePriority,
            message,
            messageClass);
        var payload = BacnetMessageBuilder.BuildUnconfirmedTextMessagePayload(req);
        if (payload == null || payload.Length == 0)
            return;

        await _sender.SendAsync(ResolveAddress(device), payload, SendOptions(device), cancellationToken);
    }

    public async Task WhoAmIAsync(ushort vendorId, string modelName, string serialNumber,
        CancellationToken cancellationToken = default)
    {
        var payload = BacnetMessageBuilder.BuildWhoAmIPayload(
            new BacnetUnconfirmedServiceRequest.WhoAmI(vendorId, modelName, serialNumber));
        if (payload == null || payload.Length == 0)
            return;

        await _sender.SendAsync(BacnetAddress.CreateBroadcast(), payload, default, cancellationToken);
    }

    public async Task YouAreAsync(
        BacnetDevice device,
        ushort vendorId,
        string modelName,
        string serialNumber,
        BacnetObjectId? deviceIdentifier = null,
        byte[]? deviceMacAddress = null,
        CancellationToken cancellationToken = default)
    {
        var payload = BacnetMessageBuilder.BuildYouArePayload(
            new BacnetUnconfirmedServiceRequest.YouAre(
                vendorId,
                modelName,
                serialNumber,
                deviceIdentifier,
                deviceMacAddress));
        if (payload == null || payload.Length == 0)
            return;

        await _sender.SendAsync(ResolveAddress(device), payload, SendOptions(device), cancellationToken);
    }

    /// <summary>
    /// Who-Has (Clause 16.9). <paramref name="destination"/> null broadcasts on the local network;
    /// use a remote network broadcast (network N, no MAC), 65535 for global, or a device address.
    /// </summary>
    public async Task WhoHasAsync(
        BacnetUnconfirmedServiceRequest.WhoHas.ObjectChoice objectChoice,
        BacnetUnconfirmedServiceRequest.WhoHas.Limits? deviceInstanceRangeLimits = null,
        BacnetAddress? destination = null,
        BacnetSendOptions options = default,
        CancellationToken cancellationToken = default)
    {
        var payload = BacnetMessageBuilder.BuildWhoHasPayload(
            new BacnetUnconfirmedServiceRequest.WhoHas(objectChoice, deviceInstanceRangeLimits))
            ?? throw new ArgumentException("Who-Has could not be encoded.");
        await _sender.SendAsync(destination ?? BacnetAddress.CreateBroadcast(), payload, options, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Who-Is (Clause 16.10), optionally for a range of device instances. <paramref name="destination"/>
    /// null broadcasts on the local network; use a remote network broadcast (network N, no MAC),
    /// 65535 for a global broadcast, or one device's address. The answers (I-Am) go to a
    /// <see cref="BacnetDeviceRegistry"/> registered on the same node.
    /// </summary>
    public async Task WhoIsAsync(
        uint? lowLimit = null,
        uint? highLimit = null,
        BacnetAddress? destination = null,
        BacnetSendOptions options = default,
        CancellationToken cancellationToken = default)
    {
        if (lowLimit.HasValue != highLimit.HasValue || lowLimit > highLimit || highLimit > BacnetDeviceRegistry.WildcardDeviceInstance)
        {
            throw new ArgumentException("Give both device instance limits, in order, between 0 and 4194303.");
        }
        var payload = BacnetMessageBuilder.BuildWhoIsPayload(lowLimit, highLimit)
            ?? throw new ArgumentException("Who-Is could not be encoded.");
        await _sender.SendAsync(destination ?? BacnetAddress.CreateBroadcast(), payload, options, cancellationToken).ConfigureAwait(false);
    }

    public async Task TimeSynchronizationAsync(BacnetDateTime time, BacnetDevice? device = null,
        CancellationToken cancellationToken = default)
    {
        var payload = BacnetMessageBuilder.BuildTimeSynchronizationPayload(time);
        if (payload == null || payload.Length == 0)
            return;

        await _sender.SendAsync(device == null ? BacnetAddress.CreateBroadcast() : ResolveAddress(device), payload, SendOptions(device), cancellationToken);
    }

    public async Task TimeSynchronizationAsync(DateTime localTime, BacnetDevice? device = null, CancellationToken cancellationToken = default) =>
        await TimeSynchronizationAsync(BacnetDateTime.FromDateTime(localTime), device, cancellationToken);

    public async Task UtcTimeSynchronizationAsync(BacnetDateTime time, BacnetDevice? device = null,
        CancellationToken cancellationToken = default)
    {
        var payload = BacnetMessageBuilder.BuildUtcTimeSynchronizationPayload(time);
        if (payload == null || payload.Length == 0)
            return;

        await _sender.SendAsync(device == null ? BacnetAddress.CreateBroadcast() : ResolveAddress(device), payload, SendOptions(device), cancellationToken);
    }

    public async Task UtcTimeSynchronizationAsync(DateTime utcTime, BacnetDevice? device = null, CancellationToken cancellationToken = default) =>
        await UtcTimeSynchronizationAsync(
            BacnetDateTime.FromDateTime(
                utcTime.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(utcTime, DateTimeKind.Utc)
                    : utcTime.ToUniversalTime()),
            device,
            cancellationToken);
}
