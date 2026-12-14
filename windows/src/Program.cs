using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GatherInk;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new System.Threading.Mutex(true, @"Local\GatherInk-Desktop", out bool first);
        if (!first) { MessageBox.Show("拾文已在运行，请从系统托盘打开设置。", "GatherInk"); return; }
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        using var app = new Tray();
        Application.Run(app);
    }
}

internal sealed class Events : Form
{
    public Action? Copied, Append;
    public Action<bool>? Lock;
    int registration;
    public bool Listening { get; }
    public Events()
    {
        ShowInTaskbar = false;
        Listening = Win.AddClipboardFormatListener(Handle);
        Win.WTSRegisterSessionNotification(Handle, 0);
    }
    public bool Bind(Keys keys)
    {
        if (keys == Keys.None)
        {
            if (registration != 0) Win.UnregisterHotKey(Handle, registration);
            registration = 0;
            return true;
        }
        if (!Options.Valid(keys)) return false;
        uint mods = Options.NativeModifiers(keys);
        int id = registration == 1 ? 2 : 1;
        if (!Win.RegisterHotKey(Handle, id, mods, (uint)(keys & Keys.KeyCode))) return false;
        if (registration != 0) Win.UnregisterHotKey(Handle, registration);
        registration = id;
        return true;
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x031D) Copied?.Invoke(); // WM_CLIPBOARDUPDATE
        if (m.Msg == 0x0312 && registration != 0 && (int)m.WParam == registration) Append?.Invoke();
        if (m.Msg == 0x02B1 && (int)m.WParam is 7 or 8) Lock?.Invoke((int)m.WParam == 7);
        base.WndProc(ref m);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing && IsHandleCreated)
        {
            Bind(Keys.None); Win.RemoveClipboardFormatListener(Handle);
            Win.WTSUnRegisterSessionNotification(Handle);
        }
        base.Dispose(disposing);
    }
}

