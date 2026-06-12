namespace Pronoia.Agent.FoundryIq;

/// <summary>
/// Foundry IQ knowledge retrieval settings (Azure AI Search). Blank endpoint or
/// key means grounding is skipped — the agent runs ungrounded, nothing fails.
/// </summary>
public sealed class FoundryIqOptions
{
    public string SearchEndpoint { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string IndexName { get; set; } = "pronoia-maintenance-kb";

    /// <summary>Folder containing the maintenance knowledge documents to seed.</summary>
    public string KnowledgeBasePath { get; set; } = "";
}
