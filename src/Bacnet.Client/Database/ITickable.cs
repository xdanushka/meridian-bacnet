namespace Bacnet.Client.Database;

/// <summary>
/// Marker interface for BACnet objects that require a per-second tick
/// to process time-delay countdowns in their intrinsic reporting algorithms.
/// Implemented by all 9 object types that carry IntrinsicReportingBehaviour.
/// </summary>
public interface ITickable
{
    /// <summary>
    /// Called once per ObjectRuntimeScheduler tick (every second).
    /// Evaluates whether any pending TimeDelay has expired and commits transitions.
    /// </summary>
    void Tick();
}
