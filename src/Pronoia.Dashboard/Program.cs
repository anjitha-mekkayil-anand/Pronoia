using Pronoia.Core.Configuration;
using Pronoia.Dashboard.Components;
using Pronoia.Data;
using Pronoia.Detection;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var dbPath = builder.Configuration["Dashboard:DatabasePath"] ?? "pronoia.db";
var fleetPath = builder.Configuration["Dashboard:FleetConfigPath"] ?? "fleet.json";

var fleetJson = await File.ReadAllTextAsync(fleetPath);
var fleet = JsonSerializer.Deserialize<FleetConfig>(fleetJson, new JsonSerializerOptions
{
    PropertyNameCaseInsensitive = true,
    Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
}) ?? throw new InvalidOperationException($"Could not parse fleet config at '{fleetPath}'.");

var store = new SqliteReadingStore($"Data Source={dbPath}");
await store.InitializeAsync();

builder.Services.AddSingleton<IReadingStore>(store);
builder.Services.AddSingleton<IReviewQueue>(store);
builder.Services.AddSingleton(fleet);
builder.Services.AddSingleton(new DetectionOptions());
builder.Services.AddSingleton<ChangeDetector>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
