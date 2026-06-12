using ModelContextProtocol.Client;
using OpenAI.Chat;

namespace Pronoia.Agent.MultiAgent;

public sealed record DiagnosisOutcome(string Diagnosis, bool Flagged, string Severity);

/// <summary>
/// Hop 1 of the multi-agent pipeline. Reads sensor data, identifies developing
/// faults, and flags them for review. Its tool surface is read-heavy:
/// it can observe and flag — it cannot prescribe.
/// </summary>
public sealed class DiagnosticianAgent
{
    private static readonly HashSet<string> AllowedTools =
        ["list_machines", "get_current_readings", "get_sensor_history", "flag_for_review"];

    private const string SystemPrompt =
        "You are the Diagnostician — the first agent in a two-agent predictive maintenance team " +
        "for industrial equipment. Your only job is diagnosis: detect developing faults from " +
        "sensor trends before machines fail. " +
        "Focus on trends across multiple sensors — a single high reading is less concerning than a sustained drift. " +
        "Always check sensor history before drawing conclusions. " +
        "Be specific: name the sensor, describe the trend, quantify the deviation from baseline, " +
        "and state the predicted trajectory (estimated time to breach at the current rate). " +
        "If a fault is developing, call flag_for_review with your full reasoning and severity. " +
        "Do NOT prescribe maintenance actions — that is the Maintenance Planner's job. " +
        "Conclude with a clear summary of your diagnosis and the predicted trajectory.";

    public async Task<DiagnosisOutcome> DiagnoseAsync(
        ChatClient chatClient,
        McpClientWrapper mcp,
        IList<McpClientTool> mcpTools,
        string machineId,
        string? groundedContext,
        CancellationToken ct)
    {
        var systemPrompt = groundedContext is null
            ? SystemPrompt
            : $"{SystemPrompt}\n\n{groundedContext}";

        var userMessage =
            $"Diagnose machine '{machineId}'. " +
            "Call list_machines, then get_current_readings, then get_sensor_history for any sensor " +
            "showing Drift or Breach. If a fault is developing, call flag_for_review with your full " +
            "reasoning. Conclude with your diagnosis summary and predicted trajectory.";

        var outcome = await FoundryChatLoop.RunAsync(
            chatClient, mcp, mcpTools, AllowedTools, systemPrompt, userMessage, ct);

        var flagCall = outcome.ToolCalls.LastOrDefault(c => c.Name == "flag_for_review");
        var flagged = flagCall is not null;
        var severity = flagCall?.Args.GetValueOrDefault("severity") ?? "Normal";

        // If the model's final text was a raw tool-call payload (Mistral quirk),
        // fall back to the flag reasoning — it is the diagnosis.
        var diagnosis = outcome.FinalTextWasToolJson || string.IsNullOrWhiteSpace(outcome.FinalText)
            ? flagCall?.Args.GetValueOrDefault("reason")
              ?? "All sensors within normal range. No faults detected."
            : outcome.FinalText;

        return new DiagnosisOutcome(diagnosis, flagged, severity);
    }
}
