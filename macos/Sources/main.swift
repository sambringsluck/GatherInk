import AppKit
import SwiftUI
import Carbon.HIToolbox

final class App: NSObject, NSApplicationDelegate, NSMenuDelegate {
    private let prefs=Options()
    private lazy var pop=Capsule(prefs)
    private lazy var board = NSPasteboard.general
    private var last = -1
    private var hot:Hotkey?
    private var timer:Timer?
    private var locked=false
    private var status:NSStatusItem?
    private var window:NSWindow?
    private var draft=Draft()
    private var armed:PendingCopy?
    private var lastTrigger=Date.distantPast
    private var externalDraft:String?
    private var canSeed=false
    var front:NSRunningApplication? {NSWorkspace.shared.frontmostApplication}
    func applicationDidFinishLaunching(_ notification:Notification){
        let firstLaunch = !UserDefaults.standard.bool(forKey:"onboarded")
        if firstLaunch {
            let a=NSAlert();a.messageText="开始使用 GatherInk 拾文"
            a.informativeText="开启后，拾文在本机读取新复制的文字并显示预览。剪贴板可能包含敏感信息，可从菜单栏随时暂停。\n\n用 ⌘ C 复制第一段，按下方选定的组合追加，用 ⌘ V 粘贴。全局追加键会取代应用原有的快捷键。"
            let picker=NSPopUpButton(frame:NSRect(x:0,y:0,width:292,height:28))
            picker.addItems(withTitles:["⌘ ⇧ C   ·   会占用检查元素","⌘ 1   ·   会占用切到首个标签页","⌃ ⌘ C   ·   保留上述操作","⌘ +   ·   会占用放大","仅用菜单，不注册快捷键"])
            a.accessoryView=picker
            a.addButton(withTitle:"开启");a.addButton(withTitle:"暂不开启")
            prefs.enabled=a.runModal() == .alertFirstButtonReturn
            prefs.choose(Shortcut.presets[picker.indexOfSelectedItem])
            UserDefaults.standard.set(true,forKey:"onboarded")
        }
        // Nothing above this point installs a shortcut, starts polling, or opens the general pasteboard.
        if prefs.enabled {last=board.changeCount}
        pop.onCancelWait={[weak self] in self?.cancel()}
        pop.onEndEditing={[weak self] in
            guard let self=self, self.prefs.enabled, !self.locked else{return}
            // A copy/cut inside the editor is not a new draft. Keep draft.revision unchanged
            // so a changed clipboard cannot be overwritten when the user submits the edit.
            self.last=self.board.changeCount
            self.draft.fresh=Date()
        }
        pop.getText={[weak self] in self?.draft.text ?? ""}
        pop.onEdit={[weak self] value in self?.edited(value)}
        hot=Hotkey()
        hot?.triggered={[weak self] in
            guard let self=self else{return}
            if let record=self.prefs.recordExisting, self.window?.attachedSheet?.isKeyWindow == true {record()}
            else {self.append()}
        }
        prefs.register={[weak self] key in
            guard let self=self, let hot=self.hot else{return false}
            if !self.prefs.enabled {return true}
            return hot.bind(key)
        }
        bind()
        let icon=NSStatusBar.system.statusItem(withLength:NSStatusItem.variableLength)
        status=icon;icon.button?.image=NSImage(systemSymbolName:"text.badge.plus",accessibilityDescription:"GatherInk 拾文")
        icon.button?.toolTip="GatherInk 拾文"
        let menu=NSMenu();menu.delegate=self;menu.autoenablesItems=false;icon.menu=menu
        let global=NSMenu()
        let appItem=NSMenuItem();appItem.submenu=NSMenu();global.addItem(appItem)
        appItem.submenu?.addItem(withTitle:"退出 GatherInk",action:#selector(NSApplication.terminate(_:)),keyEquivalent:"q")
        let editItem=NSMenuItem();let edit=NSMenu(title:"编辑");editItem.submenu=edit;global.addItem(editItem)
        for (title,key,cmd) in [("撤销","z","undo:"),("剪切","x","cut:"),("复制","c","copy:"),("粘贴","v","paste:"),("全选","a","selectAll:")] {
            edit.addItem(withTitle:title,action:NSSelectorFromString(cmd),keyEquivalent:key)
        }
        NSApp.mainMenu=global
        let d=DistributedNotificationCenter.default()
        d.addObserver(self,selector:#selector(lock),name:NSNotification.Name("com.apple.screenIsLocked"),object:nil)
        d.addObserver(self,selector:#selector(unlock),name:NSNotification.Name("com.apple.screenIsUnlocked"),object:nil)
        NSWorkspace.shared.notificationCenter.addObserver(self,selector:#selector(lock),name:NSWorkspace.willSleepNotification,object:nil)
        NSWorkspace.shared.notificationCenter.addObserver(self,selector:#selector(unlock),name:NSWorkspace.didWakeNotification,object:nil)
        NSWorkspace.shared.notificationCenter.addObserver(self,selector:#selector(switched),name:NSWorkspace.didActivateApplicationNotification,object:nil)
        let t=Timer(timeInterval:0.075,repeats:true){[weak self] _ in self?.step()};t.tolerance=0.012;RunLoop.main.add(t,forMode:.common);timer=t
        if firstLaunch || prefs.keyError {showSettings()}
    }
    func applicationShouldHandleReopen(_ sender:NSApplication,hasVisibleWindows flag:Bool)->Bool{showSettings();return true}
    func bind(){
        prefs.keyError=false
        if !prefs.enabled { _=hot?.bind(.menu);prefs.keyStatus="已暂停。恢复后启用所选快捷键。";return }
        if hot?.bind(prefs.shortcut)==true {prefs.keyStatus=prefs.shortcut.hint}
        else {
            prefs.keyError=true
            prefs.keyStatus="所选组合被占用，暂时只能通过菜单追加。请更换快捷键。"
            status?.button?.toolTip=prefs.keyStatus
        }
    }
    func menuNeedsUpdate(_ menu:NSMenu) {
        menu.removeAllItems()
        func add(_ title:String,_ selector:Selector,_ enabled:Bool=true){let item=NSMenuItem(title:title,action:selector,keyEquivalent:"");item.target=self;item.isEnabled=enabled;menu.addItem(item)}
        add("查看并编辑暂存",#selector(reveal),prefs.enabled && !draft.text.isEmpty)
        add(hot?.current == .menu ? "追加选中文字" : "追加选中文字      "+prefs.shortcut.label,#selector(append),prefs.enabled)
        if armed != nil {add("取消等待复制",#selector(cancel))}
        add("撤销上一步",#selector(undo),!draft.history.isEmpty)
        if externalDraft != nil {add("取回未提交的编辑…",#selector(recover))}
        add("清除本次暂存",#selector(forget),!draft.text.isEmpty || externalDraft != nil)
        menu.addItem(.separator());add(prefs.enabled ? "暂停拾文" : "恢复拾文",#selector(toggle))
        add("设置…",#selector(showSettings));menu.addItem(.separator());add("退出 GatherInk",#selector(quit))
    }
    @objc func showSettings(){
        if pop.editing {pop.finish(true)}
        cancel()
        if window==nil {
            let w=NSWindow(contentRect:NSRect(x:0,y:0,width:700,height:492),styleMask:[.titled,.closable,.miniaturizable],backing:.buffered,defer:false)
            w.isReleasedWhenClosed=false;w.title="GatherInk 拾文";w.contentView=NSHostingView(rootView:Preferences(prefs:prefs,forget:{[weak self] in self?.forget()}))
            w.center();window=w
        }
        NSApp.activate(ignoringOtherApps:true);window?.makeKeyAndOrderFront(nil)
    }
    @objc func lock(){locked=true;forget()}
    @objc func unlock(){locked=false;if prefs.enabled {last=board.changeCount}}
    @objc func switched(){
        if !pop.editing {cancel()}
    }
    @objc func toggle(){prefs.enabled.toggle();forget();bind();if prefs.keyError {showSettings()}}
    @objc func quit(){NSApp.terminate(nil)}
    @objc func cancel(){armed=nil;pop.hide()}
    private func discard() {draft.reset();externalDraft=nil;canSeed=false;cancel()}
    @objc func forget(){
        discard()
        last = prefs.enabled && !locked ? board.changeCount : -1
    }
    @objc func reveal(){guard !pop.editing,!draft.text.isEmpty else{return};cancel();pop.show(draft.text);pop.edit()}
    @objc func undo(){
        guard !pop.editing,let old=draft.history.last else{return}
        cancel()
        if draft.update(old,on:board,expected:draft.revision,undo:true){last=draft.revision;pop.show(old)}
        else {pop.show("剪贴板已变化，未撤销",message:true)}
    }
    @objc func recover(){
        guard !pop.editing,let s=externalDraft else{return}
        cancel()
        let expected=board.changeCount
        let a=NSAlert();a.messageText="用未提交的修改替换当前剪贴板？";a.addButton(withTitle:"取回");a.addButton(withTitle:"取消")
        guard a.runModal() == .alertFirstButtonReturn, prefs.enabled, !locked, externalDraft==s else{return}
        if draft.update(s,on:board,expected:expected){last=draft.revision;externalDraft=nil;canSeed=false;pop.show(s)}
        else {pop.show("无法写入，请重试",message:true)}
    }
    private func edited(_ s:String) {
        if s==draft.text {return}
        if s.isEmpty {
            let v=draft.revision
            let a=NSAlert();a.messageText="清空暂存和当前剪贴板？";a.informativeText="已粘贴的内容不会改变。";a.addButton(withTitle:"取消");a.addButton(withTitle:"清空")
            if a.runModal() == .alertSecondButtonReturn,prefs.enabled,!locked,board.changeCount==v {
                let owner=board.clearContents()
                discard();last=owner
            }
            return
        }
        if !draft.update(s,on:board,expected:draft.revision) {
            if s.utf8.count <= Draft.limit {externalDraft=s;pop.show("剪贴板已变化，可从菜单取回修改",message:true)}
            else {pop.show("文字过长，未写入",message:true)}
        }else{last=draft.revision}
    }
    private func step(){
        guard !locked, prefs.enabled, !pop.editing else{return}
        if let a=armed, !a.accepts(front?.processIdentifier) {cancel()}
        // An incoming copy has priority over expiry. Expiring an idle draft never
        // acknowledges a version we have not inspected yet.
        if board.changeCount != last {copied()}
        if Date().timeIntervalSince(draft.fresh)>600 {discard()}
        pop.tick()
    }
    private func copied(){
        guard !pop.editing else{return}
        let count=board.changeCount
        let app=front
        last=count
        let awaiting=armed
        cancel()
        guard !prefs.excludes(app?.bundleIdentifier),app?.processIdentifier != getpid() else {discard();return}
        // The first-preview switch must not bypass the source and password checks.
        let selected=Selection.read(app,text:false)
        guard !selected.secure, front?.processIdentifier==app?.processIdentifier,
              count==board.changeCount, readable(board) else {discard();return}
        if awaiting?.accepts(app?.processIdentifier)==true {
            guard let s=textFrom(board),count==board.changeCount else{discard();return}
            appendText(s,expected:count,at:selected.rect);return
        }
        draft.reset();canSeed=true
        guard prefs.first else{return}
        guard let value=textFrom(board),count==board.changeCount else{canSeed=false;return}
        draft.reset(value,count);canSeed=false
        if front?.processIdentifier==app?.processIdentifier {pop.show(value,near:selected.rect)}
    }
    @objc func append(){
        guard prefs.enabled,!locked,!pop.editing,Date().timeIntervalSince(lastTrigger)>0.25,let app=front,app.processIdentifier != getpid() else{return}
        lastTrigger=Date()
        if armed != nil {cancel();return}
        guard !prefs.excludes(app.bundleIdentifier) else{pop.hide();return}
        if board.changeCount != last {copied()}
        guard !draft.text.isEmpty || canSeed else {pop.show("请先用 ⌘ C 复制第一段",message:true);return}
        let sel=Selection.read(app,text:true)
        guard !sel.secure,front?.processIdentifier==app.processIdentifier,board.changeCount==last else{return}
        if canSeed {
            guard let first=textFrom(board),board.changeCount==last else{pop.show("无法读取首段，请重新复制",message:true);return}
            draft.reset(first,last);canSeed=false
        }
        guard draft.revision==last else {pop.show("剪贴板已变化，请重新复制或取回修改",message:true);return}
        if let text=sel.value,!text.trimmingCharacters(in:.whitespacesAndNewlines).isEmpty {
            appendText(text,expected:last,at:sel.rect)
        } else {
            armed=PendingCopy(pid:app.processIdentifier)
            pop.show("8 秒内在此应用按 ⌘ C 追加",message:true,waiting:true)
        }
    }
    private func appendText(_ s:String,expected:Int,at:NSRect?) {
        guard s.utf8.count+draft.text.utf8.count<=Draft.limit else {pop.show("超过 256 KiB，未追加",message:true);return}
        let new=prefs.style.combine(draft.text,s,mixed:prefs.mixed)
        if draft.update(new,on:board,expected:expected) {last=board.changeCount;pop.show(new,near:at)}
        else {pop.show("未写入，请检查剪贴板后重试",message:true)}
    }
}

let application = NSApplication.shared
if CommandLine.arguments.contains("--self-test") {
    runTests();exit(0)
}
application.setActivationPolicy(.accessory)
let delegate=App()
application.delegate=delegate
application.run()
