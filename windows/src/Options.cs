using System;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;

namespace GatherInk;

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
    public const Keys AlternateShortcut = Keys.Control | Keys.Shift | Keys.Insert;
    public Keys Shortcut { get; set; } = DefaultShortcut;
    public string Excluded { get; set; } = "";

    static string FileName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GatherInk", "preferences.json");
    public static Options Load()
    {
        try
        {
            var p = JsonSerializer.Deserialize<Options>(File.ReadAllText(FileName));
            if (p != null && p.Excluded != null && Enum.IsDefined(p.Mode) && Enum.IsDefined(p.DismissMode) &&
                Valid(p.Shortcut)) return p;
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

    public static bool Valid(Keys keys)
    {
        var key = keys & Keys.KeyCode;
        var mods = keys & Keys.Modifiers;
        int k = (int)key;
        return (mods == (Keys.Control | Keys.Shift) || mods == (Keys.Control | Keys.Alt) || mods == (Keys.Control | Keys.Shift | Keys.Alt))
            && (k >= (int)Keys.A && k <= (int)Keys.Z || k >= (int)Keys.D0 && k <= (int)Keys.D9 ||
                key is Keys.Insert or Keys.Oemplus or Keys.Add);
    }
    public static string Describe(Keys keys) => "Ctrl" + ((keys & Keys.Shift) != 0 ? " + Shift" : "") +
        ((keys & Keys.Alt) != 0 ? " + Alt" : "") + " + " + ((keys & Keys.KeyCode) switch
        {
            Keys.Oemplus => "= / +", Keys.Add => "小键盘 +", var k => k.ToString()
        });
}
