import AppKit
import Carbon.HIToolbox
import SwiftUI

struct Shortcut: Equatable, Hashable {
    let code: Int
    let flags: Int
    init(_ code:Int,_ flags:Int) { self.code=code; self.flags=flags }

    static let menu = Shortcut(0,0)
    static let presets: [Shortcut] = [
        .init(kVK_ANSI_C,cmdKey|shiftKey), .init(kVK_ANSI_1,cmdKey),
        .init(kVK_ANSI_C,controlKey|cmdKey), .init(kVK_ANSI_Equal,cmdKey|shiftKey),
        .menu, .init(kVK_ANSI_C,controlKey|optionKey)
    ]
    static let names: [Int:String] = [
        0:"A",1:"S",2:"D",3:"F",4:"H",5:"G",6:"Z",7:"X",8:"C",9:"V",11:"B",
        12:"Q",13:"W",14:"E",15:"R",16:"Y",17:"T",18:"1",19:"2",20:"3",21:"4",
        22:"6",23:"5",24:"=",25:"9",26:"7",27:"−",28:"8",29:"0",30:"]",31:"O",
        32:"U",33:"[",34:"I",35:"P",37:"L",38:"J",39:"'",40:"K",41:";",42:"\\",
        43:",",44:"/",45:"N",46:"M",47:".",50:"`",65:"数字键盘 .",67:"数字键盘 *",
        69:"数字键盘 +",75:"数字键盘 /",78:"数字键盘 −",81:"数字键盘 =",
        82:"数字键盘 0",83:"数字键盘 1",84:"数字键盘 2",85:"数字键盘 3",86:"数字键盘 4",
        87:"数字键盘 5",88:"数字键盘 6",89:"数字键盘 7",91:"数字键盘 8",92:"数字键盘 9",
        122:"F1",120:"F2",99:"F3",118:"F4",96:"F5",97:"F6",98:"F7",100:"F8",101:"F9",
        109:"F10",103:"F11",111:"F12",105:"F13",107:"F14",113:"F15",106:"F16",
        64:"F17",79:"F18",80:"F19",90:"F20"
    ]
    init(event: NSEvent) {
        var m=0
        if event.modifierFlags.contains(.command) {m |= cmdKey}
        if event.modifierFlags.contains(.control) {m |= controlKey}
        if event.modifierFlags.contains(.option) {m |= optionKey}
        if event.modifierFlags.contains(.shift) {m |= shiftKey}
        self.init(Int(event.keyCode),m)
    }
    var problem: String? {
        guard let symbol=Self.names[code], flags & ~(cmdKey|optionKey|controlKey|shiftKey) == 0 else {
            return "请选择字母、数字、标点或功能键。"
        }
        if flags & (cmdKey|optionKey|controlKey) == 0 {
            return "请同时按住 ⌘、⌃ 或 ⌥ 中的至少一个。"
        }
        if flags == cmdKey && ["C","V","X","A","Z","Q","W","S","H","M",","].contains(symbol)
            || flags == cmdKey|shiftKey && ["Z","Q","V"].contains(symbol)
            || flags == cmdKey|optionKey|shiftKey && symbol == "V" {
            return "这个组合用于常用编辑或窗口操作，请换一个。"
        }
        return nil
    }
    var label: String {
        if self == .menu {return "仅用菜单"}
        if self == Self.presets[3] {return "⌘ +"}
        let glyphs = [(controlKey,"⌃"),(optionKey,"⌥"),(cmdKey,"⌘"),(shiftKey,"⇧")]
        return (glyphs.compactMap { flags & $0.0 != 0 ? $0.1 : nil } + [Self.names[code] ?? "?"]).joined(separator:" ")
    }
    var hint:String {
        if self == Self.presets[0] {return "左手按住 ⌘，追加时多按一个 ⇧。可能会占用浏览器的检查工具。"}
        if self == Self.presets[3] {return "美式键盘上按 ⌘ ⇧ =。可能会占用页面放大。"}
        if self == .menu {return "从菜单栏选择「追加选中文字」，不占用快捷键。"}
        if flags == cmdKey,let digit=Self.names[code],Int(digit) != nil {
            return "可能会占用浏览器切换标签页或缩放的快捷键。"
        }
        if flags == controlKey|optionKey {return "可能会占用旁白快捷键。"}
        return "这是全局快捷键，可能会取代其他应用中的同名操作。"
    }
    static func load(_ store:UserDefaults) -> Shortcut {
        if let record=store.dictionary(forKey:"appendShortcut") as? [String:Int],
           let code=record["code"],let flags=record["flags"] {
            let choice=Shortcut(code,flags)
            if choice == .menu || choice.problem == nil {return choice}
        }
        let index=store.integer(forKey:"key")
        return presets.indices.contains(index) ? presets[index] : .menu
    }
}

