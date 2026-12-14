using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace GatherInk;

internal enum Separator { Smart, Raw, Space, Line, Blank, Comma }
internal enum Dismiss { Move, Time, Manual }

internal static class Join
{
    // Never trim, normalize, deduplicate or reflow fragments.
    public static string Text(string a, string b, Separator mode = Separator.Smart, bool mixed = true)
    {
        if (a.Length == 0 || b.Length == 0 || mode == Separator.Raw) return a + b;
        string With(string gap) => a + gap + b;
        bool whitespace = Space(a[^1]) || Space(b[0]);
        if (mode == Separator.Space) return With(whitespace ? "" : " ");
        if (mode == Separator.Comma) return With(Space(b[0]) ? "," : ", ");
        if (mode is Separator.Line or Separator.Blank)
        {
            string before = Regex.Match(a, @"[\r\n\u2028\u2029]{0,4}\z").Value;
            string after = Regex.Match(b, @"\A[\r\n\u2028\u2029]{0,4}").Value;
            string gap = "";
            int needed = mode == Separator.Line ? 1 : 2;
            while (Regex.Count(before + gap + after, @"\r\n|[\r\n\u2028\u2029]") < needed)
                gap += "\r\n";
            return With(gap);
        }
        if (whitespace) return a + b;
        if (Web(a) && Web(b)) return With("\r\n");
        string left = a[^Math.Min(a.Length, 64)..], right = b[..Math.Min(64, b.Length)];
        Rune l = left.EnumerateRunes().LastOrDefault(x => !Mark(x));
        Rune r = right.EnumerateRunes().First();
        if (Wide(l) || Wide(r) || ",.;:!?%)}]".Contains(b[0]) || "({[".Contains(a[^1]))
            return a + b;
        if (Mark(r) || l.Value == 0x200D || r.Value == 0x200D) return a + b;
        bool L(string pattern) => Regex.IsMatch(left, pattern, RegexOptions.CultureInvariant);
        bool R(string pattern) => Regex.IsMatch(right, pattern, RegexOptions.CultureInvariant);
        if ((L(@"\d[.:]$") && R(@"^\d")) || (L(@"\d,$") && R(@"^\d{3}(?:\D|$)")) ||
            (L(@"(?i)(?:^|[^a-z])[a-z]\.$") && R(@"(?i)^[a-z]\.")) ||
            (L(@"(?i)(?:https?|ftp):$") && R(@"^//"))) return a + b;
        if (Regex.IsMatch(a, @"(?i)^https?://\S+$", RegexOptions.CultureInvariant)
            && ("?&#=/:".Contains(a[^1]) || "/#&=".Contains(b[0]))) return a + b;
        if (L("(?:^|[\\s(\\[{])['\"]$") || R(@"(?i)^'(?:s|t|ll|d|m|ve|re)\b") ||
            (a[^1] == '\'' && R(@"(?i)^(?:s|t|ll|d|m|ve|re)\b"))) return a + b;
        if (Word(l) && Cjk(r) || Cjk(l) && Word(r)) return With(mixed ? " " : "");
        if (".,:;!?".Contains(a[^1]) && (Word(r) || Cjk(r) || "([{'\"$".Contains(b[0]))) return With(" ");
        if ((Word(l) || ")}]%\"'".Contains(a[^1])) && (Word(r) || "([{".Contains(b[0]))) return With(" ");
        if (Word(l) && b.Length > 1 && "'\"".Contains(b[0]) && Rune.TryGetRuneAt(b, 1, out var next) && Word(next)) return With(" ");
        return a + b;
    }

