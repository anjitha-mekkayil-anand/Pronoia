using System.Text.Json.Serialization;
using Azure.Search.Documents.Indexes;

namespace Pronoia.Agent.FoundryIq;

/// <summary>
/// One maintenance knowledge document in the Azure AI Search index.
/// Field attributes drive index creation via <c>FieldBuilder</c>.
/// </summary>
public sealed class KnowledgeDocument
{
    [SimpleField(IsKey = true)]
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [SearchableField]
    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    [SearchableField]
    [JsonPropertyName("content")]
    public string Content { get; set; } = "";

    [SearchableField(IsFilterable = true)]
    [JsonPropertyName("machine_type")]
    public string MachineType { get; set; } = "";

    [SearchableField(IsFilterable = true)]
    [JsonPropertyName("fault_type")]
    public string FaultType { get; set; } = "";

    [SimpleField]
    [JsonPropertyName("source")]
    public string Source { get; set; } = "";
}
