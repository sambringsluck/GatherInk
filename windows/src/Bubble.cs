using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GatherInk;

internal sealed class Bubble : Form
{
    readonly Timer timer = new() { Interval = 25 };
    readonly Rectangle anchor;
    readonly nint source;
    readonly Dismiss dismiss;
    readonly int margin;
    readonly long started = Environment.TickCount64;
    long away;
    Point previous = Cursor.Position;
    bool moved;
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var p = base.CreateParams; p.ExStyle |= 0x08000080; return p; } // NOACTIVATE, TOOLWINDOW
    }
    public static Rectangle AtPointer()
    {
        Point p = Cursor.Position;
        return new Rectangle(p.X - 8, p.Y - 8, 16, 16);
    }

    internal static Rectangle Place(Rectangle at, Size size, int gap, bool below)
    {
        Rectangle work = Screen.FromRectangle(at).WorkingArea;
        int top = at.Top - gap - size.Height, bottom = at.Bottom + gap;
        bool down = top < work.Top || below && bottom + size.Height <= work.Bottom;
        int x = Math.Clamp(at.Left + (at.Width - size.Width) / 2, work.Left, Math.Max(work.Left, work.Right - size.Width));
        int y = Math.Clamp(down ? bottom : top, work.Top, Math.Max(work.Top, work.Bottom - size.Height));
        return new(x, y, size.Width, size.Height);
    }

    public Bubble(string value, Rectangle at, nint host, Options options, Action edit)
    {
        anchor = at.IsEmpty ? AtPointer() : at;
        source = host;
        dismiss = options.DismissMode;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        TopMost = true;
        BackColor = Color.White;
        Font = new Font("Microsoft YaHei UI", 10);
        Location = anchor.Location;
        _ = Handle;
        int Unit(int n) => (int)Math.Round(n * DeviceDpi / 96.0);
        margin = Unit(9);
        string label = options.Mask ? "已暂存，点击查看" : value[^Math.Min(value.Length, 512)..].ReplaceLineEndings(" ");
        var flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        int Measure(string text) => TextRenderer.MeasureText(text, Font, Size.Empty, flags).Width;
        int width = Math.Clamp(Measure(label) + Unit(54), Unit(184), Unit(416));
        if (Measure(label) > width - Unit(52) || label.Length < value.Length && !options.Mask)
        {
            int[] indices = StringInfo.ParseCombiningCharacters(label);
            int lo = 0, hi = indices.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (Measure("…" + label[indices[mid]..]) > width - Unit(52)) lo = mid + 1;
                else hi = mid;
            }
            label = lo < indices.Length ? "…" + label[indices[lo]..] : "…";
        }
        Bounds = Place(anchor, new(width, Unit(40)), Unit(10), options.Below);
        var content = new Label { Text = label, UseMnemonic = false, ForeColor = Settings.Ink,
            Cursor = Cursors.IBeam, TextAlign = ContentAlignment.MiddleLeft,
            Bounds = new(Unit(11), 2, width - Unit(48), Height - 4), AccessibleName = "编辑暂存" };
        var close = new Label { Text = "×", ForeColor = Settings.Green, TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand, Bounds = new(width - Unit(35), 2, Unit(32), Height-4), AccessibleName = "收起" };
        content.Click += (_, _) => { Close(); edit(); };
        close.Click += (_, _) => Close();
        Controls.AddRange(new Control[] {content, close});
        Paint += (_, e) => { using var pen = new Pen(Color.FromArgb(182, 206, 199)); e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1); };
        timer.Tick += (_, _) => Tick();
        FormClosed += (_, _) => timer.Dispose();
        timer.Start();
    }

    void Tick()
    {
        if (source != 0 && Win.GetForegroundWindow() != source) { Close(); return; }
        if (dismiss == Dismiss.Manual) return;
        Point p = Cursor.Position;
        var now = Environment.TickCount64;
        if (dismiss == Dismiss.Time)
        {
            if (now - started >= 5000 && !Bounds.Contains(p)) Close();
            return;
        }
        if (!moved && p == previous) return;
        bool closer = Hover.Approaching(Bounds, previous, p);
        previous = p;
        moved = true;
        if (closer || Hover.Near(anchor, Bounds, p, margin)) away = 0;
        else if (away == 0) away = now;
        else if (now - away >= 130) Close();
    }
}

internal sealed class Editor : Form
{
    sealed class Input : TextBox
    {
        public bool Composing { get; private set; }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x10D) Composing = true; // WM_IME_STARTCOMPOSITION
            base.WndProc(ref m);
            if (m.Msg == 0x10E) Composing = false;
        }
    }
    readonly Input field = new();
    readonly string original;
    readonly Action<string> save;
    bool ending;

    public Editor(string current, Rectangle at, bool below, Action<string> commit)
    {
        save = commit; original = current;
        if (at.IsEmpty) at = Bubble.AtPointer();
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Color.White;
        TopMost = true;
        Location = at.Location;
        _ = Handle;
        int Unit(int n) => (int)Math.Round(n * DeviceDpi / 96.0);
        Bounds = Bubble.Place(at, new(Unit(416), Unit(152)), Unit(10), below);
        field.Multiline = true;
        field.AcceptsReturn = true;
        field.ScrollBars = ScrollBars.Vertical;
        field.MaxLength = Draft.Limit + 1;
        field.Font = new Font("Microsoft YaHei UI", 10);
        field.BorderStyle = BorderStyle.None;
        field.ForeColor = Settings.Ink;
        field.AccessibleName = "编辑暂存，回车保存，Shift 加回车换行，Esc 取消";
        field.Bounds = new(Unit(12), Unit(10), Width - Unit(50), Height - Unit(20));
        field.Text = current;
        field.KeyDown += (_, e) =>
        {
            if (field.Composing || e.Modifiers != Keys.None || e.KeyCode is not (Keys.Enter or Keys.Escape)) return;
            e.SuppressKeyPress = true;
            Finish(e.KeyCode == Keys.Enter);
        };
        var close = new Button { Text = "×", AccessibleName = "保存并收起", FlatStyle = FlatStyle.Flat,
            ForeColor = Settings.Green, Bounds = new(Width - Unit(35), Unit(4), Unit(30), Unit(30)) };
        close.FlatAppearance.BorderSize = 0;
        close.Click += (_, _) => Finish(true);
        Controls.AddRange(new Control[]{field, close});
        Paint += (_, e) => { using var pen = new Pen(Settings.Green); e.Graphics.DrawRectangle(pen, 0, 0, Width-1, Height-1); };
        Shown += (_, _) => { Activate(); field.Focus(); field.Select(field.TextLength, 0); field.ScrollToCaret(); };
        Deactivate += (_, _) => { if (!ending && !IsDisposed) Finish(true); };
    }

    public void Finish(bool confirm)
    {
        if (ending) return;
        ending = true;
        string value = field.Text;
        bool changed = value != original && confirm;
        if (changed && string.IsNullOrWhiteSpace(value))
        {
            changed = MessageBox.Show(this, "清空当前暂存稿？系统剪贴板仍保留原文。",
                "拾文", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK;
            value = "";
        }
        Close();
        if (changed) save(value);
    }
}
