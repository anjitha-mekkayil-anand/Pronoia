using Anthropic.SDK;
using Anthropic.SDK.Common;
using Anthropic.SDK.Messaging;
using Microsoft.Extensions.Options;
using System.Text.Json;
using System.Text.Json.Nodes;
using CommonTool = Anthropic.SDK.Common.Tool;

namespace Pronoia.Agent.Claude;

public sealed class ClaudeReasoningAgent(IOptions<AgentOptions> options) : IReasoningAgent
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
        var claudeOpts = opts.Claude;

        await using var mcp = await McpClientWrapper.CreateAsync(
            opts.McpServerPath, opts.McpWorkingDirectory, ct);

        var mcpTools = await mcp.ListToolsAsync(ct);

        var tools = mcpTools.Select(t =>
            new CommonTool(new Function(
                t.Name,
                t.Description ?? "",
                JsonNode.Parse(t.JsonSchema.GetRawText()) ?? new JsonObject()))
        ).ToList();

        var anthropic = new AnthropicClient(claudeOpts.ApiKey);

        var messages = new List<Message>
        {
            new()
            {
                Role = RoleType.User,
                Content = [new TextContent { Text =
                    $"Analyse machine '{machineId}'. " +
                    "Step 1 — Diagnose: call list_machines, then get_current_readings, then get_sensor_history for any sensor showing Drift or Breach. " +
                    "If a fault is developing, call flag_for_review with your full reasoning. " +
                    "Step 2 — Prescribe: based on your diagnosis and predicted trajectory, call recommend_action with the specific action the operator should take and the appropriate urgency level. " +
                    "Always call recommend_action as your final tool call before concluding." }]
            }
        };

        bool flagged = false;
        string severity = "Normal";
        string recommendedAction = "No action required — continue monitoring.";
        string urgency = "Monitor";

        while (true)
        {
            var response = await anthropic.Messages.GetClaudeMessageAsync(new MessageParameters
            {
                Model = claudeOpts.Model,
                MaxTokens = claudeOpts.MaxTokens,
                System = [new SystemMessage(SystemPrompt)],
                Messages = messages,
                Tools = tools
            }, ct);

            messages.Add(new Message { Role = RoleType.Assistant, Content = response.Content });

            if (response.StopReason == "end_turn")
            {
                var diagnosis = response.Content
                    .OfType<TextContent>()
                    .Select(t => t.Text)
                    .FirstOrDefault() ?? "";

                return new DiagnosisResult(
                    machineId,
                    diagnosis,
                    ExtractTrajectory(diagnosis),
                    recommendedAction,
                    urgency,
                    flagged,
                    severity,
                    DateTimeOffset.UtcNow);
            }

            if (response.StopReason == "tool_use")
            {
                var toolResults = new List<ToolResultContent>();

                foreach (var toolUse in response.Content.OfType<ToolUseContent>())
                {
                    var args = JsonSerializer.Deserialize<Dictionary<string, object?>>(
                        toolUse.Input?.ToJsonString() ?? "{}") ?? [];

                    if (toolUse.Name == "flag_for_review" &&
                        args.TryGetValue("severity", out var sev))
                    {
                        flagged = true;
                        severity = sev?.ToString() ?? "Normal";
                    }

                    if (toolUse.Name == "recommend_action")
                    {
                        if (args.TryGetValue("action", out var act))
                            recommendedAction = act?.ToString() ?? recommendedAction;
                        if (args.TryGetValue("urgency", out var urg))
                            urgency = urg?.ToString() ?? urgency;
                    }

                    var result = await mcp.CallToolAsync(toolUse.Name, args, ct);
                    toolResults.Add(new ToolResultContent
                    {
                        ToolUseId = toolUse.Id,
                        Content = [new TextContent { Text = result }]
                    });
                }

                messages.Add(new Message
                {
                    Role = RoleType.User,
                    Content = toolResults.Cast<ContentBase>().ToList()
                });
            }
        }
    }

    private static string ExtractTrajectory(string diagnosis)
    {
        // Look for sentences containing trajectory keywords
        var sentences = diagnosis.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var trajectory = sentences.FirstOrDefault(s =>
            s.Contains("trajectory", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("will", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("continue", StringComparison.OrdinalIgnoreCase) ||
            s.Contains("expect", StringComparison.OrdinalIgnoreCase));

        return trajectory?.Trim() ?? "Insufficient data to predict trajectory.";
    }
}
