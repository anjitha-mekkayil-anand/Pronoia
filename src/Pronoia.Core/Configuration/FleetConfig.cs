namespace Pronoia.Core.Configuration;

/// <summary>
/// The whole fleet, loaded from fleet.json at startup. Config-driven by design:
/// adding a machine or sensor is a config edit, not a code change. Mirrors the
/// 2015 RTDC model (sensor count / name / type / threshold per sensor).
/// </summary>
public sealed class FleetConfig
{
    public List<MachineConfig> Machines { get; set; } = [];
    public List<ScenarioConfig> Scenarios { get; set; } = [];
}

public sealed class MachineConfig
{
    public string MachineId { get; set; } = "";
    public string MachineType { get; set; } = "";
    public List<SensorConfig> Sensors { get; set; } = [];
}

public sealed class SensorConfig
{
    public SensorType Type { get; set; }
    public string Unit { get; set; } = "";
    public double Baseline { get; set; }

    /// <summary>[min, max] — the band a healthy reading sits within.</summary>
    public double[] NormalRange { get; set; } = [];

    public double Min => NormalRange.Length == 2 ? NormalRange[0] : double.MinValue;
    public double Max => NormalRange.Length == 2 ? NormalRange[1] : double.MaxValue;
}

/// <summary>
/// A named fault profile. The <see cref="Profile"/> string is the human-readable
/// *symptom* — written for the agent (a later phase) to interpret, deliberately
/// not a diagnosis. The <see cref="Effects"/> list is the structured version the
/// simulator actually applies, so the sim never has to parse prose.
/// </summary>
public sealed class ScenarioConfig
{
    public string Name { get; set; } = "";
    public string MachineId { get; set; } = "";
    public string Profile { get; set; } = "";
    public List<ScenarioEffect> Effects { get; set; } = [];
}

/// <summary>
/// One sensor's drift under a scenario: a linear ramp from baseline to
/// baseline × (1 + <see cref="ChangePercent"/>) over <see cref="OverReadings"/>
/// readings, then held. A sensor with no effect entry stays healthy.
/// </summary>
public sealed class ScenarioEffect
{
    public SensorType Type { get; set; }

    /// <summary>Total relative change at the end of the ramp. 0.60 = +60%.</summary>
    public double ChangePercent { get; set; }

    /// <summary>How many readings the ramp takes to reach full change.</summary>
    public int OverReadings { get; set; }

    /// <summary>
    /// Multiplier on the baseline at a given tick. 1.0 until the drift starts,
    /// then ramps linearly, then holds at (1 + ChangePercent).
    /// </summary>
    public double FactorAt(int tickIndex, int startAfterReadings)
    {
        if (tickIndex < startAfterReadings)
        {
            return 1.0;
        }

        var elapsed = tickIndex - startAfterReadings;
        var progress = OverReadings <= 0 ? 1.0 : Math.Min(1.0, (double)elapsed / OverReadings);
        return 1.0 + (ChangePercent * progress);
    }
}
