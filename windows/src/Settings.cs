using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GatherInk;

internal sealed class Settings : Form
{
    internal static readonly Color Green = Color.FromArgb(0,109,89);
    internal static readonly Color Ink = Color.FromArgb(24,46,48);
    static readonly Color Mint = Color.FromArgb(226,243,238);
    static readonly Color Soft = Color.FromArgb(244,247,246);
    static readonly Color Muted = Color.FromArgb(90,110,109);
    readonly Panel[] panels = new Panel[4];
    readonly Button[] nav = new Button[4];
    readonly Button pause;
    Action? refreshKeys;
    public void Status(bool enabled)
    {
        pause.Text = enabled ? "暂停拾文" : "启用拾文";
        refreshKeys?.Invoke();
    }

    sealed class Recorder : Button
    {
        internal Func<Keys,bool>? CaptureKey;
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (CaptureKey?.Invoke(keyData) == true) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    public Settings(Options opt, Func<Keys,ShortcutResult> bind, Action update, Action toggle, Action clear)
    {
        Text = "GatherInk 拾文设置";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Microsoft YaHei UI", 9.5f);
        ForeColor = Ink;
        BackColor = Color.White;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        ClientSize = new(680, 420);
        var rail = new Panel { Bounds = new(0,0,166,420), BackColor = Soft };
        Controls.Add(rail);
        Label TextAt(Control parent,string text,int x,int y,int width,int height, bool secondary = false)
        {
            var label = new Label { Text=text, Bounds =new(x,y,width,height), TextAlign=ContentAlignment.MiddleLeft,
                UseMnemonic=false, ForeColor = secondary ? Muted : Ink };
            parent.Controls.Add(label);
            return label;
        }
        Button Btn(Control parent,string text,int x,int y,int width,Action act)
        {
            var bt = new Button{Text=text, Bounds=new(x,y,width,36), FlatStyle=FlatStyle.Flat,
                BackColor=Mint, ForeColor=Green, Cursor=Cursors.Hand};
            bt.FlatAppearance.BorderSize = 0;
            bt.Click += (_,_) => act();
            parent.Controls.Add(bt);
            return bt;
        }
        void Check(Control p, string label, int y, bool initial, Action<bool> assign)
        {
            var check = new CheckBox { Text=label, Bounds=new(0,y,438,36), Checked=initial };
            check.CheckedChanged += (_,_)=>{ assign(check.Checked); update(); };
            p.Controls.Add(check);
        }
        void Choice(Control p,string caption,int y,string[] values,int selected,Action<int> assign)
        {
            TextAt(p,caption,0,y,220,34);
            var c = new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList, Bounds=new(246,y+3,198,34),
                AccessibleName=caption };
            c.Items.AddRange(values); c.SelectedIndex=selected;
            c.SelectedIndexChanged += (_,_)=>{assign(c.SelectedIndex);update();};
            p.Controls.Add(c);
        }
        void SelectPage(int n)
        {
            for(int i=0;i<4;i++) { panels[i].Visible=i==n; nav[i].BackColor=i==n?Mint:Soft; nav[i].ForeColor=i==n?Green:Ink; }
        }
        var logo = TextAt(rail, "GatherInk",20,21,142,34); logo.Font=new Font("Segoe UI",15,FontStyle.Bold); logo.ForeColor=Green;
        TextAt(rail,"拾文设置",22,55,128,23,true);
        string[] sections={"浮窗","快捷键","拼接","隐私"};
        for(int i=0;i<4;i++)
        {
            int n=i;
            nav[i]=Btn(rail,"   "+sections[i],12,103+45*i,142,()=>SelectPage(n));
            nav[i].TextAlign=ContentAlignment.MiddleLeft;
            panels[i]=new Panel {Bounds=new(200,21,449,380)};
            Controls.Add(panels[i]);
            TextAt(panels[i],sections[i],0,0,440,44).Font=new Font(Font.FontFamily,14,FontStyle.Bold);
        }
        pause = Btn(rail,"",13,361,140,toggle);
        Status(opt.Enabled);
        var look=panels[0];
        var sample=Btn(look,"Every word matters.     点击预览浮窗",0,60,444,()=>{});
        Bubble? demo=null;
        sample.Click += (_,_) =>
        {
            demo?.Close();
            var rect = sample.RectangleToScreen(sample.ClientRectangle);
            demo = new Bubble("Every word",rect,Handle,opt,()=>{});
            demo.Show();
        };
        FormClosed += (_,_) => demo?.Close();
        Check(look,"首次复制时显示浮窗",117,opt.First,x=>opt.First=x);
        Choice(look,"自动收起",169,new[]{"鼠标移开","停留 5 秒","手动关闭"},(int)opt.DismissMode,x=>opt.DismissMode=(Dismiss)x);
        Choice(look,"优先位置",222,new[]{"选区上方","选区下方"},opt.Below?1:0,x=>opt.Below=x==1);
        TextAt(look,"鼠标从选区移向输入框时保持显示，离开后收起。点击文字编辑，回车保存，Shift + 回车换行，Esc 取消。",0,274,444,76,true);