    static bool Space(char c) => char.IsWhiteSpace(c) || c == '\uFEFF';
    static bool Mark(Rune r) => Rune.GetUnicodeCategory(r) is UnicodeCategory.NonSpacingMark
        or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;
    static bool Wide(Rune r) => r.IsBmp && "。，、：；？！…—～《》〈〉【】〔〕（）「」『』“”‘’·".Contains((char)r.Value);
    static bool Cjk(Rune r) => r.Value is >= 0x3040 and <= 0x30FF or >= 0x3400 and <= 0x4DBF
        or >= 0x4E00 and <= 0x9FFF or >= 0xF900 and <= 0xFAFF or >= 0x20000 and <= 0x323AF or 0x3007;
    static bool Word(Rune r) => Rune.IsNumber(r) || Rune.IsLetter(r) && r.Value is <= 0x024F
        or >= 0x1E00 and <= 0x1EFF or >= 0xFF21 and <= 0xFF5A;
    static bool Web(string s) => (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
        || s.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) && !s.Any(Space)
        && Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Host.Length > 0;
}

internal sealed class Draft
{
    public const int Limit = 100_000;
    readonly List<string> undo = new();
    public string Value { get; private set; } = "";
    public bool CanUndo => undo.Count != 0;
    public void Reset(string text = "") { undo.Clear(); Value = text; }
    // Update the draft only after the clipboard operation has succeeded.
    public void Commit(string text)
    {
        if (text == Value) return;
        if (Value.Length > 0) undo.Add(Value);
        if (undo.Count > 12) undo.RemoveAt(0);
        Value = text;
    }
    public string Previous => undo[^1];
    public void Undo() { Value = Previous; undo.RemoveAt(undo.Count - 1); }
}

internal static class Guard
{
    static readonly string[] Excluded = {
        "1password", "1password-browser-support", "bitwarden", "keepass", "keepassxc", "dashlane",
        "enpass", "lastpass", "keeper", "proton pass", "nordpass", "credentialuibroker",
        "logonui", "consent", "mstsc", "msrdc", "windowsterminal", "conhost", "putty"
    };
    public static bool Blocked(string name, string exclusions)
    {
        if (string.IsNullOrWhiteSpace(name) || Excluded.Contains(name, StringComparer.OrdinalIgnoreCase))
            return true;
        var extra = exclusions.Split(new[]{',',';','，','；','\r','\n'}, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return extra.Any(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(x, name + ".exe", StringComparison.OrdinalIgnoreCase));
    }

    public static bool Usable(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > Draft.Limit || text.Contains('\0')) return false;
        for (int i = 0; i < text.Length; i++)
            if (char.IsSurrogate(text[i]))
            {
                if (!char.IsSurrogatePair(text, i)) return false;
                ++i;
            }
        return !Regex.IsMatch(text, @"\A\s*[0-9]{6}\s*\z|-----BEGIN (?:[A-Z ]+ )?PRIVATE KEY-----|(?:\A|\s)(?:gh[pousr]_|sk-)[A-Za-z0-9_-]{16,}");
    }
}

// The direct path from an expanded selection to the preview stays inside.
internal static class Hover
{
    // A keyboard selection can be on the other side of the screen from the pointer.
    public static bool Approaching(Rectangle panel, Point from, Point to)
    {
        static double DistanceSquared(Rectangle r, Point p)
        {
            double dx=p.X-Math.Clamp(p.X,r.Left,r.Right), dy=p.Y-Math.Clamp(p.Y,r.Top,r.Bottom);
            return dx*dx + dy*dy;
        }
        return DistanceSquared(panel,to)<DistanceSquared(panel,from);
    }
    public static bool Near(Rectangle selection, Rectangle window, Point point, int margin)
    {
        selection.Inflate(margin, margin); window.Inflate(margin, margin);
        if (selection.Contains(point) || window.Contains(point)) return true;
        Rectangle upper = selection.Top < window.Top ? selection : window;
        Rectangle lower = selection.Top < window.Top ? window : selection;
        if (point.Y < upper.Bottom || point.Y > lower.Top || lower.Top <= upper.Bottom) return false;
        double t = (point.Y - upper.Bottom) / (double)(lower.Top - upper.Bottom);
        return point.X >= (1-t)*upper.Left + t*lower.Left && point.X <= (1-t)*upper.Right + t*lower.Right;
    }
}

internal readonly record struct PendingCopy(nint Window, long Deadline)
{
    public bool Accepts(nint source, long now) => source != 0 && source == Window && now <= Deadline;
}
