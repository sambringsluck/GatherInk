using System;
using System.Drawing;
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
    public void Status(bool enabled) { pause.Text = enabled ? "暂停拾文" : "启用拾文"; }

    public Settings(Options opt, Func<Keys,bool> bind, Action update, Action toggle, Action clear)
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
        TextAt(keys,"普通复制     Ctrl + C                         粘贴合稿     Ctrl + V",0,54,444,36,true);
        TextAt(keys,"追加选文",0,110,100,34);
        var box=new TextBox { ReadOnly=true, BackColor=Soft, Bounds=new(116,114,326,36), Text=Options.Describe(opt.Shortcut),
            AccessibleName="按下新的追加快捷键" };
        keys.Controls.Add(box);
        var hint=TextAt(keys,"点击上方输入框，再按 Ctrl 配合 Shift 或 Alt 和字母、数字、Insert 或加号键。",0,191,444,64,true);
        void SetKey(Keys value)
        {
            if (!Options.Valid(value)) { hint.Text="请使用 Ctrl 和 Shift 或 Alt，再加一个字母、数字、Insert 或加号键。";return; }
            if (!bind(value)) {hint.Text="快捷键已被占用，保留原设置。请试用其他组合。";return;}
            box.Text=Options.Describe(value);
            hint.Text="已保存。请在常用应用中测试，注册成功仍可能与应用内快捷键冲突。";
        }
        box.KeyDown += (_,e)=>
        {
            if (e.KeyCode is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.Tab) return;
            e.SuppressKeyPress=true; SetKey(e.KeyData);
        };
        Btn(keys,"恢复默认",116,150,142,()=>SetKey(Options.DefaultShortcut));
        Btn(keys,Options.Describe(Options.AlternateShortcut),269,150,173,()=>SetKey(Options.AlternateShortcut));
        TextAt(keys,"默认组合 Ctrl + Alt + C 可用左手操作。若与 Word 复制格式或 AltGr 输入冲突，请改键。",0,248,444,46,true);
        Check(keys,"无法取得选区时，提示在 8 秒内手动复制追加",305,opt.Fallback,x=>opt.Fallback=x);

        var join=panels[2];
        var output=TextAt(join,"",0,220,444,106); output.BackColor=Soft;output.Padding=new Padding(12,0,12,0);
        void Preview() => output.Text=Join.Text("研究", "AI",opt.Mode,opt.Mixed);
        Choice(join,"追加时的分隔方式",62,new[]{"智能间距","直接相连","空格","换行","空一行","英文逗号"},
            (int)opt.Mode,x=>{opt.Mode=(Separator)x;Preview();});
        Check(join,"智能间距下，在中文与英文、数字之间补空格",117,opt.Mixed,x=>{opt.Mixed=x;Preview();});
        TextAt(join,"预览    “研究” 加上 “AI”",0,174,444,34,true); Preview();
        TextAt(join,"更改分隔方式只影响之后的追加。",0,333,444,40,true);

        var privacy=panels[3];
        Check(privacy,"隐藏浮窗正文，点击后查看",56,opt.Mask,x=>opt.Mask=x);
        TextAt(privacy,"额外排除的程序名，用逗号分隔",0,109,444,31);
        var excluded=new TextBox { Bounds=new(0,148,444,34), Text=opt.Excluded, PlaceholderText="例如  WeChat.exe, Teams.exe", AccessibleName="排除的程序" };
        privacy.Controls.Add(excluded);
        excluded.TextChanged += (_,_)=>{ opt.Excluded=excluded.Text;update(); };
        TextAt(privacy,"启用后，拾文读取新复制的文字和主动追加的选文。仅在内存暂存，默认跳过常用密码管理器。无法识别所有敏感内容。系统和其他应用仍可能保留剪贴板副本。",0,190,444,92,true);
        Btn(privacy,"清空当前暂存稿",0,303,166,clear);
        TextAt(privacy,"保留系统剪贴板原文",178,303,266,36,true);
        SelectPage(0);
    }
}
