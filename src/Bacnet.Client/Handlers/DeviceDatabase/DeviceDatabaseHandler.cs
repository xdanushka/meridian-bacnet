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

public partial class DeviceDatabaseHandler : IBacnetServiceHandler
{
    private readonly ILogger _logger;
    private readonly BacnetObjectDatabase _database;
    private BacnetObjectId _deviceId;
    private readonly IReadRequestDispatcher? _readDispatcher;
    private readonly IPropertyAccessInterceptor _accessInterceptor;
    private readonly IDeviceServiceDebugPolicy _serviceDebugPolicy;

    public IObjectLifecycleObserver? LifecycleObserver { get; set; }
    
    public event Action<byte[]>? ConfigurationRestored;
    
    private readonly System.Collections.Concurrent.ConcurrentDictionary<(BacnetAddress Source, byte InvokeId), TaskCompletionSource<SegmentAckInfo>> _activeSegmentedSends = new();

    private struct SegmentAckInfo
    {
        public byte SequenceNumber;
        public byte ActualWindowSize;
        public bool NegativeAck;
    }

    public string Name => "DeviceDatabaseHandler";

    public DeviceDatabaseHandler(
        ILogger logger,
        BacnetObjectDatabase database,
        BacnetObjectId deviceId,
        IReadRequestDispatcher? readDispatcher = null,
        IPropertyAccessInterceptor? accessInterceptor = null,
        IDeviceServiceDebugPolicy? serviceDebugPolicy = null,
        IObjectLifecycleObserver? lifecycleObserver = null)
    {
        _logger = logger;
        _database = database;
        _deviceId = deviceId;
        _readDispatcher = readDispatcher;
        _accessInterceptor = accessInterceptor ?? NullPropertyAccessInterceptor.Instance;
        _serviceDebugPolicy = serviceDebugPolicy ?? NullDeviceServiceDebugPolicy.Instance;
        LifecycleObserver = lifecycleObserver;
        _confirmedNotificationTransactions = new ConfirmedNotificationTransactionManager(logger);
        _notificationClassDistribution = new NotificationClassDistributionService(logger, _confirmedNotificationTransactions);
        _covServerService = new CovServerService(logger, _confirmedNotificationTransactions);
        _database.PropertyChanged += OnDatabasePropertyChanged;
    }

    private IBacnetSender? _sender;
    private int _invokeIdCounter = 0;
    private readonly ConfirmedNotificationTransactionManager _confirmedNotificationTransactions;
    private readonly NotificationClassDistributionService _notificationClassDistribution;
    private readonly CovServerService _covServerService;

    public void RegisterSender(IBacnetSender sender)
    {
        _sender = sender;
    }

    public void Cleanup()
    {
        _database.PropertyChanged -= OnDatabasePropertyChanged;
    }

