using System;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;

namespace GatherInk;

internal enum ShortcutResult { Saved, Deferred, Conflict, Temporary }

internal sealed class Options
{
    public bool First { get; set; } = true;
    public bool Below { get; set; }
    public bool Mask { get; set; }
    public bool Mixed { get; set; } = true;
    public bool Fallback { get; set; } = true;
    public bool Enabled { get; set; }
    public bool Onboarded { get; set; }
    public Dismiss DismissMode { get; set; }
    public Separator Mode { get; set; }
    public const Keys DefaultShortcut = Keys.Control | Keys.Alt | Keys.C;
    public const Keys LeftShortcut = Keys.Control | Keys.D1;
    public const Keys AlternateShortcut = Keys.Control | Keys.Shift | Keys.Insert;
    public Keys Shortcut { get; set; } = DefaultShortcut;
    public Keys PreviousShortcut { get; set; } = Keys.None;
    public string Excluded { get; set; } = "";

    static string FileName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GatherInk", "preferences.json");
    public static Options Load()
    {
        try
        {
            var p = JsonSerializer.Deserialize<Options>(File.ReadAllText(FileName));
            if (p != null && p.Excluded != null && Enum.IsDefined(p.Mode) && Enum.IsDefined(p.DismissMode))
            {
                // Updating the list of protected shortcuts must not discard privacy choices.
                if (!Valid(p.Shortcut)) p.Shortcut = DefaultShortcut;
                if (!Valid(p.PreviousShortcut)) p.PreviousShortcut = Keys.None;
                return p;
            }
        }
        catch { /* no usable settings yet */ }
        return new();
    }
    public bool Store()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName)!);
            File.WriteAllText(FileName + ".tmp", JsonSerializer.Serialize(this));
            File.Move(FileName + ".tmp", FileName, true);
            return true;
        }
        catch { return false; }
    }

    public static string ProgramName(string value)
    {
        string name = Path.GetFileName(value.Trim().Trim('"'));
        if (name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) name=name[..^4];
        if (name.IndexOfAny(new[]{',',';','，','；','\r','\n'})>=0) return "";
        return name.Trim();
    }

    public static string AppLabel(string id)
    {
        string? display=id.ToLowerInvariant() switch
        {
            "chrome"=>"Google Chrome", "msedge"=>"Microsoft Edge", "firefox"=>"Firefox",
            "wechat" or "weixin"=>"微信", "winword"=>"Word", "excel"=>"Excel", "wps"=>"WPS",
            "powerpnt"=>"PowerPoint", "notepad"=>"记事本", "code"=>"Visual Studio Code",
            "ms-teams" or "teams"=>"Microsoft Teams", "outlook"=>"Outlook", "qq"=>"QQ", _=>null
        };
        return display==null ? id+".exe" : display+"  ("+id+".exe)";
    }

    public static bool Valid(Keys keys)
    {
        var key = keys & Keys.KeyCode;
        var mods = keys & Keys.Modifiers;
        int k = (int)key;
        if ((mods & (Keys.Control | Keys.Alt)) == 0 || (mods & ~(Keys.Control | Keys.Alt | Keys.Shift)) != 0)
            return false;
        if (mods == Keys.Control && (key is Keys.A or Keys.C or Keys.V or Keys.X or Keys.Z or Keys.Y
            or Keys.S or Keys.F or Keys.P or Keys.W or Keys.T or Keys.N or Keys.O or Keys.Insert)) return false;
        if (mods == (Keys.Control | Keys.Shift) && (key is Keys.V or Keys.Z)) return false;
        return k >= (int)Keys.A && k <= (int)Keys.Z || k >= (int)Keys.D0 && k <= (int)Keys.D9 ||
            k >= (int)Keys.NumPad0 && k <= (int)Keys.NumPad9 ||
            key is Keys.Insert or Keys.Oemplus or Keys.Add or Keys.OemMinus or Keys.Subtract
                or Keys.Oemcomma or Keys.OemPeriod;
    }

    public static uint NativeModifiers(Keys keys) =>
        0x4000u | // MOD_NOREPEAT
        ((keys & Keys.Alt) != 0 ? 1u : 0u) |
        ((keys & Keys.Control) != 0 ? 2u : 0u) |
        ((keys & Keys.Shift) != 0 ? 4u : 0u);

    public static string Describe(Keys keys)
    {
        var key = keys & Keys.KeyCode;
        int k = (int)key;
        string label = key switch
        {
            Keys.Oemplus => "= / +", Keys.Add => "小键盘 +", Keys.OemMinus => "−", Keys.Subtract => "小键盘 −",
            Keys.Oemcomma => ",", Keys.OemPeriod => ".",
            _ when k >= (int)Keys.D0 && k <= (int)Keys.D9 => (k - (int)Keys.D0).ToString(),
            _ when k >= (int)Keys.NumPad0 && k <= (int)Keys.NumPad9 => "小键盘 " + (k - (int)Keys.NumPad0),
            _ => key.ToString()
        };
        return ((keys & Keys.Control) != 0 ? "Ctrl + " : "") +
            ((keys & Keys.Shift) != 0 ? "Shift + " : "") +
            ((keys & Keys.Alt) != 0 ? "Alt + " : "") + label;
    }

    // Never reserve even a probe binding while paused. Check at the next activation.
    public bool ChangeShortcut(Keys next, Func<Keys,bool> register)
    {
        if (!Valid(next) || (Enabled && !register(next))) return false;
        if (!Enabled && next != Shortcut && PreviousShortcut == Keys.None) PreviousShortcut = Shortcut;
        if (Enabled || next == PreviousShortcut) PreviousShortcut = Keys.None;
        Shortcut = next;
        return true;
    }

    public bool ActivateShortcut(Func<Keys,bool> register)
    {
        if (!Enabled) return false;
        if (!register(Shortcut))
        {
            if (!Valid(PreviousShortcut) || PreviousShortcut == Shortcut || !register(PreviousShortcut)) return false;
            Shortcut = PreviousShortcut;
        }
        PreviousShortcut = Keys.None;
        return true;
    }
}
