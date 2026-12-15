using Bacnet.Client.Database;
using Bacnet.Client.Database.Alarm;
using Bacnet.Client.Database.Cov;
using Bacnet.Client.Database.Behaviours;
using Bacnet.Client.Database.NotificationClass;
using Bacnet.Client.Database.ReadRange;
using Bacnet.Client.Database.Properties;
using Bacnet.Client.Debug;
using Bacnet.Client.Exceptions;
using Bacnet.Client.Runtime;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.Core.Services;
using Bacnet.IO;
using Bacnet.IO.Codecs;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;


namespace Bacnet.Client;

public partial class DeviceDatabaseHandler
{
    private async Task HandleSubscribeCovAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.SubscribeCov request)
    {
        await ProcessSubscribeRequestAsync(
            sender,
            destination,
            invokeId,
            BacnetConfirmedServiceChoice.SubscribeCov,
            CovSubscribeRequest.FromSubscribeCov(request));
    }

    private async Task HandleSubscribeCovPropertyAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.SubscribeCovProperty request)
    {
        await ProcessSubscribeRequestAsync(
            sender,
            destination,
            invokeId,
            BacnetConfirmedServiceChoice.SubscribeCovProperty,
            CovSubscribeRequest.FromSubscribeCovProperty(request));
    }

    private async Task ProcessSubscribeRequestAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceChoice serviceChoice,
        CovSubscribeRequest request)
    {
        var deviceObj = _database.GetObject(_deviceId) as DeviceObject;
        if (deviceObj == null)
        {
            await SendErrorAsync(sender, destination, invokeId, serviceChoice, BacnetErrorClass.Device, BacnetErrorCode.InternalError);
            return;
        }

        var result = _covServerService.ProcessSubscribe(deviceObj, request, destination);
        if (!result.IsSuccess)
        {
            await SendErrorAsync(
                sender,
                destination,
                invokeId,
                serviceChoice,
                result.ErrorClass!.Value,
                result.ErrorCode!.Value);
            return;
        }

        await SendSimpleAckAsync(sender, destination, invokeId, serviceChoice);

        if (result.IsCancellation || result.Subscription == null)
            return;

        if (GetDccBehaviour() is { CanInitiate: false })
            return;

        var monitoredObj = _database.GetObject(request.MonitoredObjectIdentifier);
        if (monitoredObj == null)
            return;

        await _covServerService.SendInitialNotificationAsync(
            deviceObj,
            _deviceId,
            result.Subscription,
            monitoredObj,
            sender,
            destination,
            GetNextInvokeId);
    }
    private void OnDatabasePropertyChanged(BacnetObjectBase obj, BacnetPropertyIdentifier propId, BacnetValue val)
    {
        if (propId == BacnetPropertyIdentifier.EventState)
        {
            HandleEventStateChange(obj, val);
            return;
        }

        if (obj is TrendLogObject trendLog &&
            propId == BacnetPropertyIdentifier.LastNotifyRecord &&
            trendLog.TryTakePendingBufferReadyNotification(out var threshold, out var previousCount))
        {
            HandleTrendLogBufferReady(trendLog, threshold, previousCount);
        }

        var deviceObj = _database.GetObject(_deviceId) as DeviceObject;
        if (deviceObj == null || _sender == null)
            return;

        if (GetDccBehaviour() is { CanInitiate: false })
            return;

        _ = _covServerService.HandlePropertyChangedAsync(
            deviceObj,
            _deviceId,
            obj,
            propId,
            val,
            _sender,
            GetNextInvokeId);
    }

    private byte GetNextInvokeId()
    {
        return (byte)(System.Threading.Interlocked.Increment(ref _invokeIdCounter) % 256);
    }

    private void HandleEventStateChange(BacnetObjectBase obj, BacnetValue newVal)
    {
        if (_sender == null)
            return;

        if (GetDccBehaviour() is { CanInitiate: false })
            return;

        try
        {
            uint toStateRaw = newVal.RawValue is uint u ? u : Convert.ToUInt32(newVal.RawValue);
            var toState = (BacnetEventState)toStateRaw;

            _notificationClassDistribution
                .DistributeAsync(
                    _sender,
                    _database,
                    _deviceId,
                    obj,
                    toState,
                    GetNextInvokeId)
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling EventState change notification for object {Id}", obj.ObjectId);
        }
    }

    private void HandleTrendLogBufferReady(TrendLogObject trendLog, uint threshold, uint previousNotificationCount)
    {
        if (_sender == null)
            return;

        if (GetDccBehaviour() is { CanInitiate: false })
            return;

        try
        {
            _notificationClassDistribution
                .DistributeBufferReadyAsync(
                    _sender,
                    _database,
                    _deviceId,
                    trendLog,
                    threshold,
                    previousNotificationCount,
                    GetNextInvokeId)
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling Trend Log BUFFER_READY notification for object {Id}", trendLog.ObjectId);
        }
    }

    private bool HasObjectManagementCapability()
    {
        return _database.GetObject(_deviceId) is DeviceObject device
            && device.GetCapability<ObjectManagementBehaviour>() != null;
    }

    private DeviceCommunicationControlBehaviour? GetDccBehaviour()
    {
        var dcc = (_database.GetObject(_deviceId) as DeviceObject)
            ?.GetCapability<DeviceCommunicationControlBehaviour>();
        dcc?.RestoreIfExpired();
        return dcc;
    }

    private TextMessageBehaviour? GetTextMessageBehaviour()
    {
        return (_database.GetObject(_deviceId) as DeviceObject)
            ?.GetCapability<TextMessageBehaviour>();
    }
}
