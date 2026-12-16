using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bacnet.Core;
using Bacnet.Core.Services;
namespace Bacnet.Client;
/// <summary>The value or the error of one property read by <see cref="ClientTransactionHandler.ReadAllPropertiesAsync"/>.</summary>
/// <param name="Property">The property.</param>
/// <param name="Value">The value, when the read succeeded.</param>
/// <param name="Error">The device's error class and code, when it reported one.</param>
/// <param name="Message">Why the property could not be read.</param>
public sealed record BacnetPropertyReadResult(BacnetPropertyIdentifier Property, BacnetValue? Value, BacnetError? Error = null, string? Message = null)
{
    /// <summary>True when the value was read.</summary>
    public bool IsOk => Value.HasValue;
}
/// <summary>Records read from a Trend Log's Log_Buffer.</summary>
/// <param name="FirstPosition">Position (1-based) of the first record in <paramref name="Records"/>.</param>
/// <param name="Records">The records, oldest first (BACnetLogRecord values).</param>
/// <param name="TotalRecords">Record_Count of the log when it was read.</param>
public sealed record BacnetTrendLogPage(uint FirstPosition, IReadOnlyList<BacnetValue> Records, uint TotalRecords)
{
    /// <summary>True when the log holds more records than were read.</summary>
    public bool Truncated => Records.Count < TotalRecords;
}
/// <summary>One object in an alarm or event state, from GetEventInformation or GetAlarmSummary.</summary>
/// <param name="Object">The event-initiating object.</param>
/// <param name="State">Its event state.</param>
/// <param name="AcknowledgedTransitions">Acked_Transitions.</param>
/// <param name="Detail">The full GetEventInformation summary; null when read with GetAlarmSummary.</param>
/// <param name="Source">The service it came from.</param>
public sealed record BacnetEventSummary(
    BacnetObjectId Object,
    BacnetEventState State,
    BacnetEventTransitionBits AcknowledgedTransitions,
    BacnetConfirmedServiceAck.GetEventInformation.EventSummary? Detail,
    BacnetConfirmedServiceChoice Source);
/// <summary>Result of <see cref="ClientTransactionHandler.WriteFileAsync"/>.</summary>
/// <param name="BytesWritten">Bytes sent.</param>
/// <param name="FileSize">File_Size read back afterwards, when readable.</param>
/// <param name="SizeMatches">False when a stream-access file is still longer than what was written (the device would not truncate it).</param>
public sealed record BacnetFileWriteResult(long BytesWritten, long? FileSize, bool SizeMatches);
/// <summary>
/// Operations built from several requests: whole object lists, all properties of an object,
/// trend logs, event summaries and whole files. They fall back to simpler services when a
/// device does not support the preferred one.
/// </summary>
public partial class ClientTransactionHandler
{
    /// <summary>
    /// Reads a device's Object_List: the whole array, or (for devices that cannot return it in
    /// one answer) its length and then each element.
    /// </summary>
    public async Task<BacnetResponse<IReadOnlyList<BacnetObjectId>>> ReadObjectListAsync(
        BacnetDevice device,
        int maxObjects = 20_000,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var deviceObject = new BacnetObjectId(BacnetObjectType.Device, device.Instance);
        var whole = await ReadPropertyAsync(device, deviceObject, BacnetPropertyIdentifier.ObjectList, null, options, cancellationToken).ConfigureAwait(false);
        if (whole.IsOk)
        {
            var ids = ObjectIds(whole.Value).Distinct().ToArray();
            if (ids.Length > 0)
            {
                return BacnetResponse<IReadOnlyList<BacnetObjectId>>.Ok(ids);
            }
        }
        else if (whole.Status is BacnetResponseStatus.Timeout or BacnetResponseStatus.NoRoute or BacnetResponseStatus.Cancelled)
        {
            return whole.As<IReadOnlyList<BacnetObjectId>>();
        }
        var length = await ReadPropertyAsync(device, deviceObject, BacnetPropertyIdentifier.ObjectList, 0, options, cancellationToken).ConfigureAwait(false);
        if (!length.IsOk)
        {
            return length.As<IReadOnlyList<BacnetObjectId>>();
        }
        var count = Convert.ToUInt32(length.Value.RawValue);
        if (count > maxObjects)
        {
            return BacnetResponse<IReadOnlyList<BacnetObjectId>>.Failed(BacnetResponseStatus.TooLarge, $"Object_List has {count} entries; the limit is {maxObjects}.");
        }
        var list = new List<BacnetObjectId>((int)count);
        for (uint i = 1; i <= count; i++)
        {
            var element = await ReadPropertyAsync(device, deviceObject, BacnetPropertyIdentifier.ObjectList, i, options, cancellationToken).ConfigureAwait(false);
            if (!element.IsOk)
            {
                return element.As<IReadOnlyList<BacnetObjectId>>();
            }
            list.AddRange(ObjectIds(element.Value));
        }
        return BacnetResponse<IReadOnlyList<BacnetObjectId>>.Ok(list.Distinct().ToArray());
    }

