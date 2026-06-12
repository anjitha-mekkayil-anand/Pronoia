using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Pronoia.Agent.AzureFoundry;
using Pronoia.Agent.Claude;
using Pronoia.Agent.FoundryIq;
using Pronoia.Agent.MultiAgent;

namespace Pronoia.Agent;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddReasoningAgent(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<AgentOptions>(
            configuration.GetSection(AgentOptions.Section));
        services.AddSingleton<ClaudeReasoningAgent>();
        services.AddSingleton<AzureFoundryReasoningAgent>();
        services.AddSingleton<MultiAgentOrchestrator>();
        services.AddSingleton<FoundryIqGroundingService>();
        services.AddSingleton<FoundryIqIndexSeeder>();

        services.AddSingleton<IReasoningAgent>(sp =>
        {
            var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AgentOptions>>().Value;
            return opts.Provider switch
            {
                "AzureFoundry" => sp.GetRequiredService<AzureFoundryReasoningAgent>(),
                "AzureFoundryMultiAgent" => sp.GetRequiredService<MultiAgentOrchestrator>(),
                _ => sp.GetRequiredService<ClaudeReasoningAgent>()
            };
        });

        return services;
    }
}
