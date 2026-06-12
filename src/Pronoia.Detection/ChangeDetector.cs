using Pronoia.Core.Configuration;
using Pronoia.Data;

namespace Pronoia.Detection;

/// <summary>
/// The cheap pre-filter. Pulls each sensor's recent history from the store and
/// asks the evaluator whether anything has breached or is drifting. In a later
/// phase, a non-Normal result is what wakes the (expensive) reasoning agent —
/// so this runs constantly and Claude runs rarely.
/// </summary>
public sealed class ChangeDetector
{
    private readonly IReadingStore _store;
    private readonly FleetConfig _fleet;
    private readonly DetectionOptions _options;

    public ChangeDetector(IReadingStore store, FleetConfig fleet, DetectionOptions options)
    {
        _store = store;
        _fleet = fleet;
        _options = options;
    }

    public async Task<MachineAssessment> AssessAsync(string machineId, CancellationToken ct = default)
    {
        var machine = _fleet.Machines.FirstOrDefault(
            m => string.Equals(m.MachineId, machineId, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"Unknown machine '{machineId}'.", nameof(machineId));

        var assessments = new List<SensorAssessment>(machine.Sensors.Count);
        foreach (var sensor in machine.Sensors)
        {
            var recent = await _store.GetRecentAsync(machineId, sensor.Type, _options.WindowSize, ct);
            var values = recent.Select(r => r.Value).ToArray();
            assessments.Add(SensorEvaluator.Evaluate(sensor, values, _options));
        }

        return new MachineAssessment(machineId, assessments);
    }

    public async Task<IReadOnlyList<MachineAssessment>> AssessAllAsync(CancellationToken ct = default)
    {
        var results = new List<MachineAssessment>(_fleet.Machines.Count);
        foreach (var machine in _fleet.Machines)
        {
            results.Add(await AssessAsync(machine.MachineId, ct));
        }
        return results;
    }
}
