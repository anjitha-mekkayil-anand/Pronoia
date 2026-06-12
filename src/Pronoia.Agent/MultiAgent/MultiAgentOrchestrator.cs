using Microsoft.Extensions.Options;
using OpenAI;
using Pronoia.Agent.AzureFoundry;
using Pronoia.Agent.FoundryIq;
using System.ClientModel;

namespace Pronoia.Agent.MultiAgent;

/// <summary>
/// Runs the two-agent pipeline: Diagnostician (Hop 1 — what is wrong) then
/// Maintenance Planner (Hop 2 — what the operator should do), sharing one MCP
/// session and one Foundry IQ grounded-context retrieval. The Planner only
/// engages when the Diagnostician flagged something.
/// Selected via "Provider": "AzureFoundryMultiAgent" — reverting to the
/// single-agent pipeline is a config flip.
/// </summary>
public sealed class MultiAgentOrchestrator(
    IOptions<AgentOptions> options,
    FoundryIqGroundingService grounding) : IReasoningAgent
{
    public async Task<DiagnosisResult> AnalyseMachineAsync(string machineId, CancellationToken ct = default)
    {
        var opts = options.Value;
        var azureOpts = opts.AzureFoundry;

        if (string.IsNullOrEmpty(azureOpts.ApiKey))
            throw new InvalidOperationException(
                "AzureFoundry:ApiKey is empty. Set via user secrets: " +
                "dotnet user-secrets set \"ReasoningAgent:AzureFoundry:ApiKey\" \"<key>\" --project src/Pronoia.Runner");

        if (string.IsNullOrEmpty(azureOpts.Endpoint))
            throw new InvalidOperationException("AzureFoundry:Endpoint is empty.");

        await using var mcp = await McpClientWrapper.CreateAsync(
            opts.McpServerPath, opts.McpWorkingDirectory, ct);

        var mcpTools = await mcp.ListToolsAsync(ct);

        var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(azureOpts.Endpoint) };
        var chatClient = new OpenAIClient(new ApiKeyCredential(azureOpts.ApiKey), clientOptions)
            .GetChatClient(azureOpts.DeploymentName);

        // One Foundry IQ retrieval serves both agents: symptom signatures aid the
        // Diagnostician, procedures and urgency guides aid the Planner.
        var groundedContext = await BuildGroundedContextAsync(mcp, machineId, ct);

        Narrate.Line("[Diagnostician]", $"Hop 1 — diagnosing '{machineId}'...");
        var diagnosis = await new DiagnosticianAgent().DiagnoseAsync(
            chatClient, mcp, mcpTools, machineId, groundedContext, ct);
        Narrate.Line("[Diagnostician]", $"verdict: severity={diagnosis.Severity}, flagged={diagnosis.Flagged}",
            ConsoleColor.Cyan, Narrate.SeverityColor(diagnosis.Severity));

        var action = "No action required — continue monitoring.";
        var urgency = "Monitor";

        if (diagnosis.Flagged)
        {
            Narrate.Line("[Planner]", "Hop 2 — prescribing from diagnosis + grounded procedures...");
            var plan = await new MaintenancePlannerAgent().PlanAsync(
                chatClient, mcp, mcpTools, machineId, diagnosis, groundedContext, ct);
            action = plan.Action;
            urgency = plan.Urgency;
            Narrate.Line("[Planner]", $"prescription recorded: urgency={plan.Urgency}", ConsoleColor.Cyan, ConsoleColor.DarkYellow);
        }
        else
        {
            Narrate.Line("[Planner]", "skipped — nothing flagged, machine healthy.", ConsoleColor.Cyan, ConsoleColor.DarkGray);
        }
        Console.WriteLine();

        return new DiagnosisResult(
            machineId,
            diagnosis.Diagnosis,
            AzureFoundryReasoningAgent.ExtractTrajectory(diagnosis.Diagnosis),
            action,
            urgency,
            diagnosis.Flagged,
            diagnosis.Severity,
            DateTimeOffset.UtcNow);
    }

    private async Task<string?> BuildGroundedContextAsync(
        McpClientWrapper mcp, string machineId, CancellationToken ct)
    {
        if (!grounding.IsConfigured)
            return null;

        var machinesJson = await mcp.CallToolAsync(
            "list_machines", new Dictionary<string, object?>(), ct);
        var machineType = AzureFoundryReasoningAgent.FindMachineType(machinesJson, machineId);
        if (machineType is null)
            return null;

        var readingsJson = await mcp.CallToolAsync(
            "get_current_readings", new Dictionary<string, object?> { ["machine_id"] = machineId }, ct);
        var triggeredSensors = AzureFoundryReasoningAgent.ExtractTriggeredSensors(readingsJson);

        return await grounding.GetGroundedContextAsync(machineType, triggeredSensors, ct);
    }
}
