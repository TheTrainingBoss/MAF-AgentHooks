using System.ClientModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI;

namespace AgentHooksDemo;

/// <summary>
/// Creates an <see cref="IChatClient"/> for a model deployed in a Microsoft Foundry project,
/// authenticated with the project's API key.
///
/// Settings (user secrets are preferred so the key never appears on screen during a demo):
///   Foundry:Endpoint    e.g. https://my-resource.services.ai.azure.com/api/projects/my-project
///                       (any Foundry / Azure OpenAI endpoint of the resource works)
///   Foundry:ApiKey      the project / resource API key
///   Foundry:Deployment  the model deployment name (default: gpt-5.4)
///
/// Environment variables FOUNDRY_ENDPOINT, FOUNDRY_API_KEY and FOUNDRY_DEPLOYMENT also work.
/// </summary>
public static class FoundryChatClient
{
    public const string DefaultDeployment = "gpt-5.4";

    public static bool TryCreate(out IChatClient? chatClient, out string description, out string? error)
    {
        chatClient = null;
        description = string.Empty;

        var config = new ConfigurationBuilder()
            .AddUserSecrets(typeof(FoundryChatClient).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();

        var endpoint = config["Foundry:Endpoint"] ?? config["FOUNDRY_ENDPOINT"];
        var apiKey = config["Foundry:ApiKey"] ?? config["FOUNDRY_API_KEY"];
        var deployment = config["Foundry:Deployment"] ?? config["FOUNDRY_DEPLOYMENT"] ?? DefaultDeployment;

        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(apiKey))
        {
            error = "Foundry settings not found. Set Foundry:Endpoint and Foundry:ApiKey with 'dotnet user-secrets set' " +
                    "(or the FOUNDRY_ENDPOINT and FOUNDRY_API_KEY environment variables).";
            return false;
        }

        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var endpointUri))
        {
            error = $"Foundry endpoint '{endpoint}' is not a valid URL.";
            return false;
        }

        var v1Endpoint = ToOpenAIV1Endpoint(endpointUri);

        // Foundry exposes an OpenAI-compatible "v1" API, so the official OpenAI SDK talks to it directly.
        var client = new OpenAIClient(
            new ApiKeyCredential(apiKey),
            new OpenAIClientOptions { Endpoint = v1Endpoint });

        // Chat Completions keeps the conversation history in the agent (not on the service),
        // so Agent Hooks can gate everything that gets persisted.
        // Do NOT add .UseFunctionInvocation() here: the agent adds the tool loop above the guarded seam.
        chatClient = client.GetChatClient(deployment).AsIChatClient();

        description = $"Microsoft Foundry · deployment '{deployment}' · {v1Endpoint.Host}";
        error = null;
        return true;
    }

    /// <summary>
    /// Accepts any endpoint of the Foundry resource (project endpoint, *.services.ai.azure.com,
    /// *.openai.azure.com, *.cognitiveservices.azure.com) and returns its OpenAI v1 endpoint.
    /// </summary>
    private static Uri ToOpenAIV1Endpoint(Uri endpoint)
    {
        if (endpoint.AbsolutePath.TrimEnd('/').EndsWith("/openai/v1", StringComparison.OrdinalIgnoreCase))
        {
            return new Uri(endpoint.GetLeftPart(UriPartial.Path).TrimEnd('/') + "/");
        }

        return new Uri($"{endpoint.Scheme}://{endpoint.Host}/openai/v1/");
    }
}
