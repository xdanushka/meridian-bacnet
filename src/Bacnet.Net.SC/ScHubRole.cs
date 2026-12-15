namespace Bacnet.Net.SC;

public enum ScHubRole
{
    Primary = 0,
    Failover = 1
}

public readonly record struct ScHubCandidate(ScHubRole Role, string Uri);

public static class ScHubConnectionPlan
{
    public static IReadOnlyList<ScHubCandidate> GetCandidates(string primaryHubUri, string? failoverHubUri)
    {
        var candidates = new List<ScHubCandidate>();
        var primary = primaryHubUri?.Trim();
        if (string.IsNullOrWhiteSpace(primary))
        {
            return candidates;
        }

        candidates.Add(new ScHubCandidate(ScHubRole.Primary, primary));

        var failover = failoverHubUri?.Trim();
        if (!string.IsNullOrWhiteSpace(failover) &&
            !string.Equals(failover, primary, StringComparison.OrdinalIgnoreCase))
        {
            candidates.Add(new ScHubCandidate(ScHubRole.Failover, failover));
        }

        return candidates;
    }

    public static TimeSpan ComputeReconnectDelay(int attempt, TimeSpan baseInterval, TimeSpan maxDelay)
    {
        if (attempt <= 0)
        {
            return TimeSpan.Zero;
        }

        var multiplier = Math.Min(attempt, 6);
        var delay = TimeSpan.FromMilliseconds(baseInterval.TotalMilliseconds * Math.Pow(2, multiplier - 1));
        return delay <= maxDelay ? delay : maxDelay;
    }
}
