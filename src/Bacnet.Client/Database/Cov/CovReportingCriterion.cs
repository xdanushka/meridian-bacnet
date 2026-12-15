namespace Bacnet.Client.Database.Cov;

/// <summary>
/// How a monitored property change is evaluated for COV notification (ASHRAE 135 Table 13-1 / 13-1a).
/// </summary>
public enum CovReportingCriterion
{
    AnyChange,
    ByIncrement
}
