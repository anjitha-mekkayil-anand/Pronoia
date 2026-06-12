namespace Pronoia.Simulator;

/// <summary>
/// Gaussian (normal) noise via Box–Muller. Real sensors jitter around a value;
/// uniform noise would look mechanical. .NET has no built-in normal sampler, so
/// this is the standard transform of two uniform draws.
/// </summary>
internal static class Gaussian
{
    public static double Sample(double mean, double stdDev)
    {
        // Guard the log against 0; shift the open interval (0,1].
        var u1 = 1.0 - Random.Shared.NextDouble();
        var u2 = 1.0 - Random.Shared.NextDouble();
        var z = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2);
        return mean + z * stdDev;
    }
}
