using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pronoia.Core.Configuration;
using Pronoia.Data;
using Pronoia.Detection;
using Pronoia.Mcp;
using System.Text.Json;

// stdout is reserved for the MCP protocol — redirect all Console output to stderr.
Console.SetOut(Console.Error);

// Host.CreateApplicationBuilder loads appsettings.json + env vars automatically.
var builder = Host.CreateApplicationBuilder(args);

var dbPath = builder.Configuration["Mcp:DatabasePath"] ?? "pronoia.db";
var fleetPath = builder.Configuration["Mcp:FleetConfigPath"] ?? "fleet.json";

var store = new SqliteReadingStore($"Data Source={dbPath}");
await store.InitializeAsync();

var fleetJson = await File.ReadAllTextAsync(fleetPath);
var fleet = JsonSerializer.Deserialize<FleetConfig>(fleetJson, new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
}) ?? throw new InvalidOperationException($"Could not parse fleet config at '{fleetPath}'.");

builder.Logging.SetMinimumLevel(LogLevel.Warning);

builder.Services.AddSingleton<IReadingStore>(store);
builder.Services.AddSingleton<IReviewStore>(store);
builder.Services.AddSingleton(fleet);
builder.Services.AddSingleton(new DetectionOptions());
builder.Services.AddSingleton<ChangeDetector>();

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<PronoiaTools>();

var host = builder.Build();
await host.RunAsync();

await store.DisposeAsync();
