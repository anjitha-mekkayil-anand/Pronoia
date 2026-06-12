using Pronoia.Core;
using Pronoia.Core.Configuration;

namespace Pronoia.Simulator;

/// <summary>
/// A single sensor's signal generator. Produces a healthy baseline — readings
/// jitter around the configured baseline with enough spread to look real but tight
/// enough to stay inside the normal range. If a <see cref="ScenarioEffect"/> is
/// attached, the baseline drifts over time per that effect (Phase 2b).
/// </summary>
public sealed class SensorSignal
{
    private readonly SensorConfig _config;
    private readonly double _stdDev;
    private readonly ScenarioEffect? _effect;
    private readonly int _startAfter;

    public SensorSignal(SensorConfig config, ScenarioEffect? effect = null, int startAfterReadings = 0)
    {
        _config = config;
        _effect = effect;
        _startAfter = startAfterReadings;

        // Spread the noise across ~1/8 of the normal band, so ±2σ stays comfortably
        // within range. Fall back to a small relative spread if no range is given.
        var span = _config.Max - _config.Min;
        _stdDev = span is > 0 and < double.MaxValue
            ? span / 8.0
            : Math.Max(0.01, Math.Abs(_config.Baseline) * 0.02);
    }

    public SensorType Type => _config.Type;
    public string Unit => _config.Unit;
    public double Min => _config.Min;
    public double Max => _config.Max;
    public bool HasEffect => _effect is not null;

    /// <summary>The healthy or drifting value at a given tick, plus Gaussian jitter.</summary>
    public double Next(int tickIndex)
    {
        var factor = _effect?.FactorAt(tickIndex, _startAfter) ?? 1.0;
        return (_config.Baseline * factor) + Gaussian.Sample(0.0, _stdDev);
    }
}
