import AppKit
import SwiftUI
import Carbon.HIToolbox

final class Options: ObservableObject {
    private let db: UserDefaults
    var changed:(()->Void)?
    @Published var first:Bool { didSet{db.set(first,forKey:"first")} }
    @Published var mask:Bool { didSet{db.set(mask,forKey:"mask")} }
    @Published var mixed:Bool { didSet{db.set(mixed,forKey:"mixed")} }
    @Published var grammar:Bool { didSet{db.set(grammar,forKey:"grammar")} }
    @Published var closeMode:Int { didSet{db.set(closeMode,forKey:"closeMode")} }
    @Published var below:Bool { didSet{db.set(below,forKey:"below")} }
    @Published var join:Int { didSet{db.set(join,forKey:"join")} }
    @Published var key:Int { didSet{db.set(key,forKey:"key");changed?()} }
    @Published var ignored:String { didSet{db.set(ignored,forKey:"ignored")} }
    @Published var keyStatus = ""
    @Published var enabled:Bool { didSet{db.set(enabled,forKey:"enabled")} }
    var style:Join { Join(rawValue:join) ?? .smart }
    static let keys = ["⌘ ⇧ C","⌘ 1","⌃ ⌘ C","⌘ +","仅用菜单","⌃ ⌥ C"]
    static let hints = ["左手拇指按 ⌘，小指按 ⇧，食指按 C。会占用检查元素等快捷键。","会占用浏览器切到第一个标签页的快捷键。","保留浏览器的标签切换和检查元素快捷键。","使用美式键盘的 ⌘ ⇧ =，会占用放大。","通过菜单栏追加。","可能与旁白快捷键冲突。"]
    var keys:[String] { Self.keys }
    func excludes(_ id:String?) -> Bool {
        guard let id=id?.lowercased() else {return true}
        return ["1password","bitwarden","keepass","keychainaccess","com.apple.passwords","lastpass","dashlane","strongbox","enpass"].contains(where:id.contains) || ignored.lowercased().split(separator:",").contains(where:{ $0.trimmingCharacters(in:.whitespaces)==id })
    }
    init(_ store:UserDefaults = .standard) {
        db=store
        store.register(defaults:["first":true,"mixed":true,"enabled":false,"ignored":"com.apple.Terminal, com.googlecode.iterm2"])
        first=store.bool(forKey:"first");mask=store.bool(forKey:"mask");mixed=store.bool(forKey:"mixed")
        grammar=store.bool(forKey:"grammar");closeMode=store.integer(forKey:"closeMode");below=store.bool(forKey:"below")
        join=store.integer(forKey:"join");let choice=store.integer(forKey:"key");key=Self.keys.indices.contains(choice) ? choice:4;ignored=store.string(forKey:"ignored") ?? "";enabled=store.bool(forKey:"enabled")
    }
    func defaults() {first=true;mask=false;mixed=true;grammar=false;closeMode=0;below=false;join=0;key=0}
}

