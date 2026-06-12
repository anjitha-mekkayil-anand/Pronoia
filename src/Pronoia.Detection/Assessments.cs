using Pronoia.Core;

namespace Pronoia.Detection;

/// <summary>The detector's read on one sensor, over its recent window.</summary>
public sealed record SensorAssessment(
    SensorType SensorType,
    TriggerKind Kind,
    double Baseline,
    double RecentAverage,
    double DeviationPercent,
    int SampleCount,
    string Detail);

/// <summary>The detector's read on a whole machine — one assessment per sensor.</summary>
public sealed record MachineAssessment(
    string MachineId,
    IReadOnlyList<SensorAssessment> Sensors)
{
    public TriggerKind HighestSeverity =>
        Sensors.Count == 0 ? TriggerKind.Normal : Sensors.Max(s => s.Kind);

    public bool NeedsAttention => HighestSeverity != TriggerKind.Normal;

    public IEnumerable<SensorAssessment> Triggered =>
        Sensors.Where(s => s.Kind != TriggerKind.Normal);
}
