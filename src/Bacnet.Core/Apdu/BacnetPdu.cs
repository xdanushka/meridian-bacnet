using System;

namespace Bacnet.Core.Apdu;

/// <summary>
/// Identifies the PDU type encoded in the first nibble of the APDU header.
/// </summary>
public enum BacnetPduType : byte
{
    /// <summary>0 – Confirmed-Request-PDU</summary>
    ConfirmedRequest = 0,
    /// <summary>1 – Unconfirmed-Request-PDU</summary>
    UnconfirmedRequest = 1,
    /// <summary>2 – SimpleACK-PDU</summary>
    SimpleAck = 2,
    /// <summary>3 – ComplexACK-PDU</summary>
    ComplexAck = 3,
    /// <summary>4 – SegmentACK-PDU</summary>
    SegmentAck = 4,
    /// <summary>5 – Error-PDU</summary>
    Error = 5,
    /// <summary>6 – Reject-PDU</summary>
    Reject = 6,
    /// <summary>7 – Abort-PDU</summary>
    Abort = 7,
}

/// <summary>
/// Abstract base for all BACnet Application Protocol Data Units (APDUs).
/// Corresponds to the top-level BACnetPDU CHOICE in ASHRAE 135-2020 Clause 21.1.
/// </summary>
/// <remarks>
/// Use C# pattern matching to discriminate variants:
/// <code>
/// switch (pdu)
/// {
///     case BacnetPdu.ConfirmedRequest req: ...
///     case BacnetPdu.SimpleAck ack: ...
/// }
/// </code>
/// Each concrete subclass is a nested sealed class.
/// The <c>service-request</c> and <c>service-ack</c> payloads are stored as
/// <see cref="ReadOnlyMemory{T}"/> of <see cref="byte"/> — they are decoded
/// by the service layer in Phase 3.
/// </remarks>
public abstract class BacnetPdu
{
    /// <summary>PDU type tag encoded in the wire header.</summary>
    public abstract BacnetPduType PduType { get; }

    // Prevent external subclassing
    private BacnetPdu() { }

    // ============================================================
    // [0] BACnet-Confirmed-Request-PDU
    // ============================================================

    /// <summary>A confirmed service request that expects an acknowledgment.</summary>
    public sealed class ConfirmedRequest : BacnetPdu
    {
        /// <inheritdoc/>
        public override BacnetPduType PduType => BacnetPduType.ConfirmedRequest;

        /// <summary>True if this PDU is one segment of a larger segmented message.</summary>
        public bool SegmentedMessage { get; }

        /// <summary>True if more segments follow this one.</summary>
        public bool MoreFollows { get; }

        /// <summary>True if the sender accepts a segmented response.</summary>
        public bool SegmentedResponseAccepted { get; }

        /// <summary>Maximum number of segments the sender can accept.</summary>
        public BacnetMaxSegments MaxSegmentsAccepted { get; }

        /// <summary>Maximum APDU size the sender can accept.</summary>
        public BacnetMaxApduLength MaxApduLengthAccepted { get; }

        /// <summary>Invoke ID for correlating requests with responses (0–255).</summary>
        public byte InvokeId { get; }

        /// <summary>Segment sequence number. Only present when <see cref="SegmentedMessage"/> is true.</summary>
        public byte? SequenceNumber { get; }

        /// <summary>Proposed window size for segmented transfer (1–127). Only present when segmented.</summary>
        public byte? ProposedWindowSize { get; }

        /// <summary>The confirmed service being requested.</summary>
        public BacnetConfirmedServiceChoice ServiceChoice { get; }

        /// <summary>
        /// The encoded service request payload.
        /// Decoded by the service-specific parser in the IO layer.
        /// </summary>
        public ReadOnlyMemory<byte> ServiceRequest { get; }

        /// <summary>Initializes a non-segmented confirmed request.</summary>
        public ConfirmedRequest(
            bool segmentedResponseAccepted,
            BacnetMaxSegments maxSegmentsAccepted,
            BacnetMaxApduLength maxApduLengthAccepted,
            byte invokeId,
            BacnetConfirmedServiceChoice serviceChoice,
            ReadOnlyMemory<byte> serviceRequest,
            bool segmentedMessage = false,
            bool moreFollows = false,
            byte? sequenceNumber = null,
            byte? proposedWindowSize = null)
        {
            SegmentedMessage = segmentedMessage;
            MoreFollows = moreFollows;
            SegmentedResponseAccepted = segmentedResponseAccepted;
            MaxSegmentsAccepted = maxSegmentsAccepted;
            MaxApduLengthAccepted = maxApduLengthAccepted;
            InvokeId = invokeId;
            SequenceNumber = sequenceNumber;
            ProposedWindowSize = proposedWindowSize;
            ServiceChoice = serviceChoice;
            ServiceRequest = serviceRequest;
        }
    }

