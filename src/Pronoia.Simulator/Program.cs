using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Pronoia.Core.Configuration;
using Pronoia.Data;
using Pronoia.Simulator;

var builder = Host.CreateApplicationBuilder(args);

// Friendly CLI switches, e.g. `dotnet run -- --scenario bearing-wear`.
builder.Configuration.AddCommandLine(args, new Dictionary<string, string>
{
    ["--scenario"]    = "Simulator:ActiveScenario",
    ["--interval"]    = "Simulator:IntervalSeconds",
    ["--start-after"] = "Simulator:ScenarioStartAfterReadings",
    ["--db"]          = "Simulator:DatabasePath"
});

builder.Services.Configure<SimulatorOptions>(builder.Configuration.GetSection("Simulator"));

// Fleet config — loaded once from fleet.json, resolved next to the binary.
builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<IOptions<SimulatorOptions>>().Value;
    var path = Path.Combine(AppContext.BaseDirectory, options.FleetConfigPath);

    if (!File.Exists(path))
    {
        throw new FileNotFoundException(
            $"Fleet config not found at '{path}'. Check Simulator:FleetConfigPath.");
    }

    var jsonOptions = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    return JsonSerializer.Deserialize<FleetConfig>(File.ReadAllText(path), jsonOptions)
        ?? throw new InvalidOperationException("fleet.json deserialised to null.");
});

// Reading store — single SQLite file next to the binary.
builder.Services.AddSingleton<IReadingStore>(sp =>
{
    var options = sp.GetRequiredService<IOptions<SimulatorOptions>>().Value;
    var dbPath = Path.IsPathRooted(options.DatabasePath)
        ? options.DatabasePath
        : Path.Combine(AppContext.BaseDirectory, options.DatabasePath);
    return new SqliteReadingStore($"Data Source={dbPath}");
});

builder.Services.AddHostedService<SimulatorWorker>();

builder.Build().Run();
