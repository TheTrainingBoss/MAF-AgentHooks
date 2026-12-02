using AgentHooks;

namespace AgentHooksDemo;

/// <summary>Console presentation helpers: colors, banners and the interception timeline.</summary>
public static class Ui
{
    public static bool Interactive { get; set; } = !Console.IsInputRedirected;

    public static void Banner()
    {
        Write(ConsoleColor.Cyan, """

            ╔══════════════════════════════════════════════════════════════════╗
            ║   Microsoft.Agents.AI.AgentHooks  ·  Guardrails for AI agents    ║
            ║   Intercept, inspect, transform or block every step of the loop  ║
            ╚══════════════════════════════════════════════════════════════════╝
            """);
    }

    public static void Scene(int number, string title, string story)
    {
        Console.WriteLine();
        Write(ConsoleColor.Yellow, $"━━━ Scene {number}: {title} " + new string('━', Math.Max(3, 60 - title.Length)));
        Write(ConsoleColor.DarkGray, story);
        Console.WriteLine();
    }

    public static void User(string text) => Write(ConsoleColor.White, $"  👤 User : {text}");

    public static void Agent(string text) => Write(ConsoleColor.Green, $"  🤖 Agent: {text}");

    public static void Blocked(InterceptionBlockedException ex)
    {
        var record = ex.Result;
        Write(ConsoleColor.Red,
            $"  ⛔ BLOCKED at '{record.InterceptionPoint.ToWireName()}' : {record.Verdict.Reason}" +
            (record.Verdict.Message is { } m ? $"\n           {m}" : ""));
    }

    public static void Note(string text) => Write(ConsoleColor.DarkCyan, $"  💡 {text}");

    public static void TimelineHeader() => Write(ConsoleColor.DarkGray, "  ┌─ Interception timeline (RecordSink) ─────────────────────────────");

    /// <summary>Prints one interception record: the audit trail Agent Hooks produces for every point.</summary>
    public static void Record(InterceptionRecord r)
    {
        var decision = r.Verdict.Decision;
        var color = decision switch
        {
            Decision.Deny => ConsoleColor.Red,
            Decision.Transform => ConsoleColor.Magenta,
            _ => r.Verdict.Warnings is { Count: > 0 } ? ConsoleColor.Yellow : ConsoleColor.DarkGray,
        };

        // Which interceptor decided, and why (payload free: safe to log).
        var decidedBy = r.Verdicts?.FirstOrDefault(v => v.Decision != Decision.Allow);
        var detail = decidedBy is null ? "" : $"  ← {decidedBy.Name}: {decidedBy.Reason}";
        var mode = r.Mode == EnforcementMode.EvaluateOnly ? " (shadow: not enforced)" : "";
        var proceeds = r.Proceeds ? "" : " ✋";
        if (r.ResolvedBy is not null)
        {
            detail += $"  (resolved by approval: {(r.Proceeds ? "approved" : "rejected")})";
        }

        Write(color, $"  │ #{r.Sequence,-2} {r.InterceptionPoint.ToWireName(),-16} {decision.ToWireName(),-9}{proceeds}{detail}{mode}");
    }

    public static void TimelineFooter() => Write(ConsoleColor.DarkGray, "  └──────────────────────────────────────────────────────────────────");

    public static void XRay(string point, string targetJson)
    {
        if (targetJson.Length > 110)
        {
            targetJson = targetJson[..107] + "...";
        }
        Write(ConsoleColor.DarkYellow, $"  🔍 {point,-16} sees {targetJson}");
    }

    public static bool AskApproval(string point, string reason, string message, string target)
    {
        Write(ConsoleColor.Yellow, $"""

              🙋 APPROVAL NEEDED at '{point}' ({reason})
                 {message}
                 Request: {target}
            """);
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.Write("     Approve? [y/N] ");
        Console.ResetColor();

        var answer = Interactive ? Console.ReadKey().KeyChar.ToString() : Console.ReadLine() ?? "n";
        Console.WriteLine();
        return answer.Trim().StartsWith("y", StringComparison.OrdinalIgnoreCase);
    }

    public static void Pause()
    {
        if (!Interactive)
        {
            return;
        }
        Write(ConsoleColor.DarkGray, "\n  Press any key for the next scene...");
        Console.ReadKey(intercept: true);
    }

    public static void Write(ConsoleColor color, string text)
    {
        Console.ForegroundColor = color;
        Console.WriteLine(text);
        Console.ResetColor();
    }
}
