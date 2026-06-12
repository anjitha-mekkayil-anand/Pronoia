using Pronoia.Core;
using Pronoia.Core.Configuration;
using Pronoia.Data;
using Pronoia.Detection;

namespace Pronoia.Tests;

/// <summary>
/// End-to-end: real SqliteReadingStore (in-memory) seeded with readings, then the
/// detector reads them back through GetRecentAsync and assesses. Verifies the
/// store + detector wiring, not just the pure math.
/// </summary>
public class ChangeDetectorTests
{
    private static FleetConfig OnePumpFleet() => new()
    {
        Machines =
        [
            new MachineConfig
            {
                MachineId = "PUMP-01",
                MachineType = "Centrifugal Pump",
                Sensors =
                [
                    new SensorConfig
                    {
                        Type = SensorType.Vibration,
                        Unit = "mm/s",
                        Baseline = 2.1,
                        NormalRange = [1.0, 3.5]
                    }
                ]
            }
        ]
    };

    [Fact]
    public async Task Detector_flags_drift_from_real_store()
    {
        await using var store = new SqliteReadingStore("Data Source=:memory:");
        await store.InitializeAsync();

        // A climbing-but-in-range vibration ramp, avg ≈ 2.51 (~+19% from baseline).
        var start = DateTimeOffset.UtcNow.AddSeconds(-12);
        double[] ramp = [2.10, 2.20, 2.30, 2.40, 2.50, 2.55, 2.60, 2.65, 2.70, 2.70, 2.72, 2.68];
        for (var i = 0; i < ramp.Length; i++)
        {
            await store.SaveAsync(new Reading("PUMP-01", SensorType.Vibration, ramp[i], "mm/s", start.AddSeconds(i)));
        }

        var detector = new ChangeDetector(store, OnePumpFleet(), new DetectionOptions());
        var assessment = await detector.AssessAsync("PUMP-01");

        Assert.True(assessment.NeedsAttention);
        var vibration = Assert.Single(assessment.Sensors);
        Assert.Equal(TriggerKind.Drift, vibration.Kind);
        Assert.True(vibration.RecentAverage < 3.5); // caught before the breach
    }

    [Fact]
    public async Task Detector_reports_normal_for_healthy_store()
    {
        await using var store = new SqliteReadingStore("Data Source=:memory:");
        await store.InitializeAsync();

        var start = DateTimeOffset.UtcNow.AddSeconds(-8);
        double[] healthy = [2.10, 2.05, 2.12, 2.08, 2.15, 2.00, 2.10, 2.09];
        for (var i = 0; i < healthy.Length; i++)
        {
            await store.SaveAsync(new Reading("PUMP-01", SensorType.Vibration, healthy[i], "mm/s", start.AddSeconds(i)));
        }

        var detector = new ChangeDetector(store, OnePumpFleet(), new DetectionOptions());
        var assessment = await detector.AssessAsync("PUMP-01");

        Assert.False(assessment.NeedsAttention);
        Assert.Equal(TriggerKind.Normal, assessment.HighestSeverity);
    }
}
