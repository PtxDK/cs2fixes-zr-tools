using System.Text.RegularExpressions;

namespace Nvm.ZRTools;

// Labels are annotations only. They never change the action or its replay time.
public static class CtLabels
{
    private static readonly Regex ConsoleLine = new(@"^\s*\[All Chat\]\[Console \(0\)\]:\s*(.+)$");
    private static readonly Regex Colors = new(@"\x1B\[[0-9;]*m");

    public static string Clean(string? value, int limit = 60)
    {
        string text = Regex.Replace(value ?? "", @"[^\p{L}\p{N}.,!?'_:+ /#-]+", " ").Trim();
        text = Regex.Replace(text, @"\s+", " ");
        return text.Length <= limit ? text : text[..(limit - 3)] + "...";
    }

    private static string Words(string? raw)
    {
        string name = Regex.Replace(Clean(raw), @"(?<=[a-z])(?=[A-Z])", " ").Replace('_', ' ');
        name = Regex.Replace(name, @"(?i)^(?:func|prop|trigger|logic|weapon|env|point) +", "").Trim();
        return Regex.Replace(name, @"\s+", " ").ToLowerInvariant();
    }

    public static string ActionName(string action) =>
        action switch
        {
            "USE" => "Press Use",
            "HOLD" => "Wait here",
            "PICKUP" => "Pick up item",
            _ => "Enter trigger",
        };

    public static string Title(CtStep step)
    {
        if (step.Action == "HOLD")
            return "Wait here";
        var label = step.Purpose;
        if (string.IsNullOrWhiteSpace(label))
        {
            var name = Words(step.SourceName);
            label = step.Action switch
            {
                "PICKUP" => name.Length > 0 ? "Pick up " + name : "Pick up item",
                "USE" => name.Length > 0 ? "Use " + name : "Press Use",
                _ when step.SourceClass == "trigger_teleport" => "Enter teleport",
                _ when step.SourceClass == "trigger_push" => "Enter push zone",
                _ when name.Length > 0 => "Enter " + name,
                _ when step.SourceIndex is > 0 => $"{step.SourceClass} #{step.SourceIndex}",
                _ => "Enter trigger",
            };
        }
        return Clean(label, 46);
    }

    public static string Clock(CtStep step)
    {
        if (step.Arrival is not float t)
            return $"+{step.Delay:0.##}s";
        var span = TimeSpan.FromSeconds(Math.Round(t + step.Delay, 2, MidpointRounding.AwayFromZero));
        return $"{(int)span.TotalMinutes}:{span.Seconds:00}.{span.Milliseconds / 10:00}";
    }

    public static string? Announcement(string line)
    {
        if (line.Length > 512)
            return null;
        var match = ConsoleLine.Match(Colors.Replace(line, ""));
        if (!match.Success)
            return null;
        string msg = Clean(match.Groups[1].Value, 88);
        if (!msg.Any(char.IsLetter) || msg.StartsWith("map by", StringComparison.OrdinalIgnoreCase))
            return null;
        return msg;
    }

    public static CtStep Describe(CtStep step, string message)
    {
        if (step.Action is not ("USE" or "TOUCH") || step.Purpose != null)
            return step;
        string text = message == message.ToUpperInvariant() ? message.ToLowerInvariant() : message;
        text = char.ToUpperInvariant(text[0]) + text[1..];
        string label = Regex.IsMatch(
            text,
            @"nuke|nuclear|end.?round|kill.?all|round.?win|victory",
            RegexOptions.IgnoreCase
        )
            ? "Review ending: " + text
            : text;
        return step with { Purpose = Clean(label), Evidence = "Nearby announcement: " + Clean(message, 88) };
    }

    public static void Annotate(List<CtStep> steps, float now, string line)
    {
        var message = Announcement(line);
        if (message == null)
            return;
        int candidate = -1;
        for (int i = steps.Count - 1; i >= 0; i--)
        {
            var step = steps[i];
            if (step.Arrival is not float arrival || now - arrival > 1.25f)
                break;
            if (arrival > now || step.Action is not ("TOUCH" or "USE"))
                continue;
            if (candidate >= 0)
                return; // Two nearby interactions make attribution ambiguous.
            candidate = i;
        }
        if (candidate >= 0)
            steps[candidate] = Describe(steps[candidate], message);
    }
}
