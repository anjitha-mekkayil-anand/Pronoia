using Pronoia.Core;
using Pronoia.Core.Configuration;
using Pronoia.Detection;

namespace Pronoia.Tests;

public class SensorEvaluatorTests
{
    // PUMP-01 vibration: baseline 2.1 mm/s, healthy band 1.0–3.5.
    private static SensorConfig Vibration() => new()
    {
        Type = SensorType.Vibration,
        Unit = "mm/s",
        Baseline = 2.1,
        NormalRange = [1.0, 3.5]
    };

    private static readonly DetectionOptions Options = new()
    {
        WindowSize = 20,
        MinSamples = 5,
        DriftThresholdPercent = 0.15
    };

    [Fact]
    public void Healthy_readings_near_baseline_are_Normal()
    {
        double[] values = [2.10, 2.00, 2.20, 2.05, 2.15, 2.08];

        var result = SensorEvaluator.Evaluate(Vibration(), values, Options);

        Assert.Equal(TriggerKind.Normal, result.Kind);
        Assert.True(Math.Abs(result.DeviationPercent) < Options.DriftThresholdPercent);
    }

    [Fact]
    public void Sustained_in_range_rise_is_Drift()
    {
        // avg ~2.67 → ~+27% from baseline, still under the 3.5 ceiling.
        double[] values = [2.60, 2.70, 2.65, 2.75, 2.60, 2.70];

        var result = SensorEvaluator.Evaluate(Vibration(), values, Options);

        Assert.Equal(TriggerKind.Drift, result.Kind);
        Assert.True(result.DeviationPercent >= Options.DriftThresholdPercent);
        Assert.True(result.RecentAverage <= Vibration().Max); // the point: caught before breach
    }

    [Fact]
    public void Recent_average_outside_range_is_Breach()
    {
        double[] values = [3.60, 3.70, 3.80, 3.65, 3.90, 3.70];

        var result = SensorEvaluator.Evaluate(Vibration(), values, Options);

        Assert.Equal(TriggerKind.Breach, result.Kind);
        Assert.True(result.RecentAverage > Vibration().Max);
    }

    [Fact]
    public void Too_few_samples_is_Normal_with_insufficient_note()
    {
        double[] values = [2.1, 2.0]; // below MinSamples (5)

        var result = SensorEvaluator.Evaluate(Vibration(), values, Options);

        Assert.Equal(TriggerKind.Normal, result.Kind);
        Assert.Contains("insufficient", result.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Drift_catches_the_bearing_wear_ramp_before_it_breaches()
    {
        // Simulates the ramp midpoint: vibration climbing through ~2.5 (≈+19%),
        // still comfortably under 3.5. The detector should already be flagging.
        double[] values = [2.30, 2.40, 2.45, 2.55, 2.50, 2.60];

        var result = SensorEvaluator.Evaluate(Vibration(), values, Options);

        Assert.Equal(TriggerKind.Drift, result.Kind);
        Assert.True(result.RecentAverage < 3.5);
    }
}
