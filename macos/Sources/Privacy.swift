import AppKit
import SwiftUI
import UniformTypeIdentifiers

struct SkippedApp: Identifiable {
    let id:String
    let name:String
    let location:URL?
    init(_ identifier:String) {
        id=identifier
        let url=NSWorkspace.shared.urlForApplication(withBundleIdentifier:identifier)
        location=url
        let fallback = ["com.apple.terminal":"终端","com.googlecode.iterm2":"iTerm2"]
        if let known=fallback[identifier.lowercased()] {name=known}
        else if let url=url {name=FileManager.default.displayName(atPath:url.path).replacingOccurrences(of:".app",with:"")}
        else {name=identifier.split(separator:".").last.map(String.init) ?? identifier}
    }
    static func parse(_ raw:String)->[String] {
        var seen=Set<String>()
        return raw.components(separatedBy:CharacterSet(charactersIn:",，")).compactMap {
            let id=$0.trimmingCharacters(in:.whitespacesAndNewlines)
            return id.isEmpty || !seen.insert(id.lowercased()).inserted ? nil : id
        }
    }
}

struct PrivacySettings:View {
    @ObservedObject var prefs:Options
    let forget:()->Void
    @State private var confirm=false
    @State private var message=""
    @State private var invalid=false
    private func add() {
        let picker=NSOpenPanel()
        picker.title="选择要跳过的应用"
        picker.prompt="添加"
        picker.directoryURL=URL(fileURLWithPath:"/Applications",isDirectory:true)
        picker.allowedContentTypes=[.applicationBundle]
        picker.canChooseDirectories=false
        picker.canChooseFiles=true
        picker.allowsMultipleSelection=true
        guard picker.runModal() == .OK else{return}
        var added=0
        for app in picker.urls {
            if let id=Bundle(url:app)?.bundleIdentifier, prefs.addIgnored(id) {added+=1}
        }
        invalid=added==0
        message=added>0 ? "已添加 \(added) 个应用" : "已在名单中或无法识别这个应用"
    }
    var body:some View {
        VStack(alignment:.leading,spacing:12) {
            Toggle(isOn:$prefs.mask){
                VStack(alignment:.leading,spacing:4){
                    Text("隐藏浮窗中的文字").fontWeight(.medium)
                    Text("开启后只显示「已暂存」，点开才显示内容。").font(.callout).foregroundStyle(.secondary)
                }.frame(maxWidth:.infinity,alignment:.leading)
            }
            Divider()
            HStack {
                Text("跳过这些应用").fontWeight(.medium)
                Spacer()
                Button(action:add){Label("添加应用…",systemImage:"plus")}
            }
            Text("从这些应用复制时，拾文不收集文字，也不弹窗。系统复制照常可用。")
                .font(.callout).foregroundStyle(.secondary).fixedSize(horizontal:false,vertical:true)
            let apps=SkippedApp.parse(prefs.ignored)
            ScrollView {
                LazyVStack(alignment:.leading,spacing:0) {
                    if apps.isEmpty {Text("还没有添加应用").foregroundStyle(.secondary).frame(maxWidth:.infinity,minHeight:76)}
                    ForEach(apps,id:\.self){identifier in
                        let app=SkippedApp(identifier)
                        HStack(spacing:9) {
                            if let url=app.location {
                                Image(nsImage:NSWorkspace.shared.icon(forFile:url.path)).resizable().frame(width:22,height:22)
                            } else {Image(systemName:"app.dashed").foregroundStyle(.secondary).frame(width:22,height:22)}
                            Text(app.name).lineLimit(1)
                            if app.location == nil {Text("未安装").font(.caption).foregroundStyle(.secondary)}
                            Spacer()
                            Button {prefs.removeIgnored(identifier);message="";invalid=false} label:{Image(systemName:"minus.circle").frame(width:26,height:26)}
                                .help("从名单移除 "+app.name).accessibilityLabel("移除 "+app.name).buttonStyle(.plain).foregroundStyle(.secondary)
                        }.padding(.horizontal,10).frame(height:37)
                        if identifier != apps.last {Divider().padding(.leading,41)}
                    }
                }
            }.frame(height:79).background(.quaternary.opacity(0.5),in:RoundedRectangle(cornerRadius:8))
            Text("也会跳过常见密码管理器和标记为机密的内容。处理敏感信息时，建议暂停拾文。").font(.callout).foregroundStyle(.secondary).fixedSize(horizontal:false,vertical:true)
            Divider()
            HStack(alignment:.center,spacing:10) {
                VStack(alignment:.leading,spacing:4){
                    Text("本次暂存").fontWeight(.medium)
                    Text("仅存在内存中。锁屏、退出或闲置 10 分钟后自动清除。").font(.callout).foregroundStyle(.secondary).fixedSize(horizontal:false,vertical:true)
                }
                Spacer()
                Button("清除暂存…"){confirm=true}.alert("清除本次暂存？",isPresented:$confirm) {
                    Button("取消",role:.cancel){}
                    Button("清除",role:.destructive){forget();invalid=false;message="已清除暂存，系统剪贴板未更改。"}
                } message:{Text("拾文会清除当前文字和撤销记录。系统剪贴板中的内容仍可粘贴。")}
            }
            if !message.isEmpty {Text(message).font(.callout).foregroundStyle(invalid ? Color.red : Color.accentColor)}
        }
    }
}
