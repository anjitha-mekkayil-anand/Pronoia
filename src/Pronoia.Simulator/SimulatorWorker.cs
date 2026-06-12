using Microsoft.Extensions.Options;
using Pronoia.Core;
using Pronoia.Core.Configuration;
using Pronoia.Data;

namespace Pronoia.Simulator;

/// <summary>
/// Turns the fleet config into a live stream of sensor readings and lands them in
/// SQLite. One tick emits one reading per sensor across the whole fleet. With a
/// scenario active (Phase 2b), the affected sensors drift out of baseline over time.
/// </summary>
public sealed class SimulatorWorker : BackgroundService
{
    private readonly ILogger<SimulatorWorker> _logger;
    private readonly IReadingStore _store;
    private readonly FleetConfig _fleet;
    private readonly SimulatorOptions _options;
    private readonly List<(string MachineId, SensorSignal Signal)> _signals = [];

    public SimulatorWorker(
        ILogger<SimulatorWorker> logger,
        IReadingStore store,
        FleetConfig fleet,
        IOptions<SimulatorOptions> options)
    {
        _logger = logger;
        _store = store;
        _fleet = fleet;
        _options = options.Value;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await _store.InitializeAsync(stoppingToken);

        var scenario = ResolveScenario();
        BuildSignals(scenario);

        if (_signals.Count == 0)
        {
            _logger.LogWarning("No sensors configured in fleet.json — nothing to simulate.");
            return;
        }

        _logger.LogInformation(
            "Pronoia simulator started — {MachineCount} machine(s), {SignalCount} sensor stream(s), every {Interval}s.",
            _fleet.Machines.Count, _signals.Count, _options.IntervalSeconds);

        if (scenario is not null)
        {
            _logger.LogInformation(
                "Scenario '{Scenario}' active — {EffectCount} sensor(s) will drift after {StartAfter} healthy readings. Profile: {Profile}",
                scenario.Name, scenario.Effects.Count, _options.ScenarioStartAfterReadings, scenario.Profile);
        }
        else
        {
            _logger.LogInformation("No scenario — healthy baseline only.");
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.IntervalSeconds));
        var tick = 0;

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var now = DateTimeOffset.UtcNow;

            foreach (var (machineId, signal) in _signals)
            {
                var value = Math.Round(signal.Next(tick), 3);
                var reading = new Reading(machineId, signal.Type, value, signal.Unit, now);
                await _store.SaveAsync(reading, stoppingToken);

                var flag = value < signal.Min ? " ⤓ below range"
                         : value > signal.Max ? " ⤒ above range"
                         : string.Empty;

                _logger.LogDebug("  {Machine} {Sensor,-11} {Value,8:F3} {Unit}{Flag}",
                    reading.MachineId, reading.SensorType, reading.Value, reading.Unit, flag);
            }

            var total = await _store.CountAsync(stoppingToken);
            _logger.LogInformation("tick {Time:HH:mm:ss} (#{Tick}) — +{Wrote} readings (total {Total})",
                now.LocalDateTime, tick, _signals.Count, total);

            tick++;
        }
    }

    private ScenarioConfig? ResolveScenario()
    {
        if (string.IsNullOrWhiteSpace(_options.ActiveScenario))
        {
            return null;
        }

        var scenario = _fleet.Scenarios.FirstOrDefault(
            s => string.Equals(s.Name, _options.ActiveScenario, StringComparison.OrdinalIgnoreCase));

        if (scenario is null)
        {
            _logger.LogWarning(
                "Scenario '{Scenario}' not found in fleet.json — running healthy baseline instead.",
                _options.ActiveScenario);
        }

        return scenario;
    }

    private void BuildSignals(ScenarioConfig? scenario)
    {
        foreach (var machine in _fleet.Machines)
        {
            foreach (var sensor in machine.Sensors)
            {
                ScenarioEffect? effect = null;
                if (scenario is not null &&
                    string.Equals(scenario.MachineId, machine.MachineId, StringComparison.OrdinalIgnoreCase))
                {
                    effect = scenario.Effects.FirstOrDefault(e => e.Type == sensor.Type);
                }

                _signals.Add((machine.MachineId,
                    new SensorSignal(sensor, effect, _options.ScenarioStartAfterReadings)));
            }
        }
    }
}
