using System.Collections.Concurrent;
using Bacnet.Core;
using Bacnet.Core.Apdu;
using Bacnet.IO;
using Bacnet.Client.Database;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bacnet.Client.Runtime;

/// <summary>
/// Tracks outbound confirmed event/COV notifications until Simple-ACK or retry exhaustion.
/// </summary>
public sealed class ConfirmedNotificationTransactionManager
{
    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<(string Peer, byte InvokeId), PendingTransaction> _pending = new();

    public ConfirmedNotificationTransactionManager(ILogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
    }

    public async Task<bool> SendConfirmedAsync(
        IBacnetSender sender,
        DeviceObject device,
        BacnetAddress destination,
        byte[] payload,
        byte invokeId,
        BacnetConfirmedServiceChoice expectedAckService,
        byte priority = 0)
    {
        int timeoutMs = ReadApduTimeoutMs(device);
        int maxRetries = ReadMaxRetries(device);
        var peer = NormalizePeer(destination);
        var key = (peer, invokeId);

        var pending = new PendingTransaction(expectedAckService);
        if (!_pending.TryAdd(key, pending))
        {
            _logger.LogWarning(
                "Duplicate invoke ID {InvokeId} for confirmed notification to {Peer}",
                invokeId,
                peer);
            return false;
        }

        try
        {
            int totalAttempts = maxRetries + 1;
            for (int attempt = 1; attempt <= totalAttempts; attempt++)
            {
                var ackTask = pending.BeginWaitForAckAsync(timeoutMs);
                await sender.SendAsync(destination, payload, new BacnetSendOptions { Priority = priority });
                _logger.LogDebug(
                    "Sent confirmed notification invoke {InvokeId} to {Peer} (attempt {Attempt}/{Total})",
                    invokeId,
                    peer,
                    attempt,
                    totalAttempts);

                if (await ackTask)
                {
                    _logger.LogDebug(
                        "Confirmed notification invoke {InvokeId} acknowledged by {Peer}",
                        invokeId,
                        peer);
                    return true;
                }

                if (attempt < totalAttempts)
                {
                    _logger.LogInformation(
                        "Confirmed notification invoke {InvokeId} to {Peer} timed out; retrying ({Attempt}/{Total})",
                        invokeId,
                        peer,
                        attempt,
                        totalAttempts);
                }
            }

            _logger.LogWarning(
                "Confirmed notification invoke {InvokeId} to {Peer} failed after {Attempts} attempts",
                invokeId,
                peer,
                totalAttempts);
            return false;
        }
        finally
        {
            _pending.TryRemove(key, out _);
        }
    }

    public bool TryHandleIncoming(BacnetAddress source, BacnetPduType pduType, ReadOnlySpan<byte> apdu)
    {
        if (apdu.Length < 2)
            return false;

        byte invokeId = apdu[1];
        var key = (NormalizePeer(source), invokeId);
        if (!_pending.TryGetValue(key, out var pending))
            return false;

        switch (pduType)
        {
            case BacnetPduType.SimpleAck:
                if (!BacnetApduCodec.TryDecodeSimpleAckHeader(apdu, out _, out var serviceChoice, out _))
                    return false;

                if (serviceChoice != pending.ExpectedAckService)
                    return false;

                return pending.TryCompleteAttempt(true);

            case BacnetPduType.Error:
            case BacnetPduType.Reject:
            case BacnetPduType.Abort:
                return pending.TryCompleteAttempt(false);

            default:
                return false;
        }
    }

    private static int ReadApduTimeoutMs(DeviceObject device)
    {
        var value = device.GetPropertyValue(BacnetPropertyIdentifier.ApduTimeout);
        if (value is { RawValue: not null })
            return Math.Max(1, Convert.ToInt32(value.Value.RawValue));

        return 6000;
    }

    private static int ReadMaxRetries(DeviceObject device)
    {
        var value = device.GetPropertyValue(BacnetPropertyIdentifier.NumberOfApduRetries);
        if (value is { RawValue: not null })
            return Math.Max(0, Convert.ToInt32(value.Value.RawValue));

        return 3;
    }

    internal static string NormalizePeer(BacnetAddress address)
    {
        if (address.MacLength == 6)
            return new BacnetAddress(0, address.GetMacBytes()).ToString();

        return address.ToString();
    }

    private sealed class PendingTransaction
    {
        private readonly object _gate = new();
        private TaskCompletionSource<bool>? _attemptCompletion;

        public PendingTransaction(BacnetConfirmedServiceChoice expectedAckService)
        {
            ExpectedAckService = expectedAckService;
        }

        public BacnetConfirmedServiceChoice ExpectedAckService { get; }

        public Task<bool> BeginWaitForAckAsync(int timeoutMs)
        {
            TaskCompletionSource<bool> attemptCompletion;
            lock (_gate)
            {
                _attemptCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                attemptCompletion = _attemptCompletion;
            }

            return WaitForAttemptAsync(attemptCompletion, timeoutMs);
        }

        private static async Task<bool> WaitForAttemptAsync(TaskCompletionSource<bool> attemptCompletion, int timeoutMs)
        {
            using var timeoutCts = new CancellationTokenSource(timeoutMs);
            var timeoutTask = Task.Delay(Timeout.Infinite, timeoutCts.Token);
            var winner = await Task.WhenAny(attemptCompletion.Task, timeoutTask).ConfigureAwait(false);
            if (winner == attemptCompletion.Task)
                return await attemptCompletion.Task.ConfigureAwait(false);

            return false;
        }

        public bool TryCompleteAttempt(bool success)
        {
            lock (_gate)
            {
                return _attemptCompletion?.TrySetResult(success) ?? false;
            }
        }
    }
}