    // ============================================================
    // [1] BACnet-Unconfirmed-Request-PDU
    // ============================================================

    /// <summary>An unconfirmed service request — fire and forget, no ACK expected.</summary>
    public sealed class UnconfirmedRequest : BacnetPdu
    {
        /// <inheritdoc/>
        public override BacnetPduType PduType => BacnetPduType.UnconfirmedRequest;

        /// <summary>The unconfirmed service being sent.</summary>
        public BacnetUnconfirmedServiceChoice ServiceChoice { get; }

        /// <summary>The encoded service request payload.</summary>
        public ReadOnlyMemory<byte> ServiceRequest { get; }

        /// <summary>Initializes an unconfirmed request.</summary>
        public UnconfirmedRequest(BacnetUnconfirmedServiceChoice serviceChoice, ReadOnlyMemory<byte> serviceRequest)
        {
            ServiceChoice = serviceChoice;
            ServiceRequest = serviceRequest;
        }
    }

    // ============================================================
    // [2] BACnet-SimpleACK-PDU
    // ============================================================

    /// <summary>A simple acknowledgment — confirms a service was executed successfully with no response data.</summary>
    public sealed class SimpleAck : BacnetPdu
    {
        /// <inheritdoc/>
        public override BacnetPduType PduType => BacnetPduType.SimpleAck;

        /// <summary>Correlates this ACK to the original request.</summary>
        public byte InvokeId { get; }

        /// <summary>The confirmed service being acknowledged.</summary>
        public BacnetConfirmedServiceChoice ServiceAckChoice { get; }

        /// <summary>Initializes a simple ACK.</summary>
        public SimpleAck(byte invokeId, BacnetConfirmedServiceChoice serviceAckChoice)
        {
            InvokeId = invokeId;
            ServiceAckChoice = serviceAckChoice;
        }
    }

    // ============================================================
    // [3] BACnet-ComplexACK-PDU
    // ============================================================

    /// <summary>A complex acknowledgment — confirms service execution and carries response data.</summary>
    public sealed class ComplexAck : BacnetPdu
    {
        /// <inheritdoc/>
        public override BacnetPduType PduType => BacnetPduType.ComplexAck;

        /// <summary>True if this ACK is one segment of a larger segmented response.</summary>
        public bool SegmentedMessage { get; }

        /// <summary>True if more segments follow this one.</summary>
        public bool MoreFollows { get; }

        /// <summary>Correlates this ACK to the original request.</summary>
        public byte InvokeId { get; }

        /// <summary>Segment sequence number. Only present when <see cref="SegmentedMessage"/> is true.</summary>
        public byte? SequenceNumber { get; }

        /// <summary>Proposed window size (1–127). Only present when segmented.</summary>
        public byte? ProposedWindowSize { get; }

        /// <summary>The confirmed service being acknowledged.</summary>
        public BacnetConfirmedServiceChoice ServiceAckChoice { get; }

        /// <summary>The encoded service-specific response payload.</summary>
        public ReadOnlyMemory<byte> ServiceAck { get; }

        /// <summary>Initializes a complex ACK.</summary>
        public ComplexAck(
            byte invokeId,
            BacnetConfirmedServiceChoice serviceAckChoice,
            ReadOnlyMemory<byte> serviceAck,
            bool segmentedMessage = false,
            bool moreFollows = false,
            byte? sequenceNumber = null,
            byte? proposedWindowSize = null)
        {
            SegmentedMessage = segmentedMessage;
            MoreFollows = moreFollows;
            InvokeId = invokeId;
            SequenceNumber = sequenceNumber;
            ProposedWindowSize = proposedWindowSize;
            ServiceAckChoice = serviceAckChoice;
            ServiceAck = serviceAck;
        }
    }

    // ============================================================
    // [4] BACnet-SegmentACK-PDU
    // ============================================================

    /// <summary>Acknowledges receipt of one or more segments during a segmented transfer.</summary>
    public sealed class SegmentAck : BacnetPdu
    {
        /// <inheritdoc/>
        public override BacnetPduType PduType => BacnetPduType.SegmentAck;

        /// <summary>True if this is a negative acknowledgment (NAK) — segment was not received correctly.</summary>
        public bool NegativeAck { get; }

        /// <summary>True if the server is acknowledging; false if the client is.</summary>
        public bool Server { get; }

        /// <summary>The invoke ID of the original transaction.</summary>
        public byte OriginalInvokeId { get; }

        /// <summary>The sequence number of the last segment received (0–255).</summary>
        public byte SequenceNumber { get; }

        /// <summary>The window size the sender is proposing for subsequent segments (1–127).</summary>
        public byte ActualWindowSize { get; }

