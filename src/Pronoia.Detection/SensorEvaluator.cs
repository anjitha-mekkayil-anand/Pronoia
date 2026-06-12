using Pronoia.Core.Configuration;

namespace Pronoia.Detection;

/// <summary>
/// Pure assessment of one sensor from its recent values. No I/O — this is the
/// unit-testable heart of the detector. Uses the recent <i>average</i> rather than
/// the latest single reading, so sensor noise doesn't trip a false alarm.
/// </summary>
public static class SensorEvaluator
{
    public static SensorAssessment Evaluate(
        SensorConfig config, IReadOnlyList<double> recentValues, DetectionOptions options)
    {
        var n = recentValues.Count;

        if (n < options.MinSamples)
        {
            var seen = n == 0 ? config.Baseline : recentValues.Average();
            return new SensorAssessment(
                config.Type, TriggerKind.Normal, config.Baseline,
                Math.Round(seen, 3), 0.0, n, $"insufficient data ({n} sample(s))");
        }

        // Consider at most the most recent WindowSize values.
        var window = n > options.WindowSize
            ? recentValues.Skip(n - options.WindowSize).ToArray()
            : recentValues;

        var avg = window.Average();
        var deviation = config.Baseline != 0.0 ? (avg - config.Baseline) / config.Baseline : 0.0;

        TriggerKind kind;
        string detail;

        if (avg > config.Max || avg < config.Min)
        {
            kind = TriggerKind.Breach;
            detail = $"recent avg {avg:F2} {config.Unit} outside range [{config.Min:F2}, {config.Max:F2}]";
        }
        else if (Math.Abs(deviation) >= options.DriftThresholdPercent)
        {
            kind = TriggerKind.Drift;
            detail = $"recent avg {avg:F2} {config.Unit} is {deviation:+0.0%;-0.0%} from baseline {config.Baseline:F2} (still in range)";
        }
        else
        {
            kind = TriggerKind.Normal;
            detail = $"recent avg {avg:F2} {config.Unit} near baseline {config.Baseline:F2} ({deviation:+0.0%;-0.0%})";
        }

        return new SensorAssessment(
            config.Type, kind, config.Baseline,
            Math.Round(avg, 3), Math.Round(deviation, 4), window.Count, detail);
    }
}
