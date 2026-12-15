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
        BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage.MessageClassChoice? messageClass = null)
    {
        var req = new BacnetUnconfirmedServiceRequest.UnconfirmedTextMessage(
            textMessageSourceDevice,
            messagePriority,
            message,
            messageClass);
        var payload = BacnetMessageBuilder.BuildUnconfirmedTextMessagePayload(req);
        if (payload == null || payload.Length == 0)
            return;

        await _sender.SendAsync(ResolveAddress(device), payload, SendOptions(device));
    }

    public async Task WhoAmIAsync(ushort vendorId, string modelName, string serialNumber)
    {
        var payload = BacnetMessageBuilder.BuildWhoAmIPayload(
            new BacnetUnconfirmedServiceRequest.WhoAmI(vendorId, modelName, serialNumber));
        if (payload == null || payload.Length == 0)
            return;

        await _sender.SendAsync(BacnetAddress.CreateBroadcast(), payload);
    }

    public async Task YouAreAsync(
        BacnetDevice device,
        ushort vendorId,
        string modelName,
        string serialNumber,
        BacnetObjectId? deviceIdentifier = null,
        byte[]? deviceMacAddress = null)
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

        await _sender.SendAsync(ResolveAddress(device), payload, SendOptions(device));
    }

    public async Task WhoHasAsync(
        BacnetUnconfirmedServiceRequest.WhoHas.ObjectChoice objectChoice,
        BacnetUnconfirmedServiceRequest.WhoHas.Limits? deviceInstanceRangeLimits = null)
    {
        var payload = BacnetMessageBuilder.BuildWhoHasPayload(
            new BacnetUnconfirmedServiceRequest.WhoHas(objectChoice, deviceInstanceRangeLimits));
        if (payload == null || payload.Length == 0)
            return;

        await _sender.SendAsync(BacnetAddress.CreateBroadcast(), payload);
    }

    public async Task TimeSynchronizationAsync(BacnetDateTime time, BacnetDevice? device = null)
    {
        var payload = BacnetMessageBuilder.BuildTimeSynchronizationPayload(time);
        if (payload == null || payload.Length == 0)
            return;

        await _sender.SendAsync(device == null ? BacnetAddress.CreateBroadcast() : ResolveAddress(device), payload, SendOptions(device));
    }

    public async Task TimeSynchronizationAsync(DateTime localTime, BacnetDevice? device = null) =>
        await TimeSynchronizationAsync(BacnetDateTime.FromDateTime(localTime), device);

    public async Task UtcTimeSynchronizationAsync(BacnetDateTime time, BacnetDevice? device = null)
    {
        var payload = BacnetMessageBuilder.BuildUtcTimeSynchronizationPayload(time);
        if (payload == null || payload.Length == 0)
            return;

        await _sender.SendAsync(device == null ? BacnetAddress.CreateBroadcast() : ResolveAddress(device), payload, SendOptions(device));
    }

    public async Task UtcTimeSynchronizationAsync(DateTime utcTime, BacnetDevice? device = null) =>
        await UtcTimeSynchronizationAsync(
            BacnetDateTime.FromDateTime(
                utcTime.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(utcTime, DateTimeKind.Utc)
                    : utcTime.ToUniversalTime()),
            device);
}