        /// <summary>Initializes a segment ACK.</summary>
        public SegmentAck(bool negativeAck, bool server, byte originalInvokeId,
            byte sequenceNumber, byte actualWindowSize)
        {
            NegativeAck = negativeAck;
            Server = server;
            OriginalInvokeId = originalInvokeId;
            SequenceNumber = sequenceNumber;
            ActualWindowSize = actualWindowSize;
        }
    }

    // ============================================================
    // [5] BACnet-Error-PDU
    // ============================================================

    /// <summary>Returned when a confirmed service request cannot be carried out.</summary>
    /// <remarks>
    /// Most services report a plain <see cref="BacnetError"/>. Some services add data to it:
    /// WritePropertyMultiple (<see cref="WritePropertyMultipleError"/>) and CreateObject,
    /// AddListElement and RemoveListElement (<see cref="ElementError"/>).
    /// <see cref="Error"/> always holds the class/code pair, whichever form was used.
    /// </remarks>
    public sealed class ErrorPdu : BacnetPdu
    {
        /// <inheritdoc/>
        public override BacnetPduType PduType => BacnetPduType.Error;

        /// <summary>The invoke ID of the request that caused the error.</summary>
        public byte OriginalInvokeId { get; }

        /// <summary>The service that generated the error.</summary>
        public BacnetConfirmedServiceChoice ErrorChoice { get; }

        /// <summary>The error class and code pair.</summary>
        public BacnetError Error { get; }

        /// <summary>The WritePropertyMultiple error body, when <see cref="ErrorChoice"/> is WritePropertyMultiple.</summary>
        public WritePropertyMultipleError? WritePropertyMultipleError { get; }

        /// <summary>The CreateObject / ChangeList error body, when <see cref="ErrorChoice"/> is one of those services.</summary>
        public BacnetElementError? ElementError { get; }

        /// <summary>Initializes an error PDU with a plain error.</summary>
        public ErrorPdu(byte originalInvokeId, BacnetConfirmedServiceChoice errorChoice, BacnetError error)
        {
            OriginalInvokeId = originalInvokeId;
            ErrorChoice = errorChoice;
            Error = error;
        }

        /// <summary>Initializes a WritePropertyMultiple error PDU.</summary>
        public ErrorPdu(byte originalInvokeId, WritePropertyMultipleError error)
            : this(originalInvokeId, BacnetConfirmedServiceChoice.WritePropertyMultiple, error.Error)
        {
            WritePropertyMultipleError = error;
        }

        /// <summary>Initializes a CreateObject, AddListElement or RemoveListElement error PDU.</summary>
        /// <exception cref="ArgumentException">Thrown when <paramref name="errorChoice"/> does not use this error body.</exception>
        public ErrorPdu(byte originalInvokeId, BacnetConfirmedServiceChoice errorChoice, BacnetElementError error)
            : this(originalInvokeId, errorChoice, error.Error)
        {
            if (!BacnetElementError.AppliesTo(errorChoice))
                throw new ArgumentException($"{errorChoice} does not report a first-failed-element error.", nameof(errorChoice));
            ElementError = error;
        }
    }

    // ============================================================
    // [6] BACnet-Reject-PDU
    // ============================================================

    /// <summary>
    /// Indicates the device rejected the request because it was syntactically invalid
    /// or used an unrecognized service code.
    /// </summary>
    public sealed class RejectPdu : BacnetPdu
    {
        /// <inheritdoc/>
        public override BacnetPduType PduType => BacnetPduType.Reject;

        /// <summary>The invoke ID of the request being rejected.</summary>
        public byte OriginalInvokeId { get; }

        /// <summary>Why the request was rejected.</summary>
        public BacnetRejectReason RejectReason { get; }

        /// <summary>Initializes a reject PDU.</summary>
        public RejectPdu(byte originalInvokeId, BacnetRejectReason rejectReason)
        {
            OriginalInvokeId = originalInvokeId;
            RejectReason = rejectReason;
        }
    }

    // ============================================================
    // [7] BACnet-Abort-PDU
    // ============================================================

    /// <summary>
    /// Aborts an in-progress segmented transaction or signals that the
    /// transaction state machine has terminated abnormally.
    /// </summary>
    public sealed class AbortPdu : BacnetPdu
    {
        /// <inheritdoc/>
        public override BacnetPduType PduType => BacnetPduType.Abort;

        /// <summary>True if the server is sending the abort; false if the client.</summary>
        public bool Server { get; }

        /// <summary>The invoke ID of the transaction being aborted.</summary>
        public byte OriginalInvokeId { get; }

        /// <summary>Why the transaction is being aborted.</summary>
        public BacnetAbortReason AbortReason { get; }

        /// <summary>Initializes an abort PDU.</summary>
        public AbortPdu(bool server, byte originalInvokeId, BacnetAbortReason abortReason)
        {
            Server = server;
            OriginalInvokeId = originalInvokeId;
            AbortReason = abortReason;
        }
    }
}
