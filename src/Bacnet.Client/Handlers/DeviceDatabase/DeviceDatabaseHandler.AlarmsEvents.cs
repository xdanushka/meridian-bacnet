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
    private bool TryGetAlarmManagementCapability(out DeviceObject deviceObj)
    {
        deviceObj = null!;
        if (_database.GetObject(_deviceId) is not DeviceObject device)
            return false;

        if (device.GetCapability<AlarmManagementBehaviour>() == null)
            return false;

        deviceObj = device;
        return true;
    }

    private async Task HandleAcknowledgeAlarmAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.AcknowledgeAlarm request)
    {
        if (!TryGetAlarmManagementCapability(out _))
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.AcknowledgeAlarm, BacnetErrorClass.Services, BacnetErrorCode.ServiceRequestDenied);
            return;
        }

        if (!AlarmAcknowledgmentService.TryAcknowledge(_database, request, out var error))
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.AcknowledgeAlarm, error!.Value.ErrorClass, error.Value.ErrorCode);
            return;
        }

        await SendSimpleAckAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.AcknowledgeAlarm);
    }

    private async Task HandleGetAlarmSummaryAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.GetAlarmSummary request,
        uint clientMaxApdu,
        uint clientMaxSegments,
        bool segmentedResponseAccepted)
    {
        if (!TryGetAlarmManagementCapability(out _))
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.GetAlarmSummary, BacnetErrorClass.Services, BacnetErrorCode.ServiceRequestDenied);
            return;
        }

        var ack = AlarmSummaryService.BuildSummary(_database);
        var body = BacnetMessageBuilder.BuildGetAlarmSummaryAckBody(ack);
        if (body == null)
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.GetAlarmSummary, BacnetErrorClass.Device, BacnetErrorCode.InternalError);
            return;
        }

        await SendConfirmedResponseAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.GetAlarmSummary, body, clientMaxApdu, clientMaxSegments, segmentedResponseAccepted);
    }

    private async Task HandleGetEnrollmentSummaryAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.GetEnrollmentSummary request,
        uint clientMaxApdu,
        uint clientMaxSegments,
        bool segmentedResponseAccepted)
    {
        if (!TryGetAlarmManagementCapability(out _))
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.GetEnrollmentSummary, BacnetErrorClass.Services, BacnetErrorCode.ServiceRequestDenied);
            return;
        }

        var ack = EnrollmentSummaryService.Build(_database, request);
        var body = BacnetMessageBuilder.BuildGetEnrollmentSummaryAckBody(ack);
        if (body == null)
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.GetEnrollmentSummary, BacnetErrorClass.Device, BacnetErrorCode.InternalError);
            return;
        }

        await SendConfirmedResponseAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.GetEnrollmentSummary, body, clientMaxApdu, clientMaxSegments, segmentedResponseAccepted);
    }

    private async Task HandleGetEventInformationAsync(
        IBacnetSender sender,
        BacnetAddress destination,
        byte invokeId,
        BacnetConfirmedServiceRequest.GetEventInformation request,
        uint clientMaxApdu,
        uint clientMaxSegments,
        bool segmentedResponseAccepted)
    {
        if (!TryGetAlarmManagementCapability(out _))
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.GetEventInformation, BacnetErrorClass.Services, BacnetErrorCode.ServiceRequestDenied);
            return;
        }

        var ack = EventInformationService.Build(_database, request);
        var body = BacnetMessageBuilder.BuildGetEventInformationAckBody(ack);
        if (body == null)
        {
            await SendErrorAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.GetEventInformation, BacnetErrorClass.Device, BacnetErrorCode.InternalError);
            return;
        }

        await SendConfirmedResponseAsync(sender, destination, invokeId, BacnetConfirmedServiceChoice.GetEventInformation, body, clientMaxApdu, clientMaxSegments, segmentedResponseAccepted);
    }
}
