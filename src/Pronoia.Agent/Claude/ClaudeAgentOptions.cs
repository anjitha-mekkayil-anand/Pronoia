namespace Pronoia.Agent.Claude;

public sealed class ClaudeAgentOptions
{
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "claude-sonnet-4-6";
    public int MaxTokens { get; set; } = 4096;
}