        var keys=panels[1];
        TextAt(keys,"普通复制     Ctrl + C                         粘贴合稿     Ctrl + V",0,46,444,32,true);
        TextAt(keys,"追加选文",0,89,88,36);
        var box=TextAt(keys,Options.Describe(opt.Shortcut),90,89,244,36);
        box.BackColor=Soft; box.Padding=new Padding(8,0,8,0);box.Cursor=Cursors.Hand;
        var record=new Recorder { Text="录制", Bounds=new(344,89,100,36), FlatStyle=FlatStyle.Flat,
            BackColor=Mint, ForeColor=Green, Cursor=Cursors.Hand, AccessibleName="录制新的追加键" };
        record.FlatAppearance.BorderSize=0;
        keys.Controls.Add(record);
        const string guide="点“录制”，按 Ctrl 或 Alt 搭配字母、数字等，可再加 Shift。回车保存，Esc 取消。";
        var hint=TextAt(keys,guide,0,131,444,54,true);
        Keys candidate=Keys.None;
        void ResetRecorder(string message)
        {
            candidate=Keys.None;
            record.CaptureKey=null;
            record.Text="录制";
            box.Text=Options.Describe(opt.Shortcut);
            hint.Text=message;
        }
        refreshKeys=()=>ResetRecorder(opt.Enabled ? guide : "暂停中。可先保存组合，启用拾文后检查是否冲突。");
        refreshKeys();
        void SetKey(Keys value)
        {
            var result=bind(value);
            ResetRecorder(result switch
            {
                ShortcutResult.Conflict=>"无法注册这个组合，已保留原设置。请试用其他组合。",
                ShortcutResult.Temporary=>"无法写入偏好文件。此次改动仅在当前会话中保留。",
                ShortcutResult.Deferred=>"已保存，当前仍暂停。启用后检查冲突，如有冲突将尝试恢复原键。",
                _=>"已保存。请在常用应用中试按，系统无法检测所有应用内冲突。"
            });
        }
        void BeginRecording()
        {
            record.Focus();
            candidate=Keys.None;
            record.Text="取消";
            box.Text="请按下新组合…";
            hint.Text="可用 Ctrl + 1、Alt + Q 或 Ctrl + Shift + A 等。按 Esc 取消。";
            record.CaptureKey=data=>
            {
                var code=data & Keys.KeyCode;
                if (code==Keys.Escape) { ResetRecorder("已取消，原快捷键不变。"); return true; }
                if (code==Keys.Tab || data==(Keys.Alt | Keys.F4)) { ResetRecorder(guide);return false; }
                if (code is Keys.ControlKey or Keys.Menu or Keys.ShiftKey) return true;
                if (data==Keys.Enter && candidate!=Keys.None) { SetKey(candidate);return true; }
                if (!Options.Valid(data))
                {
                    candidate=Keys.None; record.Text="取消"; box.Text="请换一个组合…";
                    hint.Text="请加 Ctrl 或 Alt。复制、粘贴、剪切、撤销等常用组合已保留。";
                    return true;
                }
                candidate=data;
                box.Text=Options.Describe(data);
                record.Text="保存";
                hint.Text="按回车或点“保存”使用此组合。Esc 取消，也可以直接重录。";
                return true;
            };
        }
        record.Click+=(_,_)=>{
            if (record.CaptureKey==null) BeginRecording();
            else if (candidate!=Keys.None) SetKey(candidate);
            else ResetRecorder(guide);
        };
        record.LostFocus+=(_,_)=>{ if (record.CaptureKey!=null) ResetRecorder(guide); };
        Deactivate+=(_,_)=>{ if (record.CaptureKey!=null) ResetRecorder(guide); };
        box.Click+=(_,_)=>BeginRecording();
        Btn(keys,"恢复默认",0,198,110,()=>SetKey(Options.DefaultShortcut));
        Btn(keys,Options.Describe(Options.LeftShortcut),120,198,126,()=>SetKey(Options.LeftShortcut));
        Btn(keys,Options.Describe(Options.AlternateShortcut),256,198,188,()=>SetKey(Options.AlternateShortcut));
        TextAt(keys,"默认 Ctrl + Alt + C 可能影响 Word 复制格式或 AltGr。Ctrl + 1 在浏览器通常会切到首个标签页。",0,241,444,66,true);
        Check(keys,"无法取得选区时，提示在 8 秒内手动复制追加",319,opt.Fallback,x=>opt.Fallback=x);