internal sealed class Tray : ApplicationContext
{
    readonly Options opt = Options.Load();
    readonly Events events = new();
    readonly Draft draft = new();
    readonly NotifyIcon icon = new();
    readonly ContextMenuStrip menu = new();
    readonly Timer idle = new(){Interval=15_000};
    readonly Timer watch = new(){Interval=125};
    Settings? settings;
    Bubble? bubble;
    Editor? editor;
    Task capture = Task.CompletedTask;
    PendingCopy pending;
    string? recovery;
    uint revision;
    long touched, epoch;
    bool locked, busy, exiting, bound;
    static long Now => Environment.TickCount64;
    bool Active => opt.Enabled && !locked && !exiting;
    static uint Revision => Win.GetClipboardSequenceNumber();
    bool Editing => editor is { IsDisposed:false };
    static Icon CreateIcon()
    {
        using var bmp = new Bitmap(32,32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var fill = new SolidBrush(Settings.Green);
        using var pen = new Pen(Color.White, 2.6f);
        g.FillEllipse(fill,0,0,32,32);
        g.DrawLine(pen,7,10,24,10); g.DrawLine(pen,7,16,16,16); g.DrawLine(pen,7,22,14,22);
        g.DrawLine(pen,21,16,21,25); g.DrawLine(pen,16.5f,20.5f,25.5f,20.5f);
        var h = bmp.GetHicon();
        try { using var borrowed = Icon.FromHandle(h); return (Icon)borrowed.Clone(); }
        finally { Win.DestroyIcon(h); }
    }
    public Tray()
    {
        events.Copied = () => { if (Active && Win.GetClipboardOwner() != events.Handle) capture = Capture(); };
        events.Append = Append;
        events.Lock = x => { locked = x; Clear(); };
        icon.Icon = CreateIcon();
        icon.ContextMenuStrip = menu;
        icon.DoubleClick += (_,_) => Preferences();
        icon.Text = opt.Enabled ? "GatherInk 拾文" : "GatherInk 拾文（暂停）";
        icon.Visible = true;
        var edit = menu.Items.Add("查看并编辑暂存", null, (_,_) => Edit(default));
        var undo = menu.Items.Add("撤销上一步", null, (_,_) => Undo());
        var retry = menu.Items.Add("取回未提交的修改…", null, (_,_) => Recover());
        var cancel = menu.Items.Add("取消等待复制", null, (_,_) => Disarm());
        var clear = menu.Items.Add("清空当前暂存稿", null, (_,_) => Clear());
        menu.Items.Add(new ToolStripSeparator());
        var pause = menu.Items.Add("暂停拾文", null, (_,_) => Toggle());
        menu.Items.Add("设置…", null, (_,_) => Preferences());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出 GatherInk", null, (_,_) => ExitThread());
        menu.Opening += (_,_) =>
        {
            pause.Text = opt.Enabled ? "暂停拾文" : "启用拾文";
            edit.Enabled = Active && draft.Value.Length > 0;
            undo.Enabled = Active && draft.CanUndo;
            retry.Visible = Active && recovery != null;
            cancel.Visible = pending.Window != 0;
            clear.Enabled = edit.Enabled || retry.Visible;
        };
        idle.Tick += (_,_) => { if (!Editing && Now-touched >= 600_000 && (draft.Value.Length > 0 || recovery != null)) Clear(); };
        idle.Start();
        watch.Tick += (_,_) => { if (!pending.Accepts(Win.GetForegroundWindow(),Now)) Disarm(); };
        events.BeginInvoke(new Action(() =>
        {
            if (!events.Listening)
            {
                MessageBox.Show("无法接收系统剪贴板更新，请稍后重新启动。", "GatherInk 拾文");
                ExitThread(); return;
            }
            if (!opt.Onboarded)
            {
                opt.Enabled = MessageBox.Show("拾文会在本机读取之后复制的文字，显示可编辑的浮窗。剪贴板可能包含敏感信息。"+
                    $"\n\nCtrl + C 开始新稿，左手按 {Options.Describe(opt.Shortcut)} 追加，Ctrl + V 粘贴。可从托盘暂停或退出。\n\n现在启用拾文吗？",
                    "GatherInk 拾文", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes;
                opt.Onboarded=true;
                icon.Text = opt.Enabled ? "GatherInk 拾文" : "GatherInk 拾文（暂停）";
                UpdateSettings(); Preferences();
            }
            Register();
        }));
    }
    void Register()
    {
        bound = false;
        if (!opt.Enabled) { events.Bind(Keys.None); return; }
        Keys requested = opt.Shortcut;
        bool deferred = opt.PreviousShortcut != Keys.None;
        bound = opt.ActivateShortcut(events.Bind);
        if (!bound) Tell("追加快捷键无法注册，请在拾文设置中更换。");
        else if (requested != opt.Shortcut) Tell("新组合无法注册，已恢复 " + Options.Describe(opt.Shortcut));
        if (deferred && bound) UpdateSettings();
    }
    ShortcutResult Bind(Keys keys)
    {
        if (!opt.ChangeShortcut(keys, next => bound && next == opt.Shortcut || events.Bind(next)))
            return ShortcutResult.Conflict;
        bound = opt.Enabled;
        Disarm();
        if (!opt.Store()) return ShortcutResult.Temporary;
        return bound ? ShortcutResult.Saved : ShortcutResult.Deferred;
    }
    void Preferences()
    {
        Hide();
        if (settings == null || settings.IsDisposed)
            settings = new Settings(opt,Bind,UpdateSettings,Toggle,Clear);
        settings.Icon=icon.Icon;
        settings.Show(); settings.WindowState=FormWindowState.Normal; settings.Activate();
    }
    void UpdateSettings()
    {
        Hide();
        if (!opt.Store()) Tell("无法保存设置，当前更改仅本次有效。");
    }
    void Toggle()
    {
        opt.Enabled = !opt.Enabled;
        Clear(); Register(); UpdateSettings();
        if (settings is {IsDisposed:false}) settings.Status(opt.Enabled);
        icon.Text = opt.Enabled ? "GatherInk 拾文" : "GatherInk 拾文（暂停）";
    }
    void Tell(string msg) => icon.ShowBalloonTip(3000,"GatherInk 拾文",msg,ToolTipIcon.Info);
    void Hide() { if (bubble is {IsDisposed:false}) bubble.Close(); bubble=null; }
    void Disarm() { watch.Stop(); pending=default; Hide(); }
    void Clear()
    {
        ++epoch;
        if (Editing) editor!.Finish(false);
        Disarm(); draft.Reset(); recovery=null; revision=Revision;
    }
    void Preview(Rectangle at, nint source)
    {
        Hide();
        bubble = new Bubble(draft.Value,at,source,opt,()=>Edit(at));
        bubble.Show();
    }

    async Task Capture()
    {
        var hwnd=Win.GetForegroundWindow();
        var ticket=++epoch;
        uint version=Revision;
        bool extra=pending.Accepts(hwnd,Now);
        Disarm();
        if (Editing) return; // editing may involve the user's own copy, paste and cut
        if (!extra) draft.Reset();
        if (!Win.Safe(hwnd,opt.Excluded) || !Win.Safe(Win.GetClipboardOwner(),opt.Excluded)) { draft.Reset(); return; }
        var probe=await Selection.Inspect(false,opt.Excluded);
        if (!Active || ticket!=epoch || version!=Revision) return;
        if (probe.Blocked) { draft.Reset(); return; }
        string? text;
        try { text=await Task.Run(()=>Board.Read(version,opt.Excluded)).WaitAsync(TimeSpan.FromMilliseconds(850)); }
        catch { text=null; }
        if (!Active || ticket!=epoch || version!=Revision) return;
        if (!Guard.Usable(text)) {draft.Reset();return;}
        if (extra && hwnd == Win.GetForegroundWindow()) { Add(text!,version,probe.Bounds,hwnd); return; }
        draft.Reset(text!); revision=version; touched=Now;
        if (opt.First && hwnd==Win.GetForegroundWindow()) Preview(probe.Bounds,hwnd);
    }

    async void Append()
    {
        if (!Active || busy || Editing) return;
        if (pending.Window != 0) { Disarm(); return; }
        busy=true;
        try
        {
            nint hwnd=Win.GetForegroundWindow();
            long ticket=epoch;
            uint version=Revision;
            if (!Win.Safe(hwnd,opt.Excluded)) return;
            await capture;
            if (!Active || ticket!=epoch || hwnd!=Win.GetForegroundWindow() || version!=Revision) return;
            if (draft.Value.Length==0 || revision!=version) { Tell("请先用 Ctrl + C 复制一段可用文字。");return; }
            var result=await Selection.Inspect(true,opt.Excluded);
            if (!Active || Editing || ticket!=epoch || hwnd!=Win.GetForegroundWindow() || version!=Revision) return;
            if (result.Blocked) {Tell("无法安全读取选区，已跳过本次追加。");return;}
            if (result.Text == null)
            {
                if (!opt.Fallback) { Tell("没有可读取的选文，本次未追加。");return; }
                pending=new(hwnd,Now+8000);
                Hide();
                bubble=new Bubble("8 秒内在此窗口按 Ctrl + C 追加",default,hwnd,
                    new Options { DismissMode=Dismiss.Manual },Disarm);
                bubble.FormClosed += (_,_)=>{watch.Stop();pending=default;};
                bubble.Show(); watch.Start();
                return;
            }
            if (!Guard.Usable(result.Text)) { Tell("文字为空、过长或可能敏感，未追加。");return; }
            Add(result.Text,version,result.Bounds,hwnd);
        }
        finally {busy=false;}
    }

    void Add(string value, uint expected, Rectangle at, nint hwnd)
    {
        string text=Join.Text(draft.Value,value,opt.Mode,opt.Mixed);
        if (Write(text,expected)) Preview(at,hwnd);
    }
    bool Write(string text,uint expected,bool undo=false)
    {
        if (!Active || !Guard.Usable(text)) {Tell("内容过长、为空或可能敏感，未写入。");return false;}
        if (!Board.Write(events.Handle,expected,text)) {Tell("剪贴板已变化或正忙，写入未完成。");return false;}
        revision=Revision; touched=Now; epoch++;
        if (undo) draft.Undo(); else draft.Commit(text);
        return true;
    }
    void Edit(Rectangle at)
    {
        if (Editing || !Active || draft.Value.Length==0) return;
        Disarm();
        uint expected=revision;
        editor=new Editor(draft.Value,at,opt.Below,value=>
        {
            if (value.Length==0) {Clear();return;}
            if (!Write(value,expected) && Active && Guard.Usable(value))
            {
                recovery=value; touched=Now;
                Tell("未覆盖新剪贴板。可从托盘取回未提交的修改。");
            }
        });
        editor.Show();
    }
    void Recover()
    {
        var value=recovery;
        uint expected=Revision;
        if (value!=null && MessageBox.Show("用未提交的修改替换当前剪贴板？","拾文",MessageBoxButtons.OKCancel)==DialogResult.OK
            && Write(value,expected)) recovery=null;
    }
    void Undo()
    {
        Disarm();
        if (draft.CanUndo && Write(draft.Previous,revision,true)) Preview(default,0);
    }
    protected override void ExitThreadCore()
    {
        exiting=true; Clear(); idle.Dispose(); watch.Dispose(); settings?.Dispose(); events.Dispose();
        icon.Visible=false; icon.Icon?.Dispose();icon.Dispose();menu.Dispose();
        base.ExitThreadCore();
    }
}