    /// <summary>
    /// Reads every property of an object: ReadPropertyMultiple of ALL; else Property_List and one
    /// ReadProperty each; else the identifier, name, type and a few common properties. Properties
    /// that fail are returned with their error.
    /// </summary>
    public async Task<BacnetResponse<IReadOnlyList<BacnetPropertyReadResult>>> ReadAllPropertiesAsync(
        BacnetDevice device,
        BacnetObjectId objectId,
        int maxProperties = 512,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var all = await ReadPropertyMultipleAsync(device, objectId, new[] { BacnetPropertyIdentifier.All }, options, cancellationToken).ConfigureAwait(false);
        if (all.IsOk && all.Value!.Count > 0)
        {
            var results = all.Value.SelectMany(a => a.Results.ToArray()).Select(p => p.ReadResult.IsSuccess
                ? new BacnetPropertyReadResult(p.PropertyIdentifier, p.ReadResult.PropertyValue)
                : new BacnetPropertyReadResult(p.PropertyIdentifier, null, p.ReadResult.PropertyAccessError, p.ReadResult.PropertyAccessError.ToString())).ToArray();
            return BacnetResponse<IReadOnlyList<BacnetPropertyReadResult>>.Ok(results);
        }
        if (all.Status is BacnetResponseStatus.Timeout or BacnetResponseStatus.NoRoute or BacnetResponseStatus.Cancelled)
        {
            return all.As<IReadOnlyList<BacnetPropertyReadResult>>();
        }
        var ids = new List<BacnetPropertyIdentifier>
        {
            BacnetPropertyIdentifier.ObjectIdentifier,
            BacnetPropertyIdentifier.ObjectName,
            BacnetPropertyIdentifier.ObjectType
        };
        var list = await ReadPropertyAsync(device, objectId, BacnetPropertyIdentifier.PropertyList, null, options, cancellationToken).ConfigureAwait(false);
        if (list.IsOk)
        {
            CollectPropertyIds(list.Value.RawValue, ids);
        }
        else
        {
            ids.AddRange(new[] { BacnetPropertyIdentifier.Description, BacnetPropertyIdentifier.PresentValue,
                BacnetPropertyIdentifier.StatusFlags, BacnetPropertyIdentifier.OutOfService, BacnetPropertyIdentifier.Units });
        }
        var distinct = ids.Distinct().ToArray();
        if (distinct.Length > maxProperties)
        {
            return BacnetResponse<IReadOnlyList<BacnetPropertyReadResult>>.Failed(BacnetResponseStatus.TooLarge, $"Property_List has {distinct.Length} entries; the limit is {maxProperties}.");
        }
        var properties = new List<BacnetPropertyReadResult>(distinct.Length);
        foreach (var id in distinct)
        {
            var value = await ReadPropertyAsync(device, objectId, id, null, options, cancellationToken).ConfigureAwait(false);
            if (value.Status == BacnetResponseStatus.Cancelled)
            {
                return value.As<IReadOnlyList<BacnetPropertyReadResult>>();
            }
            properties.Add(value.IsOk
                ? new BacnetPropertyReadResult(id, value.Value)
                : new BacnetPropertyReadResult(id, null, value.Error, value.Message));
        }
        return BacnetResponse<IReadOnlyList<BacnetPropertyReadResult>>.Ok(properties);
    }

