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
    private async Task SendErrorAsync(IBacnetSender sender, BacnetAddress destination, byte invokeId, BacnetConfirmedServiceChoice serviceChoice, BacnetErrorClass errorClass, BacnetErrorCode errorCode)
    {
        try
        {
            // CreateObject, AddListElement and RemoveListElement must answer with
            // error-type [0] + first-failed-element-number [1] (0 = not tied to an element).
            var payload = BacnetElementError.AppliesTo(serviceChoice)
                ? BacnetMessageBuilder.BuildElementErrorPayload(
                    invokeId, serviceChoice, new BacnetElementError(new BacnetError(errorClass, errorCode)))
                : BacnetMessageBuilder.BuildErrorPayload(invokeId, serviceChoice, errorClass, errorCode);
            if (payload != null)
            {
                await sender.SendAsync(destination, payload);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send Error response");
        }
    }

    public async Task SendRejectAsync(IBacnetSender sender, BacnetAddress destination, byte invokeId, BacnetRejectReason rejectReason)
    {
        try
        {
            var payload = BacnetMessageBuilder.BuildRejectPayload(invokeId, rejectReason);
            if (payload != null)
            {
                await sender.SendAsync(destination, payload);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send Error response");
        }
    }

    private (uint MaxApduLength, BacnetSegmentation SegSupported, uint MaxSegments) GetDeviceCapabilities()
    {
        var deviceObj = _database.GetObject(_deviceId);
        if (deviceObj != null)
        {
            uint maxApdu = 1476;
            var maxApduVal = deviceObj.GetPropertyValue(BacnetPropertyIdentifier.MaxApduLengthAccepted);
            if (maxApduVal != null && maxApduVal.Value.RawValue != null)
            {
                maxApdu = Convert.ToUInt32(maxApduVal.Value.RawValue);
            }

            BacnetSegmentation segSupported = BacnetSegmentation.SegmentedBoth;
            var segSupportedVal = deviceObj.GetPropertyValue(BacnetPropertyIdentifier.SegmentationSupported);
            if (segSupportedVal != null && segSupportedVal.Value.RawValue != null)
            {
                segSupported = (BacnetSegmentation)Convert.ToUInt32(segSupportedVal.Value.RawValue);
            }

            uint maxSegments = 64;
            var maxSegmentsVal = deviceObj.GetPropertyValue(BacnetPropertyIdentifier.MaxSegmentsAccepted);
            if (maxSegmentsVal != null && maxSegmentsVal.Value.RawValue != null)
            {
                maxSegments = Convert.ToUInt32(maxSegmentsVal.Value.RawValue);
            }

            return (maxApdu, segSupported, maxSegments);
        }

        return (1476, BacnetSegmentation.SegmentedBoth, 64);
    }

    private int GetMaxSegmentsCount(uint maxSegmentsChoice)
    {
        return maxSegmentsChoice switch
        {
            0 => 127,
            1 => 2,
            2 => 4,
            3 => 8,
            4 => 16,
            5 => 32,
            6 => 64,
            7 => 127,
            _ => 127
        };
    }

    private uint GetSegmentTimeout()
    {
        var deviceObj = _database.GetObject(_deviceId);
        if (deviceObj != null)
        {
            var timeoutVal = deviceObj.GetPropertyValue(BacnetPropertyIdentifier.ApduSegmentTimeout);
            if (timeoutVal != null && timeoutVal.Value.RawValue != null)
            {
                return Convert.ToUInt32(timeoutVal.Value.RawValue);
            }
        }
        return 5000;
    }

    private uint MaxApduFromCode(byte code)
    {
        return code switch
        {
            0 => 50,
            1 => 128,
            2 => 206,
            3 => 480,
            4 => 1024,
            5 => 1476,
            _ => 1476
        };
    }

    private async Task SendAbortAsync(IBacnetSender sender, BacnetAddress destination, byte invokeId, BacnetAbortReason reason)
    {
        try
        {
            var payload = BacnetMessageBuilder.BuildAbortPayload(invokeId, server: true, (byte)reason);
            if (payload != null)
            {
                await sender.SendAsync(destination, payload);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send Abort response");
        }
    }

    private async Task SendSegmentedComplexAckAsync(
        IBacnetSender sender,
        BacnetAddress destination, 
        byte invokeId, 
        BacnetConfirmedServiceChoice serviceChoice, 
        byte[] serviceAckBody,
        uint maxApdu,
        uint maxSegments,
        uint segmentTimeout)
    {
        destination = NormalizeTransactionPeer(destination);

        var chunks = new System.Collections.Generic.List<byte[]>();
        int offset = 0;
        
        int firstChunkMaxPayload = (int)maxApdu - 5;
        if (firstChunkMaxPayload <= 0) firstChunkMaxPayload = 1;

        int firstChunkSize = Math.Min(serviceAckBody.Length, firstChunkMaxPayload);
        byte[] firstChunk = new byte[1 + firstChunkSize];
        firstChunk[0] = (byte)serviceChoice;
        Array.Copy(serviceAckBody, 0, firstChunk, 1, firstChunkSize);
        chunks.Add(firstChunk);
        offset += firstChunkSize;

        int subsequentChunkMaxPayload = (int)maxApdu - 4;
        if (subsequentChunkMaxPayload <= 0) subsequentChunkMaxPayload = 1;

        while (offset < serviceAckBody.Length)
        {
            int size = Math.Min(serviceAckBody.Length - offset, subsequentChunkMaxPayload);
            byte[] chunk = new byte[size];
            Array.Copy(serviceAckBody, offset, chunk, 0, size);
            chunks.Add(chunk);
            offset += size;
        }

        _logger.LogInformation("Sending segmented ComplexACK response to {Dst} (InvokeID: {InvokeId}, Total Segments: {Count})", 
            destination, invokeId, chunks.Count);

        for (int i = 0; i < chunks.Count; i++)
        {
            bool moreFollows = (i < chunks.Count - 1);
            
            var payload = BacnetMessageBuilder.BuildSegmentPacket(invokeId, moreFollows, (byte)i, chunks[i]);
            if (payload == null)
            {
                _logger.LogError("Failed to build segment packet");
                return;
            }

            var tcs = new TaskCompletionSource<SegmentAckInfo>();
            _activeSegmentedSends[(destination, invokeId)] = tcs;

            try
            {
                _logger.LogInformation("Sending segment {Index}/{Total}", i, chunks.Count - 1);
                await sender.SendAsync(destination, payload);

                var completedTask = await Task.WhenAny(tcs.Task, Task.Delay((int)segmentTimeout));
                if (completedTask != tcs.Task)
                {
                    _logger.LogError("Timeout waiting for SegmentACK from {Dst} on invoke {Id}", destination, invokeId);
                    return;
                }

                var ackInfo = await tcs.Task;
                if (ackInfo.NegativeAck)
                {
                    _logger.LogError("Received negative SegmentACK from {Dst} on segment {Seq}", destination, ackInfo.SequenceNumber);
                    return;
                }
            }
            finally
            {
                _activeSegmentedSends.TryRemove((destination, invokeId), out _);
            }
        }
        
        _logger.LogInformation("Completed sending segmented response successfully.");
    }

    private async Task SendConfirmedResponseAsync(
        IBacnetSender sender,
        BacnetAddress destination, 
        byte invokeId, 
        BacnetConfirmedServiceChoice serviceChoice, 
        byte[] serviceAckBody,
        uint clientMaxApdu,
        uint clientMaxSegments,
        bool clientSegmentedResponseAccepted)
    {
        var (localMaxApdu, localSegSupported, localMaxSegments) = GetDeviceCapabilities();
        var segmentTimeout = GetSegmentTimeout();
        
        // Effective limits are the minimum of local and client negotiated capabilities
        uint maxApdu = Math.Min(localMaxApdu, clientMaxApdu);
        uint maxSegments = Math.Min(localMaxSegments, clientMaxSegments);
        
        // Segmented response is only allowed if local supports transmit/both AND client accepts it
        bool segSupported = (localSegSupported == BacnetSegmentation.SegmentedTransmit || localSegSupported == BacnetSegmentation.SegmentedBoth) && clientSegmentedResponseAccepted;

        int totalApduSize = serviceAckBody.Length + 4;

        if (totalApduSize <= maxApdu)
        {
            var result = BacnetMessageBuilder.BuildUnsegmentedComplexAck(invokeId, serviceChoice, serviceAckBody);
            if (result != null)
            {
                await sender.SendAsync(destination, result);
            }
        }
        else
        {
            if (segSupported)
            {
                int rawChunksCount = 1 + (int)Math.Ceiling((double)(serviceAckBody.Length - (maxApdu - 5)) / (maxApdu - 4));
                if (rawChunksCount > maxSegments)
                {
                    _logger.LogWarning("Required segments {RawChunks} exceeds effective max segments configuration {MaxSegments}. Aborting.", rawChunksCount, maxSegments);
                    await SendAbortAsync(sender, destination, invokeId, BacnetAbortReason.ApduTooLong);
                }
                else
                {
                    await SendSegmentedComplexAckAsync(sender, destination, invokeId, serviceChoice, serviceAckBody, maxApdu, maxSegments, segmentTimeout);
                }
            }
            else
            {
                _logger.LogWarning("Response size {Size} requires segmentation but Segmentation is not supported by either local device ({LocalConfig}) or remote client ({ClientConfig}). Aborting.", 
                    totalApduSize, localSegSupported, clientSegmentedResponseAccepted);
                await SendAbortAsync(sender, destination, invokeId, BacnetAbortReason.SegmentationNotSupported);
            }
        }
    }
}
