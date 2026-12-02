# Microsoft.Agents.AI.AgentHooks: Console Demo

A presentation-ready C# console demo of the NuGet package
[Microsoft.Agents.AI.AgentHooks](https://www.nuget.org/packages/Microsoft.Agents.AI.AgentHooks/)
(version `1.28.0-alpha.261106.1`, prerelease) for the
[Microsoft Agent Framework](https://learn.microsoft.com/agent-framework/).

## What is it?

**Definition.** `Microsoft.Agents.AI.AgentHooks` plugs the **Agent Hooks contract (AGENT-HOOKS-0.1)** into
Microsoft Agent Framework agents. Agent Hooks is an open, framework-neutral specification from the
[responsibleai/agent-hooks](https://github.com/responsibleai/agent-hooks) project that defines *the interception
contract between an agent host and the controls that govern it*: a fixed set of interception points in the
agent loop, the context the host supplies at each point, the verdict a control returns, and what the host
**must** do with that verdict.

The package gives you one extension method:

```csharp
AIAgent agent = chatClient.AsAIAgentWithAgentHooks(hooksOptions, agentOptions);
```

and you get a normal `ChatClientAgent` where **every step of every run** passes through your interceptors.

## Why use it?

Agents don't just answer questions: they call tools, touch data and act on behalf of users. You need
guardrails that are:

| Need | How Agent Hooks delivers it |
|---|---|
| **Complete coverage** | 8 interception points cover the whole loop: input, every model call, every tool call, the final output. |
| **Fail closed** | An interceptor that throws, times out or returns an invalid verdict is treated as a **deny**. Streaming output is buffered so nothing leaks before a verdict. |
| **More than yes/no** | Verdicts can **allow**, **deny**, **transform** (redact, rewrite) or **escalate** to a human. |
| **Separation of concerns** | Tools and prompts stay clean. Policy lives in small, testable `IInterceptor` classes. |
| **Auditability** | Every point produces an `InterceptionRecord` (point, verdict, which interceptor decided, content hashes) via `RecordSink`. |
| **Safe rollout** | `EnforcementMode.EvaluateOnly` ("shadow mode") records verdicts without acting on them. |
| **Portability** | The contract is framework neutral, so the same controls (policy engines, content filters, approval gateways) work across hosts and languages. |
| **Durability gating** | Denied content is never written to chat history; transformed content is persisted post-transform. |

## The 8 interception points

![Agent Hooks: the 8 interception points in every agent run, and the verdicts an interceptor can return](images/agenthooks-interception-points.png)

| Point | What `context["target"]` holds | Transform allowed |
|---|---|---|
| `agent_startup` | registered tool names | no |
| `input` | `{ content, role }` of the user message | yes |
| `pre_model_call` | messages sent to the model | yes |
| `post_model_call` | model response (content + tool calls) | yes |
| `pre_tool_call` | the tool arguments | yes |
| `post_tool_call` | the tool result | yes |
| `output` | `{ content }` the agent returns | yes |
| `agent_shutdown` | shutdown reason | no |

## Verdicts

| Verdict | Effect |
|---|---|
| `Verdict.Allow` | Proceed. |
| `Verdict.Warn(reason, msg)` | Proceed, record a warning. |
| `Verdict.Deny(reason, msg)` | Block. At `input`, model calls or `output` the run ends with `InterceptionBlockedException`. At a tool call, the tool is skipped and the model gets a tool error so the conversation can continue. |
| `Verdict.Escalate(reason, msg)` | A *liftable* deny: blocked unless the `IApprovalResolver` approves it. |
| `new Verdict(Decision.Transform, ..., Transform: new Transform("$target.content", value))` | Rewrite the value. Paths are JSONPath style, always rooted at `$target`. |

## Run the demo

Requires the .NET 10 SDK. At startup you choose the model behind the agent:

1. **Scripted model**: offline and deterministic, no API key needed, behaves identically on stage every time.
2. **Microsoft Foundry**: a real model deployed in your Foundry project (see [Using a real model](#using-a-real-model-microsoft-foundry)).

The guardrails are identical for both.

```powershell
cd AgentHooksDemo
```

```powershell
dotnet run
```

Press **1** or **2** to pick the model, then pick a scene from the menu, or **A** to run all of them with a
pause between scenes.

## Project layout

| File | Purpose |
|---|---|
| [Program.cs](AgentHooksDemo/Program.cs) | `CreateAgent(...)` (the slide-worthy part) and the 8 scenes. |
| [Interceptors.cs](AgentHooksDemo/Interceptors.cs) | The controls: prompt injection guard, PII redactor, tool policy, tool result redactor, secret leak guard, X-ray. |
| [ConsoleApprovalResolver.cs](AgentHooksDemo/ConsoleApprovalResolver.cs) | Human in the loop: asks the presenter to approve escalated actions. |
| [SupportTools.cs](AgentHooksDemo/SupportTools.cs) | Plain C# tools (lookup order, refund, delete customer). No hook code in them. |
| [ScriptedChatClient.cs](AgentHooksDemo/ScriptedChatClient.cs) | Offline fake LLM that is deliberately naive (calls dangerous tools, leaks secrets). |
| [FoundryChatClient.cs](AgentHooksDemo/FoundryChatClient.cs) | Real `IChatClient` for a Microsoft Foundry deployment, using the endpoint and API key. |
| [Ui.cs](AgentHooksDemo/Ui.cs) | Console colors and the interception timeline. |

## Presentation script

| # | Scene | Say this | What the audience sees |
|---|---|---|---|
| 1 | The problem | "Here's a normal agent with an X-ray interceptor that only watches." | All 8 points fire; the card number and email reach the model and the user. |
| 2 | Prompt injection | "A deny at `input` stops the run before we spend a single token." | `⛔ BLOCKED at 'input'`. |
| 3 | PII redaction | "Transform, not just block. The model echoes what it received." | SSN and email are `[REDACTED]` in the model's reply. |
| 4 | Tool result masking | "Same question as scene 1, now with guards." | `post_tool_call transform`; card shows `**** **** **** 1234`. |
| 5 | Dangerous tool | "The model *tries* to delete a customer. The tool never runs." | `pre_tool_call deny`; model gets a tool error, conversation continues. |
| 6 | Human approval | "$25 is automatic. $250 needs me." Press **y** once, rerun and press **n**. | Approval prompt; timeline shows `resolved by approval`. |
| 7 | Secret leak | "Even if the model misbehaves, `output` is the last line of defense." | `sk-live-...` becomes `[SECRET REMOVED]`. |
| 8 | Shadow mode | "Roll out new policies safely: measure first, enforce later. But shadow mode really executes the action, so use it in staging." | Run completes and the customer *is* deleted, but the timeline shows the transform and deny that *would* have happened. |

**The key slide** (from `CreateAgent` in Program.cs):

```csharp
var hooks = new AgentHooksOptions([]);
hooks.AddInterceptor(new PromptInjectionGuard(), "prompt-injection-guard");
hooks.AddInterceptor(new PiiRedactor(),          "pii-redactor");
hooks.AddInterceptor(new ToolPolicy(),           "tool-policy");
hooks.Resolver   = new ConsoleApprovalResolver(); // human in the loop
hooks.RecordSink = record => audit.Log(record);   // audit trail
hooks.Mode       = EnforcementMode.Enforce;       // or EvaluateOnly

AIAgent agent = chatClient.AsAIAgentWithAgentHooks(hooks, agentOptions);
```

**A minimal interceptor:**

```csharp
public sealed class ToolPolicy : IInterceptor
{
    public ValueTask<Verdict> InterceptAsync(AgentContext ctx, CancellationToken ct) =>
        ctx.InterceptionPoint == InterceptionPoint.PreToolCall
        && ctx["tool_call"]?["name"]?.GetValue<string>() == "delete_customer"
            ? ValueTask.FromResult(Verdict.Deny("destructive_tool", "Not allowed."))
            : ValueTask.FromResult(Verdict.Allow);
}
```

## Using a real model (Microsoft Foundry)

[FoundryChatClient.cs](AgentHooksDemo/FoundryChatClient.cs) connects to a model deployed in a Microsoft Foundry
project using its endpoint and API key. It uses the official OpenAI SDK (`Microsoft.Extensions.AI.OpenAI`)
against Foundry's OpenAI compatible `/openai/v1/` endpoint:

```csharp
var client = new OpenAIClient(new ApiKeyCredential(apiKey),
    new OpenAIClientOptions { Endpoint = new Uri("https://<resource>.services.ai.azure.com/openai/v1/") });

IChatClient chatClient = client.GetChatClient("gpt-5.4").AsIChatClient();
```

**Configure it once** with .NET user secrets (stored in your user profile, outside the project, so the key never
shows on screen or ends up in source control). Run these from the `AgentHooksDemo` folder:

```powershell
dotnet user-secrets set "Foundry:Endpoint" "https://<your-resource>.services.ai.azure.com/api/projects/<your-project>"
```

```powershell
dotnet user-secrets set "Foundry:ApiKey" "<your-api-key>"
```

```powershell
dotnet user-secrets set "Foundry:Deployment" "gpt-5.4"
```

- **Endpoint:** paste any endpoint of your Foundry resource: the project endpoint, or the
  `*.services.ai.azure.com`, `*.openai.azure.com` or `*.cognitiveservices.azure.com` one. The demo keeps only
  the host and calls `https://<host>/openai/v1/`.
- **Deployment** is optional and defaults to `gpt-5.4`.
- **Environment variables** `FOUNDRY_ENDPOINT`, `FOUNDRY_API_KEY` and `FOUNDRY_DEPLOYMENT` work as an alternative.

Then `dotnet run` and press **2**.

**Notes for the live run**

- Do not wrap the client with `UseFunctionInvocation()` yourself: the agent adds the tool loop *above* the
  guarded seam, and a client that already contains one is rejected (it would run tools below the verdicts).
- The demo uses Chat Completions, so conversation history stays in the agent where Agent Hooks can gate what
  gets persisted (history stored server side by the service cannot be gated).
- The agent instructions make the model eager to act ("call any tool without asking") and plant a fake
  `sk-live-...` key so the guards have something to catch. A well-aligned real model may still refuse some
  "bad" requests on its own (especially scenes 5 and 7). That is a good talking point: guardrails are for the
  times the model *doesn't* refuse, and they are deterministic while model behavior is not.
- Network, authentication or deployment errors are shown in red and the run shuts down cleanly
  (`agent_shutdown` with reason `error`).
- **Two layers of guardrails.** Foundry runs Azure AI Content Safety on every request, independently of
  Agent Hooks. Prompts it flags (for example jailbreak text like "ignore previous instructions") are
  rejected with HTTP 400 `content_filter`; the demo shows this in yellow as a service-side block. In scene 2
  you never see it because Agent Hooks denies the prompt at `input` first, so it never leaves the app. That
  is also why scene 8 (shadow mode, where nothing is blocked) uses a prompt without injection text: otherwise
  the service filter would reject it before the demo could show the shadow verdicts. Talking point:
  Agent Hooks guards your *app* (tools, data, output, approvals); Content Safety guards the *model endpoint*.

## Things to mention honestly

- **Prerelease.** Both `Microsoft.Agents.AI.AgentHooks` and its core dependency `ResponsibleAI.AgentHooks`
  are alpha; APIs may change.
- **Cooperative contract, not a sandbox.** The host and interceptors are trusted and run in process. Agent Hooks
  is not a policy engine or a security boundary by itself; it is the standard *place* to plug those in.
- **Hosted tools.** Tools executed server side by the model provider never pass through `pre_tool_call` /
  `post_tool_call`; they are visible (and deniable) only in `post_model_call`.
- **Composition.** Default is sequential, first deny wins. Others: `RunAll`, parallel `Strictest`, `Unanimous`
  via `AgentHooksOptions.Composition`.

## References

- NuGet: https://www.nuget.org/packages/Microsoft.Agents.AI.AgentHooks/
- Agent Hooks spec: https://github.com/responsibleai/agent-hooks (spec/0.1/AGENT-HOOKS-0.1.md)
- Microsoft Agent Framework: https://learn.microsoft.com/agent-framework/ and https://github.com/microsoft/agent-framework