    /// <summary>
    /// Reads the newest <paramref name="maxRecords"/> records of a Trend Log (Record_Count, then
    /// ReadRange by position in chunks of <paramref name="chunkSize"/>).
    /// </summary>
    public async Task<BacnetResponse<BacnetTrendLogPage>> ReadTrendLogAsync(
        BacnetDevice device,
        BacnetObjectId trendLog,
        int maxRecords,
        int chunkSize = 50,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxRecords, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(chunkSize, 1);
        var countResponse = await ReadPropertyAsync(device, trendLog, BacnetPropertyIdentifier.RecordCount, null, options, cancellationToken).ConfigureAwait(false);
        if (!countResponse.IsOk)
        {
            return countResponse.As<BacnetTrendLogPage>();
        }
        var total = Convert.ToUInt32(countResponse.Value.RawValue);
        var wanted = (uint)Math.Min(maxRecords, total);
        var first = total - wanted + 1;
        var position = first;
        var records = new List<BacnetValue>((int)wanted);
        while (records.Count < wanted)
        {
            var count = (short)Math.Min(Math.Min(chunkSize, short.MaxValue), wanted - records.Count);
            var page = await ReadRangeAsync(device,
                BacnetConfirmedServiceRequest.ReadRange.CreateByPosition(trendLog, BacnetPropertyIdentifier.LogBuffer, position, count),
                options, cancellationToken).ConfigureAwait(false);
            if (!page.IsOk)
            {
                return page.As<BacnetTrendLogPage>();
            }
            var items = page.Value!.ItemData.ToArray();
            if (items.Length == 0)
            {
                break;
            }
            records.AddRange(items);
            position += (uint)items.Length;
        }
        return BacnetResponse<BacnetTrendLogPage>.Ok(new BacnetTrendLogPage(first, records, total));
    }

    /// <summary>
    /// Reads the objects in an alarm or event state: GetEventInformation page by page, else
    /// GetAlarmSummary for devices that only support the older service.
    /// </summary>
    public async Task<BacnetResponse<IReadOnlyList<BacnetEventSummary>>> ReadEventSummariesAsync(
        BacnetDevice device,
        int maxPages = 100,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var summaries = new List<BacnetEventSummary>();
        BacnetObjectId? last = null;
        for (var page = 0; page < maxPages; page++)
        {
            var response = await GetEventInformationAsync(device, last, options, cancellationToken).ConfigureAwait(false);
            if (!response.IsOk)
            {
                if (page > 0 || response.Status is BacnetResponseStatus.Timeout or BacnetResponseStatus.NoRoute or BacnetResponseStatus.Cancelled)
                {
                    return response.As<IReadOnlyList<BacnetEventSummary>>();
                }
                var alarms = await GetAlarmSummaryAsync(device, options, cancellationToken).ConfigureAwait(false);
                return alarms.IsOk
                    ? BacnetResponse<IReadOnlyList<BacnetEventSummary>>.Ok(alarms.Value!.Summaries.ToArray()
                        .Select(a => new BacnetEventSummary(a.ObjectIdentifier, a.AlarmState, a.AcknowledgedTransitions, null, BacnetConfirmedServiceChoice.GetAlarmSummary))
                        .ToArray())
                    : response.As<IReadOnlyList<BacnetEventSummary>>();
            }
            var ack = response.Value!;
            foreach (var s in ack.ListOfEventSummaries.ToArray())
            {
                summaries.Add(new BacnetEventSummary(s.ObjectIdentifier, s.EventState, s.AcknowledgedTransitions, s, BacnetConfirmedServiceChoice.GetEventInformation));
                last = s.ObjectIdentifier;
            }
            if (!ack.MoreEvents || ack.ListOfEventSummaries.Length == 0)
            {
                break;
            }
        }
        return BacnetResponse<IReadOnlyList<BacnetEventSummary>>.Ok(summaries);
    }

