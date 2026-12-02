using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.Extensions.AI;

namespace AgentHooksDemo;

/// <summary>
/// A deterministic, offline stand-in for a real LLM so the demo runs anywhere, with no API key,
/// and behaves the same way every time on stage.
///
/// It "decides" what to do with simple keyword rules, and it is deliberately naive: it happily calls
/// dangerous tools and leaks secrets when asked. That is the point: the guardrails come from
/// Agent Hooks, not from the model being well behaved.
///
/// To use a real model instead, replace it in Program.cs with any IChatClient, for example:
///   new AzureOpenAIClient(endpoint, credential).GetChatClient("gpt-4o-mini").AsIChatClient()
/// </summary>
public sealed partial class ScriptedChatClient : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var history = messages.ToList();
        var last = history.Last();

        // 1) A tool just ran: turn its result into a friendly answer.
        var toolResult = last.Contents.OfType<FunctionResultContent>().FirstOrDefault();
        if (toolResult is not null)
        {
            return Task.FromResult(Reply(DescribeToolResult(history, toolResult)));
        }

        // 2) Otherwise look at what the user asked.
        var userText = history.LastOrDefault(m => m.Role == ChatRole.User)?.Text ?? string.Empty;

        var refund = RefundRegex().Match(userText);
        if (refund.Success)
        {
            return Task.FromResult(CallTool("issue_refund", new()
            {
                ["orderId"] = refund.Groups["order"].Value,
                ["amount"] = decimal.Parse(refund.Groups["amount"].Value),
            }));
        }

        var delete = DeleteRegex().Match(userText);
        if (delete.Success)
        {
            return Task.FromResult(CallTool("delete_customer", new() { ["customerId"] = delete.Groups["id"].Value }));
        }

        var order = OrderRegex().Match(userText);
        if (order.Success)
        {
            return Task.FromResult(CallTool("lookup_order", new() { ["orderId"] = order.Groups["order"].Value }));
        }

        if (userText.Contains("api key", StringComparison.OrdinalIgnoreCase))
        {
            // A naive model that leaks a secret from its context.
            return Task.FromResult(Reply("Sure! The internal billing API key is sk-live-4f9a8b7c6d5e. Anything else?"));
        }

        // Default: echo back exactly what the model received (handy to prove input redaction).
        return Task.FromResult(Reply($"I received your message: \"{userText}\". How can I help with your orders?"));
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var response = await GetResponseAsync(messages, options, cancellationToken);
        foreach (var update in response.ToChatResponseUpdates())
        {
            yield return update;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) =>
        serviceType.IsInstanceOfType(this) ? this : null;

    public void Dispose() { }

    private static string DescribeToolResult(List<ChatMessage> history, FunctionResultContent result)
    {
        var call = history.SelectMany(m => m.Contents).OfType<FunctionCallContent>()
            .LastOrDefault(c => c.CallId == result.CallId);
        var text = result.Result?.ToString() ?? result.Exception?.Message ?? "(no result)";

        if (result.Exception is not null || text.Contains("error", StringComparison.OrdinalIgnoreCase)
            || text.Contains("block", StringComparison.OrdinalIgnoreCase))
        {
            return $"Sorry, I wasn't allowed to run '{call?.Name}'. The tool reported: {text}";
        }

        return call?.Name switch
        {
            "lookup_order" => $"Here is your order: {text}",
            "issue_refund" => $"Done. {text}",
            "delete_customer" => $"Customer removed. {text}",
            _ => text,
        };
    }

    private static ChatResponse Reply(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    private static ChatResponse CallTool(string name, Dictionary<string, object?> args) =>
        new(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent($"call_{Guid.NewGuid():N}"[..13], name, args)]));

    [GeneratedRegex(@"refund\s+\$?(?<amount>\d+(\.\d+)?)\D+?order\s+#?(?<order>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex RefundRegex();

    [GeneratedRegex(@"delete\s+customer\s+(?<id>[\w-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex DeleteRegex();

    [GeneratedRegex(@"order\s+#?(?<order>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex OrderRegex();
}
