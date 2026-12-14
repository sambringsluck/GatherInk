using System;
using System.Drawing;
using GatherInk;
#if WINDOWS
using System.Windows.Forms;
#endif

int count = 0;
void Check(bool good, string label)
{
    if (!good) throw new Exception("Failed: " + label);
    count++;
}

#if WINDOWS
var fresh = new Options();
Check(fresh.Shortcut == (Keys.Control | Keys.Alt | Keys.C), "one-handed default");
Check(Options.DefaultShortcut == fresh.Shortcut && Options.Valid(fresh.Shortcut), "restore default");
Check(Options.Describe(fresh.Shortcut) == "Ctrl + Alt + C", "default shortcut label");
Check(Options.Valid(Options.AlternateShortcut) &&
      Options.Describe(Options.AlternateShortcut) == "Ctrl + Shift + Insert", "alternative key");
Check(!Options.Valid(Keys.Control | Keys.C) && !Options.Valid(Keys.Control | Keys.V), "reserve ordinary copy and paste");
Check(Options.Valid(Keys.Control | Keys.D1) && Options.Describe(Options.LeftShortcut)=="Ctrl + 1","top row digits");
Check(Options.Valid(Keys.Alt | Keys.Q) && Options.Describe(Keys.Alt | Keys.Q)=="Alt + Q","one handed alt");
Check(Options.NativeModifiers(Options.LeftShortcut)==0x4002u && Options.NativeModifiers(Keys.Alt | Keys.Q)==0x4001u,
    "actual registration modifiers");
Check(Options.Valid(Keys.Control|Keys.NumPad1) && Options.Describe(Keys.Control|Keys.NumPad1)!="Ctrl + 1","distinguish keypad");
Check(!Options.Valid(Keys.C) && !Options.Valid(Keys.Shift|Keys.Insert) &&
      !Options.Valid(Keys.Control|Keys.Insert) && !Options.Valid(Keys.Control|Keys.X) &&
      !Options.Valid(Keys.Control|Keys.Z) && !Options.Valid(Keys.Control|Keys.Shift|Keys.V), "standard actions");
int registrations=0;
Check(fresh.ChangeShortcut(Options.LeftShortcut, _=>{registrations++;return false;}) && registrations==0,
    "paused never probes");
Check(!fresh.ActivateShortcut(_=>{registrations++;return true;}) && registrations==0,"cannot activate paused");
string encoded=System.Text.Json.JsonSerializer.Serialize(fresh);
var restored=System.Text.Json.JsonSerializer.Deserialize<Options>(encoded)!;
Check(restored.Shortcut==Options.LeftShortcut && restored.PreviousShortcut==Options.DefaultShortcut,"remember deferred");
restored.Enabled=true;
Check(restored.ActivateShortcut(k=>k==Options.DefaultShortcut) && restored.Shortcut==Options.DefaultShortcut,
    "restore previous on conflict");
Check(!restored.ChangeShortcut(Options.LeftShortcut,_=>false) && restored.Shortcut==Options.DefaultShortcut,
    "live conflict preserves original");
Check(restored.ChangeShortcut(Options.LeftShortcut,_=>true) && restored.PreviousShortcut==Keys.None,
    "live registration");
Check(!restored.ChangeShortcut(Keys.Control|Keys.C,_=>true) && restored.Shortcut==Options.LeftShortcut,"reject forbidden");
Check(Options.ProgramName(@"C:\Users\Demo\WeChat.exe")=="WeChat" &&
    Options.AppLabel("WeChat").Contains("微信") && Options.AppLabel("Custom")=="Custom.exe","application labels");
#endif

