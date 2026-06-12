using Azure;
using Azure.Search.Documents.Indexes;
using Azure.Search.Documents.Indexes.Models;
using Microsoft.Extensions.Options;

namespace Pronoia.Agent.FoundryIq;

/// <summary>
/// One-time setup: creates (or updates) the Foundry IQ knowledge index and uploads
/// the maintenance documents from the knowledge base folder.
/// Invoked via <c>dotnet run --project src/Pronoia.Runner -- --seed-kb</c>.
/// </summary>
public sealed class FoundryIqIndexSeeder(IOptions<AgentOptions> options)
{
    private static readonly (string File, string Title, string MachineType, string FaultType, string Source)[] Documents =
    [
        ("centrifugal-pump-bearing.md", "Centrifugal Pump — Bearing Wear",
            "Centrifugal Pump", "bearing-wear", "Pump Maintenance Manual v2.3 §4.1"),
        ("centrifugal-pump-cooling.md", "Centrifugal Pump — Cooling Loss",
            "Centrifugal Pump", "cooling-loss", "Pump Maintenance Manual v2.3 §5.2"),
        ("vibration-analysis-guide.md", "Vibration Analysis Guide — All Machine Types",
            "All", "vibration-drift", "Vibration Analysis Field Guide rev. 7"),
        ("temperature-guide.md", "Temperature Fault Patterns — All Machine Types",
            "All", "thermal-fault", "Thermal Operating Limits Handbook rev. 3"),
        ("motor-electrical-guide.md", "Electric Motor — Electrical Fault Patterns",
            "Electric Motor", "insulation-fault", "Motor Electrical Maintenance Guide v1.8"),
        ("compressor-guide.md", "Air Compressor — Compression and Seal Fault Patterns",
            "Air Compressor", "seal-wear", "Compressor Service Manual v3.0 §2.4")
    ];

    public async Task<string> SeedAsync(CancellationToken ct = default)
    {
        var opts = options.Value.FoundryIq;

        if (string.IsNullOrEmpty(opts.SearchEndpoint) || string.IsNullOrEmpty(opts.ApiKey))
            throw new InvalidOperationException(
                "FoundryIq:SearchEndpoint / ApiKey not set. Set via user secrets: " +
                "dotnet user-secrets set \"ReasoningAgent:FoundryIq:SearchEndpoint\" \"<endpoint>\" --project src/Pronoia.Runner");

        if (string.IsNullOrEmpty(opts.KnowledgeBasePath) || !Directory.Exists(opts.KnowledgeBasePath))
            throw new InvalidOperationException(
                $"FoundryIq:KnowledgeBasePath '{opts.KnowledgeBasePath}' not found. " +
                "Point it at the maintenance-kb folder in appsettings.json.");

        var indexClient = new SearchIndexClient(
            new Uri(opts.SearchEndpoint), new AzureKeyCredential(opts.ApiKey));

        var index = new SearchIndex(opts.IndexName)
        {
            Fields = new FieldBuilder().Build(typeof(KnowledgeDocument))
        };
        await indexClient.CreateOrUpdateIndexAsync(index, cancellationToken: ct);

        var docs = Documents.Select(d => new KnowledgeDocument
        {
            Id = Path.GetFileNameWithoutExtension(d.File),
            Title = d.Title,
            Content = File.ReadAllText(Path.Combine(opts.KnowledgeBasePath, d.File)),
            MachineType = d.MachineType,
            FaultType = d.FaultType,
            Source = d.Source
        }).ToList();

        var searchClient = indexClient.GetSearchClient(opts.IndexName);
        await searchClient.UploadDocumentsAsync(docs, cancellationToken: ct);

        return $"Index '{opts.IndexName}' created/updated — {docs.Count} documents uploaded.";
    }
}