    /// <summary>
    /// Reads a whole File object with AtomicReadFile, in chunks that fit the device's max APDU.
    /// Record-access files are returned as their records joined with line feeds (LF).
    /// </summary>
    public async Task<BacnetResponse<byte[]>> ReadFileAsync(
        BacnetDevice device,
        BacnetObjectId fileId,
        IProgress<long>? progress = null,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var stream = await IsStreamAccessAsync(device, fileId, options, cancellationToken).ConfigureAwait(false);
        var chunk = FileChunkSize(device);
        var data = new List<byte>();
        var start = 0;
        while (true)
        {
            var request = stream
                ? BacnetConfirmedServiceRequest.AtomicReadFile.CreateStreamAccess(fileId, start, (uint)chunk)
                : BacnetConfirmedServiceRequest.AtomicReadFile.CreateRecordAccess(fileId, start, 1);
            var response = await AtomicReadFileAsync(device, request, options, cancellationToken).ConfigureAwait(false);
            if (!response.IsOk)
            {
                return response.As<byte[]>();
            }
            var ack = response.Value!;
            int read;
            if (stream)
            {
                data.AddRange(ack.FileData.ToArray());
                read = ack.FileData.Length;
            }
            else
            {
                var records = ack.FileRecordData.ToArray();
                foreach (var record in records)
                {
                    if (data.Count > 0)
                    {
                        data.Add((byte)'\n');
                    }
                    data.AddRange(record.ToArray());
                }
                read = records.Length;
            }
            progress?.Report(data.Count);
            if (ack.EndOfFile || read == 0)
            {
                return BacnetResponse<byte[]>.Ok(data.ToArray());
            }
            start += read;
        }
    }

