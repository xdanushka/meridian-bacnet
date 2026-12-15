using Bacnet.Core;
using Bacnet.Core.Enums;

namespace Bacnet.Client.Database.EventEnrollment;

public static class EventEnrollmentReliabilityEvaluator
{
    /// <summary>
    /// Applies precedence: internal config/comms error > monitored object reliability > fault algorithm.
    /// Reliability_Evaluation_Inhibit forces NO_FAULT_DETECTED.
    /// </summary>
    public static BacnetReliability Compose(
        bool reliabilityEvaluationInhibit,
        BacnetReliability? configurationError,
        BacnetReliability? monitoredReliability,
        BacnetReliability? faultAlgorithmReliability)
    {
        if (reliabilityEvaluationInhibit)
            return BacnetReliability.NoFaultDetected;

        if (configurationError.HasValue && configurationError.Value != BacnetReliability.NoFaultDetected)
            return configurationError.Value;

        if (monitoredReliability.HasValue && monitoredReliability.Value != BacnetReliability.NoFaultDetected)
            return monitoredReliability.Value;

        if (faultAlgorithmReliability.HasValue)
            return faultAlgorithmReliability.Value;

        return BacnetReliability.NoFaultDetected;
    }
}