    public async Task<bool> HandleIncomingMessageAsync(IBacnetSender sender, BacnetAddress source, BacnetPduType pduType, ReadOnlyMemory<byte> apdu)
    {
        if (pduType is BacnetPduType.SimpleAck or BacnetPduType.Error or BacnetPduType.Reject or BacnetPduType.Abort)
        {
            if (_confirmedNotificationTransactions.TryHandleIncoming(source, pduType, apdu.Span))
                return true;
        }

        if (pduType == BacnetPduType.UnconfirmedRequest)
        {
            HandleUnconfirmedRequest(sender, source, apdu);
            return true;
        }
        else if (pduType == BacnetPduType.ConfirmedRequest)
        {
            await HandleConfirmedRequestAsync(sender, source, apdu);
            return true;
        }
        else if (pduType == BacnetPduType.SegmentAck)
        {
            HandleSegmentAck(source, apdu);
            return true;
        }

        return false;
    }
    private async Task HandleConfirmedRequestAsync(IBacnetSender sender, BacnetAddress source, ReadOnlyMemory<byte> apdu)
    {
        if (!BacnetMessageBuilder.TryDecodeConfirmedRequest(
            apdu, 
            out byte invokeId, 
            out var serviceChoice, 
            out var headerParsed, 
            out var readProp, 
            out var readPropMult, 
            out var writeProp,
            out var reinitDevice,
            out var readFile,
            out var writeFile,
            out var subscribeCov,
            out var subscribeCovProperty,
            out var readRange,
            out var acknowledgeAlarm,
            out var getAlarmSummary,
            out var getEnrollmentSummary,
            out var getEventInformation,
            out var createObject,
            out var deleteObject,
            out var writePropMult,
            out var addListElement,
            out var removeListElement,
            out var dcc,
            out var textMessage,
            out bool segmentedResponseAccepted,
            out byte maxSegmentsCode,
            out byte maxApduCode))
        {
            if (headerParsed)
            {              
                await SendRejectAsync(sender, source, invokeId, BacnetRejectReason.InvalidTag);
            }
            return;
        }

        source = NormalizeTransactionPeer(source);

        uint clientMaxApdu = MaxApduFromCode(maxApduCode);
        uint clientMaxSegments = (uint)GetMaxSegmentsCount(maxSegmentsCode);

        if (serviceChoice == BacnetConfirmedServiceChoice.DeviceCommunicationControl && dcc != null)
        {
            _logger.LogInformation("Received DeviceCommunicationControl request from {Src}: {State}", source, dcc.EnableDisable);
            await HandleDeviceCommunicationControlAsync(sender, source, invokeId, dcc);
            return;
        }

        var dccBehaviour = GetDccBehaviour();
        if (dccBehaviour != null && !dccBehaviour.CanRespondToConfirmed(serviceChoice))
        {
            _logger.LogInformation("Dropping {Service} from {Src}: communication is disabled", serviceChoice, source);
            return;
        }

        if (serviceChoice == BacnetConfirmedServiceChoice.ReadProperty && readProp != null)
        {
            _logger.LogDebug("Received ReadProperty request from {Src} for {Obj}.{Prop}", source, readProp.ObjectIdentifier, readProp.PropertyIdentifier);
            await DispatchReadAsync(
                () => HandleReadPropertyAsync(sender, source, invokeId, readProp, clientMaxApdu, clientMaxSegments, segmentedResponseAccepted),
                () => SendReadOverloadErrorAsync(sender, source, invokeId, BacnetConfirmedServiceChoice.ReadProperty));
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.ReadPropertyMultiple && readPropMult != null)
        {
            if (_serviceDebugPolicy.IsReadPropertyMultipleDisabled)
            {
                await SendRejectAsync(sender, source, invokeId, BacnetRejectReason.UnrecognizedService);
                return;
            }

            _logger.LogDebug("Received ReadPropertyMultiple request from {Src}", source);
            await DispatchReadAsync(
                () => HandleReadPropertyMultipleAsync(sender, source, invokeId, readPropMult, clientMaxApdu, clientMaxSegments, segmentedResponseAccepted),
                () => SendReadOverloadErrorAsync(sender, source, invokeId, BacnetConfirmedServiceChoice.ReadPropertyMultiple));
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.WriteProperty && writeProp != null)
        {
            _logger.LogInformation("Received WriteProperty request from {Src} for {Obj}.{Prop}", source, writeProp.ObjectIdentifier, writeProp.PropertyIdentifier);
            await HandleWritePropertyAsync(sender, source, invokeId, writeProp);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.ReinitializeDevice && reinitDevice != null)
        {
            _logger.LogInformation("Received ReinitializeDevice request from {Src}", source);
            await HandleReinitializeDeviceAsync(sender, source, invokeId, reinitDevice);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.AtomicReadFile && readFile != null)
        {
            _logger.LogInformation("Received AtomicReadFile request from {Src} for {FileId}", source, readFile.FileIdentifier);
            await HandleAtomicReadFileAsync(sender, source, invokeId, readFile);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.AtomicWriteFile && writeFile != null)
        {
            _logger.LogInformation("Received AtomicWriteFile request from {Src} for {FileId}", source, writeFile.FileIdentifier);
            await HandleAtomicWriteFileAsync(sender, source, invokeId, writeFile);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.SubscribeCov && subscribeCov != null)
        {
            _logger.LogInformation("Received SubscribeCov request from {Src} for {MonitoredId}", source, subscribeCov.MonitoredObjectIdentifier);
            await HandleSubscribeCovAsync(sender, source, invokeId, subscribeCov);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.SubscribeCovProperty && subscribeCovProperty != null)
        {
            _logger.LogInformation(
                "Received SubscribeCovProperty request from {Src} for {MonitoredId}.{Prop}",
                source,
                subscribeCovProperty.MonitoredObjectIdentifier,
                subscribeCovProperty.MonitoredPropertyIdentifier.PropertyIdentifier);
            await HandleSubscribeCovPropertyAsync(sender, source, invokeId, subscribeCovProperty);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.ReadRange && readRange != null)
        {
            _logger.LogInformation("Received ReadRange request from {Src} for {Obj}.{Prop}", source, readRange.ObjectIdentifier, readRange.PropertyIdentifier);
            await HandleReadRangeAsync(sender, source, invokeId, readRange, clientMaxApdu, clientMaxSegments, segmentedResponseAccepted);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.AcknowledgeAlarm && acknowledgeAlarm != null)
        {
            _logger.LogInformation("Received AcknowledgeAlarm request from {Src} for {Obj}", source, acknowledgeAlarm.EventObjectIdentifier);
            await HandleAcknowledgeAlarmAsync(sender, source, invokeId, acknowledgeAlarm);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.GetAlarmSummary && getAlarmSummary != null)
        {
            _logger.LogInformation("Received GetAlarmSummary request from {Src}", source);
            await HandleGetAlarmSummaryAsync(sender, source, invokeId, getAlarmSummary, clientMaxApdu, clientMaxSegments, segmentedResponseAccepted);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.GetEnrollmentSummary && getEnrollmentSummary != null)
        {
            _logger.LogInformation("Received GetEnrollmentSummary request from {Src}", source);
            await HandleGetEnrollmentSummaryAsync(sender, source, invokeId, getEnrollmentSummary, clientMaxApdu, clientMaxSegments, segmentedResponseAccepted);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.GetEventInformation && getEventInformation != null)
        {
            _logger.LogInformation("Received GetEventInformation request from {Src}", source);
            await HandleGetEventInformationAsync(sender, source, invokeId, getEventInformation, clientMaxApdu, clientMaxSegments, segmentedResponseAccepted);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.CreateObject && createObject != null)
        {
            _logger.LogInformation("Received CreateObject request from {Src}", source);
            await HandleCreateObjectAsync(sender, source, invokeId, createObject, clientMaxApdu, clientMaxSegments, segmentedResponseAccepted);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.DeleteObject && deleteObject != null)
        {
            _logger.LogInformation("Received DeleteObject request from {Src} for {Obj}", source, deleteObject.ObjectIdentifier);
            await HandleDeleteObjectAsync(sender, source, invokeId, deleteObject);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.WritePropertyMultiple && writePropMult != null)
        {
            _logger.LogInformation("Received WritePropertyMultiple request from {Src}", source);
            await HandleWritePropertyMultipleAsync(sender, source, invokeId, writePropMult);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.AddListElement && addListElement != null)
        {
            _logger.LogInformation(
                "Received AddListElement request from {Src} for {Obj}.{Prop}",
                source,
                addListElement.ObjectIdentifier,
                addListElement.PropertyIdentifier);
            await HandleAddListElementAsync(sender, source, invokeId, addListElement);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.RemoveListElement && removeListElement != null)
        {
            _logger.LogInformation(
                "Received RemoveListElement request from {Src} for {Obj}.{Prop}",
                source,
                removeListElement.ObjectIdentifier,
                removeListElement.PropertyIdentifier);
            await HandleRemoveListElementAsync(sender, source, invokeId, removeListElement);
        }
        else if (serviceChoice == BacnetConfirmedServiceChoice.ConfirmedTextMessage && textMessage != null)
        {
            _logger.LogInformation(
                "Received ConfirmedTextMessage from {Src}: {Message}",
                source,
                textMessage.Message);
            await HandleConfirmedTextMessageAsync(sender, source, invokeId, textMessage);
        }
    }

