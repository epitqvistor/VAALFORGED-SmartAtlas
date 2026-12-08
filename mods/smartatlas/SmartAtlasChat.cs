using System.Text;

namespace Vaalytics.Mods.SmartAtlas;

public enum ChatCommandKind { Help, Preview, Apply }

/// <summary>A parsed <c>/smartatlas</c> command. <see cref="Preset"/> is 0..2.</summary>
public sealed record ChatCommand(ChatCommandKind Kind, int Preset, string? Link, bool ValidPartOnly, PaymentKind Payment);

/// <summary>Fallback chat interface: parsing and the text of a preview (no game state here).</summary>
public static class SmartAtlasChat
{
    public const string Usage = "Usage: /smartatlas preview <1|2|3> <link>, /smartatlas apply <1|2|3> [valid] [respec|gold], /smartatlas help";
    public const string ErrorPreset = "Choose Atlas 1, 2 or 3.";
    public const string ErrorLink = "Paste an Atlas tree link.";

    public static bool TryParse(string[] args, out ChatCommand? command, out string? error)
    {
        command = null;
        error = null;
        if (args.Length == 0 || args[0].Equals("help", StringComparison.OrdinalIgnoreCase))
        {
            command = new ChatCommand(ChatCommandKind.Help, 0, null, false, PaymentKind.RespecPoints);
            return true;
        }

        bool preview = args[0].Equals("preview", StringComparison.OrdinalIgnoreCase);
        bool apply = args[0].Equals("apply", StringComparison.OrdinalIgnoreCase);
        if (!preview && !apply)
        {
            error = Usage;
            return false;
        }

        if (args.Length < 2 || !int.TryParse(args[1], out int number) || number < 1 || number > 3)
        {
            error = ErrorPreset;
            return false;
        }

        if (preview)
        {
            if (args.Length < 3 || string.IsNullOrWhiteSpace(args[2]))
            {
                error = ErrorLink;
                return false;
            }
            command = new ChatCommand(ChatCommandKind.Preview, number - 1, string.Join(' ', args, 2, args.Length - 2).Trim(), false, PaymentKind.RespecPoints);
            return true;
        }

        bool validPart = false;
        PaymentKind payment = PaymentKind.RespecPoints;
        for (int i = 2; i < args.Length; i++)
        {
            string word = args[i];
            if (word.Equals("valid", StringComparison.OrdinalIgnoreCase)) validPart = true;
            else if (word.Equals("gold", StringComparison.OrdinalIgnoreCase)) payment = PaymentKind.Gold;
            else if (word.Equals("respec", StringComparison.OrdinalIgnoreCase)) payment = PaymentKind.RespecPoints;
            else
            {
                error = $"Unknown option '{word}'. {Usage}";
                return false;
            }
        }
        command = new ChatCommand(ChatCommandKind.Apply, number - 1, null, validPart, payment);
        return true;
    }

    /// <summary>Plain-text preview for chat.</summary>
    public static string Describe(PreviewResult p, bool validPart = false)
    {
        int n = p.Preset + 1;
        string valid = validPart ? " valid" : "";
        var sb = new StringBuilder();
        sb.Append($"Atlas {n}: {p.Imported} imported node(s): {p.ToAllocate} to allocate, {p.ToRemove} to remove. ");
        sb.Append($"The tree uses {p.PointsRequired} of {p.PointsAvailable} points. ");
        if (p.FreeMode) sb.Append("Cost: free. ");
        else if (p.FreeReset) sb.Append("Cost: covered by the free reset. ");
        else if (p.RespecPointsNeeded > 0) sb.Append($"Cost: {p.RespecPointsNeeded} respec point(s) or {p.GoldNeeded} gold. ");
        foreach (string e in p.Errors) sb.Append(e).Append(' ');

        if (p.IsNoOp) sb.Append("Atlas ").Append(n).Append(" already matches this tree.");
        else if (p.CanApply) sb.Append($"Ready: /smartatlas apply {n}{valid}" + (p.FreeMode || p.FreeReset || p.RespecPointsNeeded == 0 ? "" : " [gold]"));
        else if (p.ValidPartAllowed && (p.Unknown.Length > 0 || p.Unreachable.Length > 0))
            sb.Append($"To apply only the valid part: /smartatlas apply {n} valid");
        return sb.ToString().TrimEnd();
    }
}