struct Preferences: View {
    @ObservedObject var prefs:Options
    let forget:()->Void
    @State private var pane=0
    @State private var preview=true
    @State private var confirm=false
    private let list=["浮窗","快捷键","拼接","隐私"]
    private let symbols=["rectangle.on.rectangle","keyboard","text.alignleft","lock"]
    private let brand=Color(red:0.01,green:0.47,blue:0.39)
    var body: some View {
        HStack(spacing:0) {
            VStack(alignment:.leading,spacing:6) {
                HStack { Image(systemName:"text.badge.plus").foregroundStyle(.white).font(.system(size:19)).frame(width:36,height:36).background(brand,in:RoundedRectangle(cornerRadius:10))
                    VStack(alignment:.leading) {Text("GatherInk").font(.headline); Text("拾文设置").font(.caption).foregroundStyle(.secondary)} }.padding(.bottom,20)
                ForEach(list.indices,id:\.self) { i in
                    Button {pane=i} label:{HStack(spacing:12){ Image(systemName:symbols[i]).frame(width:18);Text(list[i]);Spacer() }.padding(9).contentShape(Rectangle())}
                    .buttonStyle(.plain).background(pane==i ? brand.opacity(0.14) : Color.clear,in:RoundedRectangle(cornerRadius:8))
                }
                Spacer()
                Button {prefs.defaults();preview=true} label:{Label("恢复交互默认值",systemImage:"arrow.counterclockwise")}.buttonStyle(.plain).foregroundStyle(.secondary)
            }.padding(16).frame(width:173).background(.quaternary.opacity(0.45))
            Divider()
            VStack(alignment:.leading,spacing:16) {
                Text(list[pane]).font(.title2.bold())
                switch pane {
                case 0:
                    ZStack {
                        HStack(spacing:5) {Text("Every");Button("word"){preview=true}.buttonStyle(.plain).padding(3).background(brand.opacity(0.19)); Text("matters.")}.font(.system(size:18,design:.serif)).offset(y:prefs.below ? -23:23)
                        if preview {HStack{Text(prefs.mask ? "已复制" : "Every word");Spacer(); Button{preview=false}label:{Image(systemName:"xmark")}.buttonStyle(.plain)}.padding(9).frame(width:176).background(.background,in:RoundedRectangle(cornerRadius:9)).shadow(color:.black.opacity(0.12),radius:5,y:2).offset(y:prefs.below ? 21:-21)}
                    }.frame(maxWidth:.infinity,minHeight:110).background(brand.opacity(0.075),in:RoundedRectangle(cornerRadius:10)).onHover{isIn in if prefs.closeMode==0 {preview=isIn}}
                    Toggle("首次复制时显示浮窗",isOn:$prefs.first)
                    Divider()
                    Picker("自动收起",selection:$prefs.closeMode){Text("鼠标移开").tag(0);Text("停留 5 秒").tag(1);Text("手动关闭").tag(2)}
                    Picker("优先位置",selection:$prefs.below){Text("选区上方").tag(false);Text("选区下方").tag(true)}
                    Text("点击文字开始编辑。移开鼠标只收起预览，内容仍可继续追加或粘贴。").foregroundStyle(.secondary)
                case 1:
                    LabeledContent("普通复制",value:"⌘ C")
                    Picker("追加选文",selection:$prefs.key){ForEach(prefs.keys.indices,id:\.self){i in Text(prefs.keys[i]).tag(i)}}
                    LabeledContent("粘贴合稿",value:"⌘ V")
                    Text(prefs.keyStatus).fixedSize(horizontal:false,vertical:true).foregroundStyle(.secondary)
                    Divider()
                    Text("直接获取选区需要来源应用支持辅助功能。未授权或没有取到选文时，按提示在同一个应用内再复制一次。").fixedSize(horizontal:false,vertical:true)
                    Button("打开系统辅助功能设置"){if let u=URL(string:"x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility"){NSWorkspace.shared.open(u)}}
                case 2:
                    Picker("分隔方式",selection:$prefs.join){ForEach(Join.allCases,id:\.rawValue){v in Text(v.name).tag(v.rawValue)}}
                    Toggle("中英文之间补空格",isOn:$prefs.mixed).disabled(prefs.join != 0)
                    Text(prefs.style.combine("研究","AI models",mixed:prefs.mixed)).frame(maxWidth:.infinity,alignment:.leading).padding(14).background(brand.opacity(0.09),in:RoundedRectangle(cornerRadius:9))
                    Text("只影响之后的追加。手动修改过的文字会原样保留。").foregroundStyle(.secondary)
                    Divider()
                    Toggle("编辑时使用系统拼写和语法检查",isOn:$prefs.grammar)
                    Text("由 macOS 提供标记，语言和可用性取决于系统设置。不会自动替换原文。").foregroundStyle(.secondary)
                default:
                    Toggle("隐藏预览正文，点击后再查看",isOn:$prefs.mask)
                    Text("忽略这些应用的复制（Bundle ID，以英文逗号分隔）").fixedSize(horizontal:false,vertical:true)
                    TextField("com.apple.Terminal",text:$prefs.ignored)
                    Text("自动跳过常见密码管理器和标记为机密的剪贴板项，无法识别所有隐私内容。应用不保存历史到磁盘。锁屏、退出或闲置 10 分钟后丢弃本地稿，系统剪贴板可能仍有副本。").fixedSize(horizontal:false,vertical:true).foregroundStyle(.secondary)
                    Button("忘记本地暂存稿",role:.destructive){confirm=true}.alert("忘记本地暂存稿？",isPresented:$confirm){Button("取消",role:.cancel){};Button("忘记",role:.destructive){forget()}}message:{Text("保留系统剪贴板内容。")}
                }
                Spacer(minLength:0)
            }.padding(24).frame(maxWidth:.infinity,alignment:.topLeading)
        }.frame(width:690,height:455).toggleStyle(.switch).tint(brand)
    }
}