    public bool HasPendingSegmentedTransfer(BacnetAddress peer, byte invokeId) =>
        TryFindSegmentedSend(peer, invokeId, out _);

    private static BacnetAddress NormalizeTransactionPeer(BacnetAddress address)
    {
        if (address.MacLength == 6)
        {
            return new BacnetAddress(0, address.GetMacBytes());
        }

        return address;
    }

    private static bool TransactionPeersMatch(BacnetAddress left, BacnetAddress right)
    {
        return NormalizeTransactionPeer(left).Equals(NormalizeTransactionPeer(right));
    }

    private bool TryFindSegmentedSend(BacnetAddress peer, byte invokeId, out (BacnetAddress Source, byte InvokeId) key)
    {
        peer = NormalizeTransactionPeer(peer);
        key = (peer, invokeId);
        if (_activeSegmentedSends.ContainsKey(key))
        {
            return true;
        }

        foreach (var candidate in _activeSegmentedSends.Keys)
        {
            if (candidate.InvokeId == invokeId && TransactionPeersMatch(candidate.Source, peer))
            {
                key = candidate;
                return true;
            }
        }

        key = default;
        return false;
    }

    private void HandleSegmentAck(BacnetAddress source, ReadOnlyMemory<byte> apdu)
    {
        if (!BacnetMessageBuilder.TryDecodeSegmentAck(apdu, out bool negativeAck, out byte invokeId, out byte seqNum, out byte actualWindowSize))
        {
            return;
        }

        _logger.LogInformation("Received SegmentACK from {Src} for InvokeID {InvokeId}, Seq {SeqNum}, Window {WindowSize}, NegativeAck {Neg}", 
            source, invokeId, seqNum, actualWindowSize, negativeAck);

        if (TryFindSegmentedSend(source, invokeId, out var key) &&
            _activeSegmentedSends.TryGetValue(key, out var tcs))
        {
            tcs.TrySetResult(new SegmentAckInfo
            {
                SequenceNumber = seqNum,
                ActualWindowSize = actualWindowSize,
                NegativeAck = negativeAck
            });
        }
        else
        {
            _logger.LogWarning(
                "SegmentACK from {Src} for invoke {InvokeId} did not match any pending segmented send.",
                source,
                invokeId);
        }
    }
}
