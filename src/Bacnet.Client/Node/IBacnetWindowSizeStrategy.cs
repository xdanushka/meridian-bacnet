namespace Bacnet.Client;

/// <summary>
/// Strategy interface to determine the Actual Window Size for segmented responses.
/// Abstracting this allows switching from conservative (Size 1) to aggressive (Size 16+) strategies.
/// </summary>
public interface IBacnetWindowSizeStrategy
{
    /// <summary>
    /// Calculates the number of segments to receive before sending a Segment-ACK.
    /// </summary>
    /// <param name="proposed">The sender's proposed window size (1-127).</param>
    /// <param name="localLimit">The receiver's maximum segments allowed (1-127).</param>
    /// <returns>The actual window size to use (1-127).</returns>
    byte CalculateActualWindowSize(byte proposed, int localLimit);
}

/// <summary>
/// The standard window size strategy that uses the intersection of the sender's proposal and local capacity.
/// </summary>
public class DefaultWindowSizeStrategy : IBacnetWindowSizeStrategy
{
    public byte CalculateActualWindowSize(byte proposed, int localLimit)
    {
        // Typically, we take the minimum of the sender's proposal and the receiver's capacity.
        // If proposed is 0, it means the sender hasn't specified (older devices), we use a safe default of 1.
        if (proposed == 0) return 1;

        int window = Math.Min((int)proposed, localLimit);
        
        // A window of 0 is invalid according to spec, return at least 1.
        return (byte)Math.Clamp(window, 1, 127);
    }
}