// This monitor lives only in the recording sheet and only sees its own app's events.
private struct RecorderInput: NSViewRepresentable {
    let receive: (Shortcut) -> Void
    final class Capture: NSView {
        var receive: ((Shortcut)->Void)?
        private var monitor:Any?
        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            stop()
            guard window != nil else {return}
            monitor=NSEvent.addLocalMonitorForEvents(matching:.keyDown) { [weak self] event in
                guard let self=self, let w=self.window, event.window === w else {return event}
                if [kVK_Escape,kVK_Return,kVK_Tab,kVK_Space,kVK_ANSI_KeypadEnter].contains(Int(event.keyCode)) {return event}
                if !event.isARepeat { self.receive?(Shortcut(event:event)) }
                return nil
            }
        }
        func stop() {if let monitor=monitor {NSEvent.removeMonitor(monitor);self.monitor=nil}}
        deinit {stop()}
    }
    func makeNSView(context:Context) -> Capture {let v=Capture();v.receive=receive;return v}
    func updateNSView(_ view:Capture,context:Context) {view.receive=receive}
    static func dismantleNSView(_ view:Capture,coordinator:()) {view.stop()}
}

struct ShortcutSheet: View {
    @ObservedObject var prefs: Options
    @Environment(\.dismiss) private var dismiss
    @State private var candidate:Shortcut?
    @State private var warning:String?
    private func capture(_ value:Shortcut) {
        warning=value.problem
        candidate=warning == nil ? value : nil
    }
    var body:some View {
        VStack(alignment:.leading,spacing:14) {
            Text("设置追加快捷键").font(.title2.bold())
            Text("按下新组合，例如 ⌘ 1 或 ⌥ C。可重复试按，保存后生效。")
            Text(candidate?.label ?? "请按下快捷键")
                .font(.system(size:21,weight:.medium)).foregroundStyle(candidate == nil ? Color.secondary : Color.accentColor)
                .frame(maxWidth:.infinity,minHeight:70).background(Color.accentColor.opacity(0.08),in:RoundedRectangle(cornerRadius:10))
                .overlay(RoundedRectangle(cornerRadius:10).stroke(Color.accentColor.opacity(0.52)))
                .background(RecorderInput(receive:capture))
            Text(warning ?? candidate?.hint ?? "当前使用  " + prefs.shortcut.label)
                .foregroundStyle(warning == nil ? Color.secondary : Color.red).frame(minHeight:36,alignment:.topLeading)
            HStack {
                Spacer()
                Button("取消"){dismiss()}.keyboardShortcut(.cancelAction)
                Button("保存"){
                    guard let candidate=candidate else{return}
                    if prefs.choose(candidate) {dismiss()} else {warning=prefs.keyStatus}
                }.disabled(candidate == nil).keyboardShortcut(.defaultAction)
            }
        }.padding(24).frame(width:410)
        .onAppear {prefs.recordExisting={capture(prefs.shortcut)}}
        .onDisappear {prefs.recordExisting=nil}
    }
}

struct ShortcutSettings: View {
    @ObservedObject var prefs: Options
    @State private var recording=false
    var body: some View {
        VStack(alignment:.leading,spacing:12) {
            HStack { Text("复制第一段"); Spacer();Text("⌘ C").foregroundStyle(.secondary) }
            Divider()
            HStack {
                Text("追加选文").fontWeight(.medium)
                Spacer()
                Menu {
                    ForEach(Shortcut.presets,id:\.self){item in
                        Button(item.label){prefs.choose(item)}
                    }
                } label:{Text(prefs.shortcut.label)}.fixedSize().accessibilityLabel("追加快捷键预设")
                Button("自定义…"){recording=true}.controlSize(.regular)
            }
            Divider()
            HStack { Text("粘贴合稿");Spacer();Text("⌘ V").foregroundStyle(.secondary) }
        }.padding(14).background(.quaternary.opacity(0.42),in:RoundedRectangle(cornerRadius:10))
        HStack(alignment:.top,spacing:14) {
            Text(prefs.keyStatus.isEmpty ? prefs.shortcut.hint : prefs.keyStatus)
                .fixedSize(horizontal:false,vertical:true).foregroundStyle(prefs.keyError ? Color.red : Color.secondary)
            Spacer(minLength:0)
            Button("恢复默认"){prefs.choose(Shortcut.presets[0])}.buttonStyle(.link)
        }
        Divider()
        Text("遇到无法直接读取选区的应用，请按照浮窗提示，在 8 秒内再按一次 ⌘ C 完成追加。").fixedSize(horizontal:false,vertical:true)
        Button("打开系统辅助功能设置"){if let u=URL(string:"x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility"){NSWorkspace.shared.open(u)}}
            .sheet(isPresented:$recording){ShortcutSheet(prefs:prefs)}
    }
}
