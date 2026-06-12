using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;
using Pronoia.Agent.FoundryIq;
using System.ClientModel;
using System.Text.Json;

namespace Pronoia.Agent.AzureFoundry;

public sealed class AzureFoundryReasoningAgent(
    IOptions<AgentOptions> options,
    FoundryIqGroundingService grounding) : IReasoningAgent
{
    private const string SystemPrompt =
        "You are a predictive maintenance AI for industrial equipment. " +
        "Your job is to detect developing faults before machines fail. " +
        "Focus on trends across multiple sensors — a single high reading is less concerning than a sustained drift. " +
        "Always check sensor history before drawing conclusions. " +
        "Be specific: name the sensor, describe the trend, and explain why it warrants attention. " +
        "You reason in two steps: " +
        "Step 1 — Diagnose: assess the sensor data, identify any fault, and call flag_for_review if warranted. " +
        "Step 2 — Prescribe: based on your diagnosis, determine the specific action a human operator should take and call recommend_action. " +
        "Consider the severity, the rate of drift, and the estimated time before failure when choosing urgency.";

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

        // Foundry IQ: retrieve cited maintenance procedures for this machine before
        // the LLM reasons. Null when unconfigured — the agent then runs ungrounded.
        var groundedContext = await BuildGroundedContextAsync(mcp, machineId, ct);
        var systemPrompt = groundedContext is null
            ? SystemPrompt
            : $"{SystemPrompt}\n\n{groundedContext}";

        var tools = mcpTools.Select(t =>
            ChatTool.CreateFunctionTool(
                t.Name,
                t.Description ?? "",
                BinaryData.FromString(t.JsonSchema.GetRawText()))
        ).ToList();

        var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(azureOpts.Endpoint) };
        var chatClient = new OpenAIClient(new ApiKeyCredential(azureOpts.ApiKey), clientOptions)
            .GetChatClient(azureOpts.DeploymentName);

        var chatOptions = new ChatCompletionOptions();
        foreach (var tool in tools)
            chatOptions.Tools.Add(tool);

        var messages = new List<ChatMessage>
        {
            ChatMessage.CreateSystemMessage(systemPrompt),
            ChatMessage.CreateUserMessage(
                $"Analyse machine '{machineId}'. " +
                "Step 1 — Diagnose: call list_machines, then get_current_readings, then get_sensor_history for any sensor showing Drift or Breach. " +
                "If a fault is developing, call flag_for_review with your full reasoning. " +
                "Step 2 — Prescribe: based on your diagnosis and predicted trajectory, call recommend_action with the specific action the operator should take and the appropriate urgency level. " +
                "Always call recommend_action as your final tool call before concluding.")
        };

        bool flagged = false;
        string severity = "Normal";
        string recommendedAction = "No action required — continue monitoring.";
        string urgency = "Monitor";

        while (true)
        {
            var response = await chatClient.CompleteChatAsync(messages, chatOptions, ct);
            var completion = response.Value;

            messages.Add(new AssistantChatMessage(completion));

            if (completion.FinishReason == ChatFinishReason.Stop)
            {
                var rawText = completion.Content.FirstOrDefault()?.Text ?? "";

                // Mistral-small sometimes emits tool calls as plain JSON text instead of
                // a proper ToolCalls finish reason. Detect, extract args, and suppress
                // the raw JSON from appearing as the diagnosis.
                if (rawText.TrimStart().StartsWith("[{") &&
                    rawText.Contains("\"name\"") &&
                    rawText.Contains("recommend_action"))
                {
                    TryExtractPlainTextToolCall(rawText, ref recommendedAction, ref urgency);
                    rawText = flagged
                        ? $"Fault detected on '{machineId}'. Sensor trends indicate a developing issue — see recommended action."
                        : "All sensors within normal range. No faults detected. No action required.";
                }

                return new DiagnosisResult(
                    machineId,
                    rawText,
                    ExtractTrajectory(rawText),
                    recommendedAction,
                    urgency,
                    flagged,
                    severity,
                    DateTimeOffset.UtcNow);
            }

            if (completion.FinishReason == ChatFinishReason.ToolCalls)
            {
                foreach (var toolCall in completion.ToolCalls)
                {
                    var argsJson = toolCall.FunctionArguments.ToString();
                    var args = JsonSerializer.Deserialize<Dictionary<string, object?>>(argsJson) ?? [];

                    if (toolCall.FunctionName == "flag_for_review" &&
                        args.TryGetValue("severity", out var sev))
                    {
                        flagged = true;
                        severity = sev?.ToString() ?? "Normal";
                    }

                    if (toolCall.FunctionName == "recommend_action")
                    {
                        if (args.TryGetValue("action", out var act))
                            recommendedAction = act?.ToString() ?? recommendedAction;
                        if (args.TryGetValue("urgency", out var urg))
                            urgency = urg?.ToString() ?? urgency;
                    }

                    var result = await mcp.CallToolAsync(toolCall.FunctionName, args, ct);
                    messages.Add(ChatMessage.CreateToolMessage(toolCall.Id, result));
                }
            }
        }
    }

    /// <summary>
    /// Builds the Foundry IQ grounded-context block: looks up the machine type and
    /// the sensors the change-detector triggered (via the already-open MCP session),
    /// then queries the knowledge index for matching procedures.
    /// </summary>
    private async Task<string?> BuildGroundedContextAsync(
        McpClientWrapper mcp, string machineId, CancellationToken ct)
    {
        if (!grounding.IsConfigured)
            return null;

        var machinesJson = await mcp.CallToolAsync(
            "list_machines", new Dictionary<string, object?>(), ct);
        var machineType = FindMachineType(machinesJson, machineId);
        if (machineType is null)
            return null;

        var readingsJson = await mcp.CallToolAsync(
            "get_current_readings", new Dictionary<string, object?> { ["machine_id"] = machineId }, ct);
        var triggeredSensors = ExtractTriggeredSensors(readingsJson);

        return await grounding.GetGroundedContextAsync(machineType, triggeredSensors, ct);
    }

    internal static string? FindMachineType(string listMachinesJson, string machineId)
    {
        using var doc = JsonDocument.Parse(listMachinesJson);
        foreach (var machine in doc.RootElement.EnumerateArray())
        {
            if (machine.TryGetProperty("machine_id", out var id) && id.GetString() == machineId)
                return machine.TryGetProperty("machine_type", out var type) ? type.GetString() : null;
        }
        return null;
    }

    internal static List<string> ExtractTriggeredSensors(string readingsJson)
    {
        var triggered = new List<string>();
        using var doc = JsonDocument.Parse(readingsJson);
        if (!doc.RootElement.TryGetProperty("sensors", out var sensors))
            return triggered;

        foreach (var sensor in sensors.EnumerateArray())
        {
            if (sensor.TryGetProperty("assessment", out var kind) && kind.GetString() != "Normal" &&
                sensor.TryGetProperty("sensor", out var name) && name.GetString() is { } sensorName)
            {
                triggered.Add(sensorName);
            }
        }
        return triggered;
    }

    internal static string ExtractTrajectory(string diagnosis)
    {
        // Split on lines first (markdown bullets), then ". " (not '.') so decimal
        // values like "3.5 mm/s" stay intact.
        var sentences = diagnosis
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(line => line.Split(". ", StringSplitOptions.RemoveEmptyEntries))
            .Select(s => s.Replace("**", "").Trim().TrimStart('-', '*', ' '))
            .Where(s => s.Length > 0)
            .ToArray();
        var trajectory = sentences.FirstOrDefault(s =>
            s.Contains("trajectory", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("will", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("continue", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("expect", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("heading", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("likely", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("estimated", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("trending", StringComparison.OrdinalIgnoreCase));

        return trajectory?.Trim() ?? sentences.LastOrDefault()?.Trim() ?? "No trajectory data.";
    }

    private static void TryExtractPlainTextToolCall(string json, ref string action, ref string urgency)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            foreach (var call in doc.RootElement.EnumerateArray())
            {
                if (!call.TryGetProperty("name", out var nameProp) ||
                    nameProp.GetString() != "recommend_action") continue;

                if (!call.TryGetProperty("arguments", out var argsProp)) continue;

                if (argsProp.TryGetProperty("action", out var act))
                    action = act.GetString() ?? action;
                if (argsProp.TryGetProperty("urgency", out var urg))
                    urgency = urg.GetString() ?? urgency;

                break;
            }
        }
        catch { /* malformed JSON — leave defaults */ }
    }
}
