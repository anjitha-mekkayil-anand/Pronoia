namespace Pronoia.Detection;

/// <summary>
/// Tuning for the change-detector. Deliberately simple: this is the cheap
/// first-pass that decides whether the (expensive) agent is worth waking.
/// </summary>
public sealed class DetectionOptions
{
    /// <summary>How many of the most recent readings to consider.</summary>
    public int WindowSize { get; set; } = 20;

    /// <summary>Minimum readings before a judgement is made (avoids cold-start noise).</summary>
    public int MinSamples { get; set; } = 5;

    /// <summary>
    /// Sustained deviation of the recent average from baseline that counts as drift,
    /// while still inside the normal range. 0.15 = 15%.
    /// </summary>
    public double DriftThresholdPercent { get; set; } = 0.15;
}
