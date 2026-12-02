using AgentHooks;

namespace AgentHooksDemo;

/// <summary>
/// Human-in-the-loop: Agent Hooks calls this resolver whenever an interceptor returns
/// Verdict.Escalate (a "liftable" deny). We ask the presenter at the console.
/// In production this could post to Teams, open a ticket, or wait on an approval API.
/// </summary>
public sealed class ConsoleApprovalResolver : IApprovalResolver
{
    public ValueTask<ApprovalResolution> ResolveAsync(ApprovalRequest request, CancellationToken cancellationToken)
    {
        var target = request.Context["target"]?.ToJsonString() ?? "";
        var approved = Ui.AskApproval(
            request.InterceptionPoint.ToWireName(),
            request.Verdict.Reason ?? "",
            request.Verdict.Message ?? "",
            target);

        return ValueTask.FromResult(new ApprovalResolution(
            approved ? ApprovalOutcome.Approve : ApprovalOutcome.Reject,
            request.ContextIdentity,
            approved ? Verdict.Allow : Verdict.Deny("rejected_by_human", "A human reviewer rejected the action.")));
    }
}
