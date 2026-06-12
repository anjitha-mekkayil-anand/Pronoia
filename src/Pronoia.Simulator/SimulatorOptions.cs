namespace Pronoia.Simulator;

/// <summary>Bound from the "Simulator" section of appsettings.json.</summary>
public sealed class SimulatorOptions
{
    /// <summary>How often each sensor emits a reading.</summary>
    public double IntervalSeconds { get; set; } = 1.0;

    /// <summary>SQLite file, resolved relative to the app base directory.</summary>
    public string DatabasePath { get; set; } = "pronoia.db";

    /// <summary>Fleet definition, resolved relative to the app base directory.</summary>
    public string FleetConfigPath { get; set; } = "fleet.json";

    /// <summary>
    /// Name of the scenario to inject (matches a scenario in fleet.json). Empty =
    /// healthy baseline only. Override on the CLI with <c>--scenario bearing-wear</c>.
    /// </summary>
    public string ActiveScenario { get; set; } = "";

    /// <summary>Healthy readings to emit before the scenario drift begins.</summary>
    public int ScenarioStartAfterReadings { get; set; } = 10;
}
