using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Pronoia.Agent;
using Pronoia.Agent.FoundryIq;
using System.Text.Json;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});
// Explicit: user secrets load regardless of environment — keys never live in appsettings.
builder.Configuration.AddUserSecrets<Program>();
builder.Services.AddReasoningAgent(builder.Configuration);

var host = builder.Build();

var grounding = host.Services.GetRequiredService<FoundryIqGroundingService>();
Console.ForegroundColor = grounding.IsConfigured ? ConsoleColor.Green : ConsoleColor.Yellow;
Console.WriteLine(grounding.StatusLine);
Console.ResetColor();
Console.WriteLine();

if (args.Contains("--seed-kb"))
{
    Console.WriteLine("Seeding Foundry IQ knowledge base...");
    var seeder = host.Services.GetRequiredService<FoundryIqIndexSeeder>();
    Console.WriteLine(await seeder.SeedAsync());
    return;
}

var agent = host.Services.GetRequiredService<IReasoningAgent>();

// --all: analyse every machine in the fleet; otherwise the single machine given.
string[] machineIds;
if (args.Contains("--all"))
{
    var opts = host.Services.GetRequiredService<IOptions<AgentOptions>>().Value;
    var fleetPath = Path.Combine(opts.McpWorkingDirectory, "fleet.json");
    using var fleet = JsonDocument.Parse(await File.ReadAllTextAsync(fleetPath));
    machineIds = fleet.RootElement.GetProperty("machines").EnumerateArray()
        .Select(m => m.GetProperty("machineId").GetString()!)
        .ToArray();
}
else
{
    machineIds = [args.FirstOrDefault(a => !a.StartsWith("--")) ?? "PUMP-01"];
}

foreach (var machineId in machineIds)
{
    Console.WriteLine($"Analysing machine '{machineId}'...");
    Console.WriteLine();

    var result = await agent.AnalyseMachineAsync(machineId);

    Console.WriteLine($"Machine:              {result.MachineId}");
    Console.Write("Severity:             ");
    Console.ForegroundColor = Pronoia.Agent.MultiAgent.Narrate.SeverityColor(result.Severity);
    Console.WriteLine(result.Severity);
    Console.ResetColor();
    Console.WriteLine($"Flagged:              {result.FlaggedForReview}");
    Console.WriteLine($"Timestamp:            {result.Timestamp:O}");
    Console.WriteLine();
    Console.WriteLine("--- Step 1: Diagnosis ---");
    Console.WriteLine(result.Diagnosis);
    Console.WriteLine();
    Console.WriteLine("Predicted Trajectory:");
    Console.WriteLine(result.PredictedTrajectory);
    Console.WriteLine();
    Console.WriteLine("--- Step 2: Recommended Action ---");
    Console.WriteLine($"Action:   {result.RecommendedAction}");
    Console.WriteLine($"Urgency:  {result.Urgency}");

    if (machineId != machineIds[^1])
    {
        Console.WriteLine();
        Console.WriteLine(new string('=', 64));
        Console.WriteLine();
    }
}
