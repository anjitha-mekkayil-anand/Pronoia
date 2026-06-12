using Pronoia.Agent.AzureFoundry;
using Pronoia.Agent.Claude;
using Pronoia.Agent.FoundryIq;

namespace Pronoia.Agent;

public sealed class AgentOptions
{
    public const string Section = "ReasoningAgent";

    public string Provider { get; set; } = "Claude";

    /// <summary>Path to the Pronoia.Mcp executable.</summary>
    public string McpServerPath { get; set; } = "";

    /// <summary>Working directory for the MCP server process (where fleet.json and pronoia.db live).</summary>
    public string McpWorkingDirectory { get; set; } = "";

    public ClaudeAgentOptions Claude { get; set; } = new();
    public AzureFoundryAgentOptions AzureFoundry { get; set; } = new();
    public FoundryIqOptions FoundryIq { get; set; } = new();
}
