import AppKit
import SwiftUI
import Carbon.HIToolbox

final class Options: ObservableObject {
    private let db: UserDefaults
    var register:((Shortcut)->Bool)?
    var recordExisting:(()->Void)?
    @Published private(set) var shortcut:Shortcut
    @Published var keyError=false
    @Published var first:Bool { didSet{db.set(first,forKey:"first")} }
    @Published var mask:Bool { didSet{db.set(mask,forKey:"mask")} }
    @Published var mixed:Bool { didSet{db.set(mixed,forKey:"mixed")} }
    @Published var grammar:Bool { didSet{db.set(grammar,forKey:"grammar")} }
    @Published var closeMode:Int { didSet{db.set(closeMode,forKey:"closeMode")} }
    @Published var below:Bool { didSet{db.set(below,forKey:"below")} }
    @Published var join:Int { didSet{db.set(join,forKey:"join")} }
    @Published var ignored:String { didSet{db.set(ignored,forKey:"ignored")} }
    @Published var keyStatus = ""
    @Published var enabled:Bool { didSet{db.set(enabled,forKey:"enabled")} }
    var style:Join { Join(rawValue:join) ?? .smart }
    @discardableResult func choose(_ candidate:Shortcut) -> Bool {
        if candidate != .menu, let issue=candidate.problem {
            keyError=true;keyStatus=issue;return false
        }
        if let register=register, !register(candidate) {
            keyError=true;keyStatus="这个组合已被占用，原设置未改变。请换一个。";return false
        }
        shortcut=candidate
        db.set(["code":candidate.code,"flags":candidate.flags],forKey:"appendShortcut")
        keyError=false;keyStatus=enabled ? candidate.hint : "已保存，恢复拾文后生效。"
        return true
    }
    @discardableResult func addIgnored(_ identifier:String)->Bool {
        guard !identifier.isEmpty,!identifier.contains(","),!identifier.contains("，"),!excludes(identifier) else{return false}
        ignored=(SkippedApp.parse(ignored)+[identifier]).joined(separator:", ")
        return true
    }
    func removeIgnored(_ identifier:String) {
        ignored=SkippedApp.parse(ignored).filter{$0.lowercased() != identifier.lowercased()}.joined(separator:", ")
    }
    func excludes(_ id:String?) -> Bool {
        guard let id=id?.lowercased() else {return true}
        return ["1password","bitwarden","keepass","keychainaccess","com.apple.passwords","lastpass","dashlane","strongbox","enpass"].contains(where:id.contains) || SkippedApp.parse(ignored).contains{$0.lowercased()==id}
    }
    init(_ store:UserDefaults = .standard) {
        db=store
        store.register(defaults:["first":true,"mixed":true,"enabled":false,"ignored":"com.apple.Terminal, com.googlecode.iterm2"])
        first=store.bool(forKey:"first");mask=store.bool(forKey:"mask");mixed=store.bool(forKey:"mixed")
        grammar=store.bool(forKey:"grammar");closeMode=store.integer(forKey:"closeMode");below=store.bool(forKey:"below")
        join=store.integer(forKey:"join");shortcut=Shortcut.load(store);ignored=store.string(forKey:"ignored") ?? "";enabled=store.bool(forKey:"enabled")
    }
    func defaults() {first=true;mask=false;mixed=true;grammar=false;closeMode=0;below=false;join=0;choose(Shortcut.presets[0])}
}

struct Preferences: View {
    @ObservedObject var prefs:Options
    let forget:()->Void
    @State private var pane=0
    @State private var preview=true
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
                Button {prefs.defaults();preview=true} label:{Label("恢复默认设置",systemImage:"arrow.counterclockwise")}.buttonStyle(.plain).foregroundStyle(.secondary)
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
                    ShortcutSettings(prefs:prefs)
                case 2:
                    Picker("分隔方式",selection:$prefs.join){ForEach(Join.allCases,id:\.rawValue){v in Text(v.name).tag(v.rawValue)}}
                    Toggle("中英文之间补空格",isOn:$prefs.mixed).disabled(prefs.join != 0)
                    Text(prefs.style.combine("研究","AI models",mixed:prefs.mixed)).frame(maxWidth:.infinity,alignment:.leading).padding(14).background(brand.opacity(0.09),in:RoundedRectangle(cornerRadius:9))
                    Text("只影响之后的追加。手动修改过的文字会原样保留。").foregroundStyle(.secondary)
                    Divider()
                    Toggle("编辑时使用系统拼写和语法检查",isOn:$prefs.grammar)
                    Text("由 macOS 提供标记，语言和可用性取决于系统设置。不会自动替换原文。").foregroundStyle(.secondary)
                default:
                    PrivacySettings(prefs:prefs,forget:forget)
                }
                Spacer(minLength:0)
            }.padding(24).frame(maxWidth:.infinity,alignment:.topLeading)
        }.frame(width:700,height:492).toggleStyle(.switch).tint(brand)
    }
}
