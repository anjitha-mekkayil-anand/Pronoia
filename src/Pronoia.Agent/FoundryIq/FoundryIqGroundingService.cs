using System.Text;
using Azure;
using Azure.Search.Documents;
using Microsoft.Extensions.Options;

namespace Pronoia.Agent.FoundryIq;

/// <summary>
/// The Foundry IQ knowledge retrieval layer. Before the LLM reasons, queries the
/// Azure AI Search maintenance knowledge base for procedures relevant to the
/// machine type and the sensors the change-detector flagged, and returns a cited
/// context block for the system prompt. Grounded recommendations cite verified
/// procedures instead of relying on pure LLM inference.
/// </summary>
public sealed class FoundryIqGroundingService(IOptions<AgentOptions> options)
{
    public bool IsConfigured =>
        !string.IsNullOrEmpty(options.Value.FoundryIq.SearchEndpoint) &&
        !string.IsNullOrEmpty(options.Value.FoundryIq.ApiKey);

    /// <summary>One-line status for startup output — grounding should be visible, never silent.</summary>
    public string StatusLine => IsConfigured
        ? $"[Foundry IQ] grounded: index '{options.Value.FoundryIq.IndexName}'"
        : "[Foundry IQ] ungrounded — Search endpoint not configured (agents run without citations)";

    /// <summary>
    /// Returns a cited grounded-knowledge block, or null when grounding is
    /// unconfigured, unreachable, or the index has no relevant documents.
    /// Fail-open by design: a dead retrieval layer never kills an analysis.
    /// </summary>
    public async Task<string?> GetGroundedContextAsync(
        string machineType,
        IReadOnlyCollection<string> triggeredSensors,
        CancellationToken ct = default)
    {
        if (!IsConfigured)
            return null;

        var opts = options.Value.FoundryIq;

        try
        {
            var client = new SearchClient(
                new Uri(opts.SearchEndpoint), opts.IndexName, new AzureKeyCredential(opts.ApiKey));

            var query = triggeredSensors.Count > 0
                ? $"{machineType} {string.Join(' ', triggeredSensors)} fault maintenance"
                : $"{machineType} maintenance";

            var response = await client.SearchAsync<KnowledgeDocument>(
                query, new SearchOptions { Size = 3 }, ct);

            var sb = new StringBuilder();
            await foreach (var result in response.Value.GetResultsAsync())
            {
                var doc = result.Document;
                sb.AppendLine($"--- {doc.Title} (Source: {doc.Source}) ---");
                sb.AppendLine(doc.Content.Trim());
                sb.AppendLine();
            }

            if (sb.Length == 0)
                return null;

            return
                "[GROUNDED KNOWLEDGE — Source: Foundry IQ / Azure AI Search]\n" +
                "The following maintenance procedures were retrieved from the verified knowledge base. " +
                "Base your diagnosis and recommended action on these procedures, and cite the source " +
                "document name in your reasoning.\n\n" +
                sb.ToString().TrimEnd() +
                "\n[/GROUNDED KNOWLEDGE]";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Console.Error.WriteLine(
                $"[Foundry IQ] WARNING: retrieval failed — continuing ungrounded. {ex.GetType().Name}: {ex.Message}");
            return null;
        }
    }
}