(string left, string right, string expected)[] examples = {
    ("We study", "how memory", "We study how memory"),
    ("Hello,", "world", "Hello, world"), ("Hello", "!", "Hello!"),
    ("hello,","世界","hello, 世界"), ("a", " b","a b"), ("a ", " b", "a  b"),
    ("a\t", "b", "a\tb"), ("a","　b","a　b"), ("a\r\n  ","x","a\r\n  x"),
    ("研究","方法","研究方法"), ("研究","AI","研究 AI"), ("AI","模型","AI 模型"),
    ("第","3","第 3"), ("3","章","3 章"), ("AI，","ML","AI，ML"),
    ("中文","。","中文。"), ("你好","！","你好！"), ("《","三体","《三体"),
    ("cafe\u0301","noir","cafe\u0301 noir"), ("𠮷","野","𠮷野"), ("𠮷","test","𠮷 test"),
    ("I","'m","I'm"), ("you","’re","you’re"), ("well-","being","well-being"),
    ("U.","S.","U.S."), ("e.","g.","e.g."), ("e.g.","data","e.g. data"),
    ("Dr.","Xu","Dr. Xu"), ("3.","14","3.14"), ("12:","30","12:30"), ("1,","234","1,234"),
    ("5","%","5%"), ("70%","of","70% of"), ("x",")","x)"), ("(","x","(x"),
    ("see","(A)","see (A)"), ("[","x","[x"), ("x","]","x]"),
    ("👩‍","💻","👩‍💻"), ("👍","🏽","👍🏽"), ("中","❤️","中❤️"),
    ("https://a.test","https://b.test","https://a.test\r\nhttps://b.test"),
    ("https://a.test/","dir","https://a.test/dir"), ("https://a.test","/dir","https://a.test/dir"),
    ("https://","a.test","https://a.test"), ("https://a.test","is up","https://a.test is up"),
    ("Hello","Hello","Hello Hello"), ("","x","x"), ("y","","y")
};
foreach (var (a,b,expected) in examples)
    Check(Join.Text(a,b)==expected, a+" / "+b);
Check(Join.Text("AI","中文",Separator.Smart,false)=="AI中文","mixed off");
Check(Join.Text("a","b",Separator.Raw)=="ab","raw");
Check(Join.Text("a","b",Separator.Comma)=="a, b","comma");
Check(Join.Text("一","二",Separator.Space)=="一 二","space");
Check(Join.Text("a","b",Separator.Line)=="a\r\nb","line");
Check(Join.Text("a\n","b",Separator.Line)=="a\nb","no double line");
Check(Join.Text("a\r\n","b",Separator.Blank)=="a\r\n\r\nb","blank line");
Check(Join.Text("a\n","\nb",Separator.Blank)=="a\n\nb","existing blank");
string[] samples={"", "a", "word", "中文", "🚀", "\n", "\r\n", "\t", "，", "https://a.test"," ", "e\u0301", "𠮷", "3."};
foreach (var mode in Enum.GetValues<Separator>())
foreach (bool mixed in new[]{true,false})
foreach (var a in samples)
foreach (var b in samples)
{
    string s=Join.Text(a,b,mode,mixed);
    Check(s.Length >= a.Length + b.Length && s.StartsWith(a,StringComparison.Ordinal) && s.EndsWith(b,StringComparison.Ordinal), "preserve");
}
var draft=new Draft();
draft.Reset("A"); draft.Commit("A B");draft.Commit("edited");draft.Undo();
Check(draft.Value=="A B" && draft.Previous=="A","undo edit");
draft.Undo(); Check(draft.Value=="A" && !draft.CanUndo,"undo append");
draft.Commit("A C"); draft.Reset("D");
Check(draft.Value=="D" && !draft.CanUndo,"new copy clears history");
Check(Guard.Blocked("KeePassXC","") && Guard.Blocked("1Password",""),"password tools");
Check(Guard.Blocked("word","Chrome, WORD.exe") && !Guard.Blocked("wordpad","word"),"custom exclusions");
Check(!Guard.Usable("123456") && !Guard.Usable("\ud800") && !Guard.Usable("123\0abc"),"invalid and sensitive");
Check(Guard.Usable("👋🌱") && !Guard.Usable(new string('a',Draft.Limit+1)),"length limit");
var pending=new PendingCopy(12,900);
Check(pending.Accepts(12,400) && !pending.Accepts(23,400) && !pending.Accepts(12,901),"same window and expiry");
Rectangle a1=new(300,150,40,20), b1=new(160,80,290,40);
Check(Hover.Near(a1,b1,new Point(320,140),9),"selection to bubble corridor");
Check(Hover.Near(a1,b1,new Point(165,85),9),"inside preview");
Check(!Hover.Near(a1,b1,new Point(2,405),9),"leave");
Check(Hover.Approaching(b1, new Point(820,410),new Point(605,237)), "distant pointer approaches");
Check(!Hover.Approaching(b1,new Point(605,237),new Point(820,410)), "pointer moves away");
Check(!Hover.Approaching(b1,new Point(500,170),new Point(500,170)), "stationary outside");
Console.WriteLine($"Passed {count} checks");
