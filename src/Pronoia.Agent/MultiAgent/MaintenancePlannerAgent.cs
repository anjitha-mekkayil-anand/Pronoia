using ModelContextProtocol.Client;
using OpenAI.Chat;

namespace Pronoia.Agent.MultiAgent;

public sealed record PlanOutcome(string Action, string Urgency);

/// <summary>
/// Hop 2 of the multi-agent pipeline. Receives the Diagnostician's findings plus
/// the Foundry IQ grounded procedures and prescribes the operator action.
/// Its tool surface is exactly one tool: recommend_action — it cannot re-diagnose,
/// and like every agent here, it cannot act on equipment.
/// </summary>
public sealed class MaintenancePlannerAgent
{
    private static readonly HashSet<string> AllowedTools = ["recommend_action"];

    private const string SystemPrompt =
        "You are the Maintenance Planner — the second agent in a two-agent predictive maintenance team. " +
        "The Diagnostician has already diagnosed the machine; your only job is prescription: " +
        "decide the specific maintenance action a human operator should take and the urgency level " +
        "(Immediate, Within24h, Within48h, or Monitor). " +
        "Consider the severity, the rate of drift, and the estimated time before failure. " +
        "Record your decision by calling recommend_action — always call it exactly once.";

    private const string GroundedInstruction =
        " Ground your prescription in the maintenance procedures provided below and cite the " +
        "source document name in your action text.";

    public async Task<PlanOutcome> PlanAsync(
        ChatClient chatClient,
        McpClientWrapper mcp,
        IList<McpClientTool> mcpTools,
        string machineId,
        DiagnosisOutcome diagnosis,
        string? groundedContext,
        CancellationToken ct)
    {
        var systemPrompt = groundedContext is null
            ? SystemPrompt
            : $"{SystemPrompt}{GroundedInstruction}\n\n{groundedContext}";

        var userMessage =
            $"Machine '{machineId}'. The Diagnostician has completed its assessment " +
            $"(severity: {diagnosis.Severity}).\n\n" +
            $"Diagnosis:\n{diagnosis.Diagnosis}\n\n" +
            "Determine the specific maintenance action the operator should take and the " +
            "appropriate urgency level, then call recommend_action.";

        var outcome = await FoundryChatLoop.RunAsync(
            chatClient, mcp, mcpTools, AllowedTools, systemPrompt, userMessage, ct);

        var recommendCall = outcome.ToolCalls.LastOrDefault(c => c.Name == "recommend_action");

        return new PlanOutcome(
            recommendCall?.Args.GetValueOrDefault("action") ?? "No action required — continue monitoring.",
            recommendCall?.Args.GetValueOrDefault("urgency") ?? "Monitor");
    }
}