        var join=panels[2];
        var output=TextAt(join,"",0,220,444,106); output.BackColor=Soft;output.Padding=new Padding(12,0,12,0);
        void Preview() => output.Text=Join.Text("研究", "AI",opt.Mode,opt.Mixed);
        Choice(join,"追加时的分隔方式",62,new[]{"智能间距","直接相连","空格","换行","空一行","英文逗号"},
            (int)opt.Mode,x=>{opt.Mode=(Separator)x;Preview();});
        Check(join,"智能间距下，在中文与英文、数字之间补空格",117,opt.Mixed,x=>{opt.Mixed=x;Preview();});
        TextAt(join,"预览    “研究” 加上 “AI”",0,174,444,34,true); Preview();
        TextAt(join,"更改分隔方式只影响之后的追加。",0,333,444,40,true);

        var privacy=panels[3];
        Check(privacy,"浮窗隐藏文字，点开才显示",42,opt.Mask,x=>opt.Mask=x);
        TextAt(privacy,"忽略这些应用的复制",0,83,215,30);
        var excluded=new ListBox { Bounds=new(0,118,444,76), AccessibleName="已忽略的应用",
            IntegralHeight=false, BorderStyle=BorderStyle.FixedSingle };
        privacy.Controls.Add(excluded);
        var names=opt.Excluded.Split(new[]{',',';','，','；','\r','\n'},
            StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)
            .Select(Options.ProgramName).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var manual=new TextBox { Bounds=new(0,202,315,32), PlaceholderText="也可输入程序名，如 WeChat.exe", AccessibleName="程序名" };
        privacy.Controls.Add(manual);
        Button? remove=null;
        void FillApps()
        {
            excluded.Items.Clear();
            foreach(string name in names) excluded.Items.Add(Options.AppLabel(name));
            if (names.Count==0) excluded.Items.Add("尚未添加其他应用");
            excluded.Enabled=names.Count>0;
            if (names.Count>0) excluded.SelectedIndex=names.Count-1;
            if (remove!=null) remove.Enabled=names.Count>0;
        }
        void SaveApps()
        {
            opt.Excluded=string.Join(", ",names);
            FillApps();update();
        }
        void AddApp(string name)
        {
            string id=Options.ProgramName(name);
            if (id.Length==0) {manual.Focus();return;}
            if (!names.Contains(id,StringComparer.OrdinalIgnoreCase)) names.Add(id);
            manual.Clear();SaveApps();
        }
        Btn(privacy,"选择应用…",220,80,120,()=>
        {
            using var picker=new OpenFileDialog {Title="选择要忽略的应用",Filter="应用程序 (*.exe)|*.exe",
                CheckFileExists=true, Multiselect=false, RestoreDirectory=true };
            if (picker.ShowDialog(this)==DialogResult.OK) AddApp(picker.SafeFileName);
        });
        remove=Btn(privacy,"移除",350,80,94,()=>
        {
            if (excluded.SelectedIndex<0 || names.Count==0) return;
            names.RemoveAt(excluded.SelectedIndex);
            SaveApps();
        });
        Btn(privacy,"添加",327,198,117,()=>AddApp(manual.Text));
        manual.KeyDown+=(_,e)=>{if (e.KeyCode==Keys.Enter) { e.SuppressKeyPress=true;AddApp(manual.Text); }};
        FillApps();
        TextAt(privacy,"自动跳过常见密码管理器，无法识别全部敏感信息。处理机密资料时可暂停。锁屏或闲置约 10 分钟后清空本地暂存。",0,238,444,73,true);
        Btn(privacy,"清空暂存",0,329,122,()=>
        {
            if (MessageBox.Show(this,"清除拾文里的文字、撤销记录和未保存的修改？系统剪贴板会保留，仍可按 Ctrl + V 粘贴。",
                "清空暂存", MessageBoxButtons.OKCancel, MessageBoxIcon.Question)==DialogResult.OK) clear();
        });
        TextAt(privacy,"只清除拾文里的文字，仍可正常粘贴。",137,329,307,36,true);
        SelectPage(0);
    }
}
