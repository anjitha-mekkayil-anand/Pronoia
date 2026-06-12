using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using ModelContextProtocol.Server;
using Pronoia.Core;
using Pronoia.Core.Configuration;
using Pronoia.Data;
using Pronoia.Detection;

namespace Pronoia.Mcp;

/// <summary>
/// The four MCP tools the reasoning agent can call. Deliberately minimal:
/// three reads and one write. The absence of shutdown/acknowledge/set-threshold
/// tools is the guardrail — the agent can observe and flag, nothing more.
/// </summary>
[McpServerToolType]
public sealed class PronoiaTools(
    IReadingStore store,
    IReviewStore reviews,
    FleetConfig fleet,
    ChangeDetector detector)
{
    private static readonly JsonSerializerOptions _json = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [McpServerTool(Name = "list_machines")]
    [Description("Lists all machines in the fleet with their sensor types, units, baselines, and normal operating ranges.")]
    public string ListMachines()
    {
        var result = fleet.Machines.Select(m => new
        {
            machine_id = m.MachineId,
            machine_type = m.MachineType,
            sensors = m.Sensors.Select(s => new
            {
                type = s.Type.ToString(),
                unit = s.Unit,
                baseline = s.Baseline,
                normal_min = s.Min,
                normal_max = s.Max
            })
        });
        return JsonSerializer.Serialize(result, _json);
    }

    [McpServerTool(Name = "get_current_readings")]
    [Description("Returns the latest reading for each sensor on a machine plus the change-detector verdict (Normal / Drift / Breach). Call this first when assessing a machine.")]
    public async Task<string> GetCurrentReadingsAsync(
        [Description("Machine ID, e.g. 'PUMP-01'")] string machine_id)
    {
        var assessment = await detector.AssessAsync(machine_id);

        var sensors = new List<object>();
        foreach (var s in assessment.Sensors)
        {
            var recent = await store.GetRecentAsync(machine_id, s.SensorType, 1);
            var latest = recent.FirstOrDefault();
            sensors.Add(new
            {
                sensor = s.SensorType.ToString(),
                unit = latest?.Unit ?? "",
                latest_value = latest?.Value,
                latest_timestamp = latest?.Timestamp.ToString("O"),
                assessment = s.Kind.ToString(),
                baseline = s.Baseline,
                recent_average = Math.Round(s.RecentAverage, 3),
                deviation_percent = Math.Round(s.DeviationPercent, 1),
                detail = s.Detail
            });
        }

        return JsonSerializer.Serialize(new
        {
            machine_id,
            highest_severity = assessment.HighestSeverity.ToString(),
            needs_attention = assessment.NeedsAttention,
            sensors
        }, _json);
    }

    [McpServerTool(Name = "get_sensor_history")]
    [Description("Returns recent readings for one sensor on a machine, newest first. Use this to examine the trend before flagging for review.")]
    public async Task<string> GetSensorHistoryAsync(
        [Description("Machine ID, e.g. 'PUMP-01'")] string machine_id,
        [Description("Sensor type: Temperature, Vibration, or Current")] string sensor_type,
        [Description("Number of readings to return (1–100, default 20)")] int limit = 20)
    {
        if (!Enum.TryParse<SensorType>(sensor_type, ignoreCase: true, out var parsed))
            return JsonSerializer.Serialize(
                new { error = $"Unknown sensor type '{sensor_type}'. Valid values: Temperature, Vibration, Current" },
                _json);

        limit = Math.Clamp(limit, 1, 100);
        var readings = await store.GetRecentAsync(machine_id, parsed, limit);

        var result = readings.Select(r => new
        {
            value = r.Value,
            unit = r.Unit,
            timestamp = r.Timestamp.ToString("O")
        });
        return JsonSerializer.Serialize(result, _json);
    }

    [McpServerTool(Name = "flag_for_review")]
    [Description("Flags a machine for human inspection. Use when sensor trends indicate a developing fault. Include your full reasoning and the specific readings that triggered concern.")]
    public async Task<string> FlagForReviewAsync(
        [Description("Machine ID to flag")] string machine_id,
        [Description("Full reasoning: which sensors triggered, the trend observed, and why human review is warranted")] string reason,
        [Description("Severity of the finding: Normal, Drift, or Breach")] string severity)
    {
        await reviews.FlagForReviewAsync(machine_id, reason, severity);
        return $"Flagged '{machine_id}' for review (severity: {severity}). Entry written to review queue.";
    }

    [McpServerTool(Name = "recommend_action")]
    [Description("Records the specific maintenance action a human operator should take. Call this after flag_for_review — this is your second reasoning step: given the diagnosis, what should happen next?")]
    public async Task<string> RecommendActionAsync(
        [Description("Machine ID")] string machine_id,
        [Description("The specific action the operator should take, e.g. 'Schedule bearing inspection — vibration trending toward breach within 48 hours at current rate'")] string action,
        [Description("Urgency level: Immediate, Within24h, Within48h, or Monitor")] string urgency)
    {
        await reviews.RecordRecommendedActionAsync(machine_id, action, urgency);
        return $"Action recorded for '{machine_id}' (urgency: {urgency}): {action}";
    }
}
