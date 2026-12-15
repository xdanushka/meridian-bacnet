using Bacnet.Core;
using Bacnet.Core.Enums;

namespace Bacnet.Client.Database.EventEnrollment;

/// <summary>
/// Snapshot of the monitored object property and Table 12-15.1 additional properties.
/// </summary>
public sealed record EventEnrollmentMonitoredContext
{
    public BacnetValue MonitoredValue { get; init; } = BacnetValue.Null;
    public BacnetStatusFlags? StatusFlags { get; init; }
    public BacnetValue? PresentValue { get; init; }
    public BacnetReliability? MonitoredReliability { get; init; }
    public BacnetValue? FeedbackValue { get; init; }
    public double? SetpointValue { get; init; }
    public uint? TotalRecordCount { get; init; }
    public BacnetValue? OperationExpected { get; init; }
    public BacnetValue? ModeValue { get; init; }
    public object? MonitoredList { get; init; }
}