    /// <summary>
    /// Replaces the content of a File object with AtomicWriteFile. Truncates first by writing
    /// File_Size 0 (Clause 12.13; devices may refuse), and sets File_Size afterwards for
    /// stream-access files. Record-access files are written one line (LF or CRLF) per record.
    /// </summary>
    public async Task<BacnetResponse<BacnetFileWriteResult>> WriteFileAsync(
        BacnetDevice device,
        BacnetObjectId fileId,
        ReadOnlyMemory<byte> data,
        IProgress<long>? progress = null,
        BacnetRequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var stream = await IsStreamAccessAsync(device, fileId, options, cancellationToken).ConfigureAwait(false);
        await WritePropertyAsync(device, fileId, BacnetPropertyIdentifier.FileSize, BacnetValue.FromUnsigned(0), null, null, options, cancellationToken).ConfigureAwait(false);
        var chunk = FileChunkSize(device);
        if (stream)
        {
            for (var start = 0; start < data.Length; start += chunk)
            {
                var part = data.Slice(start, Math.Min(chunk, data.Length - start));
                var written = await AtomicWriteFileAsync(device, BacnetConfirmedServiceRequest.AtomicWriteFile.CreateStreamAccess(fileId, start, part), options, cancellationToken).ConfigureAwait(false);
                if (!written.IsOk)
                {
                    return written.As<BacnetFileWriteResult>();
                }
                progress?.Report(start + part.Length);
            }
        }
        else
        {
            var lines = SplitLines(data);
            long sent = 0;
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].Length > chunk)
                {
                    return BacnetResponse<BacnetFileWriteResult>.Failed(BacnetResponseStatus.TooLarge, $"Record {i + 1} is longer than {chunk} bytes and does not fit in one request.");
                }
                var written = await AtomicWriteFileAsync(device, BacnetConfirmedServiceRequest.AtomicWriteFile.CreateRecordAccess(fileId, i, 1, new[] { lines[i] }), options, cancellationToken).ConfigureAwait(false);
                if (!written.IsOk)
                {
                    return written.As<BacnetFileWriteResult>();
                }
                sent += lines[i].Length + 1;
                progress?.Report(Math.Min(sent, data.Length));
            }
        }
        long? size = await ReadFileSizeAsync(device, fileId, options, cancellationToken).ConfigureAwait(false);
        if (stream && size > data.Length)
        {
            var truncated = await WritePropertyAsync(device, fileId, BacnetPropertyIdentifier.FileSize, BacnetValue.FromUnsigned((uint)data.Length), null, null, options, cancellationToken).ConfigureAwait(false);
            if (truncated.IsOk)
            {
                size = await ReadFileSizeAsync(device, fileId, options, cancellationToken).ConfigureAwait(false);
            }
        }
        return BacnetResponse<BacnetFileWriteResult>.Ok(new BacnetFileWriteResult(data.Length, size, !stream || size is not { } s || s <= data.Length));
    }

    private async Task<bool> IsStreamAccessAsync(BacnetDevice device, BacnetObjectId fileId, BacnetRequestOptions? options, CancellationToken cancellationToken)
    {
        // File_Access_Method: record-access (0) or stream-access (1). Unreadable means stream access.
        var method = await ReadPropertyAsync(device, fileId, BacnetPropertyIdentifier.FileAccessMethod, null, options, cancellationToken).ConfigureAwait(false);
        return !method.IsOk || Convert.ToUInt32(method.Value.RawValue) != 0;
    }

    private async Task<long?> ReadFileSizeAsync(BacnetDevice device, BacnetObjectId fileId, BacnetRequestOptions? options, CancellationToken cancellationToken)
    {
        var size = await ReadPropertyAsync(device, fileId, BacnetPropertyIdentifier.FileSize, null, options, cancellationToken).ConfigureAwait(false);
        return size.IsOk && size.Value.RawValue is uint or int or ulong or long
            ? Convert.ToInt64(size.Value.RawValue, System.Globalization.CultureInfo.InvariantCulture)
            : null;
    }

    /// <summary>File data per request: the device's max APDU (from I-Am, else 480) less room for the headers.</summary>
    private static int FileChunkSize(BacnetDevice device) => Math.Clamp((device.MaxApdu is > 0 ? device.MaxApdu : 480) - 48, 64, 1400);

    private static List<ReadOnlyMemory<byte>> SplitLines(ReadOnlyMemory<byte> data)
    {
        var lines = new List<ReadOnlyMemory<byte>>();
        var span = data.Span;
        var start = 0;
        for (var i = 0; i <= span.Length; i++)
        {
            if (i == span.Length || span[i] == (byte)'\n')
            {
                var end = i > start && span[i - 1] == (byte)'\r' ? i - 1 : i;
                if (i < span.Length || end > start)
                {
                    lines.Add(data.Slice(start, end - start));
                }
                start = i + 1;
            }
        }
        return lines;
    }

    private static IEnumerable<BacnetObjectId> ObjectIds(BacnetValue value)
    {
        if (value.RawValue is BacnetObjectId id) return new[] { id };
        if (value.RawValue is BacnetObjectId[] ids) return ids;
        if (value.RawValue is IEnumerable<BacnetValue> values) return values.SelectMany(ObjectIds);
        return Array.Empty<BacnetObjectId>();
    }

    private static void CollectPropertyIds(object? raw, List<BacnetPropertyIdentifier> ids)
    {
        if (raw is BacnetValue value)
        {
            CollectPropertyIds(value.RawValue, ids);
        }
        else if (raw is System.Collections.IEnumerable array && raw is not string)
        {
            foreach (var item in array)
            {
                CollectPropertyIds(item, ids);
            }
        }
        else if (raw is not null)
        {
            ids.Add((BacnetPropertyIdentifier)Convert.ToUInt32(raw));
        }
    }
}