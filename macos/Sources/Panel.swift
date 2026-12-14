import AppKit

private final class Panel:NSPanel {
    var editing=false
    override var canBecomeKey:Bool {editing}
    override var canBecomeMain:Bool {false}
}
private final class Input:NSTextView {
    var finish:((Bool)->Void)?
    override func keyDown(with e:NSEvent){
        if !hasMarkedText() {
            if e.keyCode == 53 {finish?(false);return}
            if (e.keyCode == 36 || e.keyCode == 76) && !e.modifierFlags.contains(.shift) {finish?(true);return}
        }
        super.keyDown(with:e)
    }
}
private final class ClickText:NSTextField {
    var actionBlock:(()->Void)?
    override func mouseDown(with event:NSEvent){actionBlock?()}
}
final class Capsule:NSObject, NSWindowDelegate {
    private let panel=Panel(contentRect:.zero,styleMask:[.nonactivatingPanel,.borderless],backing:.buffered,defer:false)
    private let label=ClickText(labelWithString:"")
    private let input=Input(frame:.zero)
    private let scroll=NSScrollView(frame:.zero)
    private let closeButton=NSButton()
    private var anchor=NSRect.zero
    private var lastPoint=NSPoint.zero
    private var moved=false
    private var outside:TimeInterval?
    private var shown=0.0
    private var notice=false
    private var waiting=false
    var onCancelWait:(()->Void)?
    var onEndEditing:(()->Void)?
    private let options:Options
    var onEdit:((String)->Void)?
    var getText:(()->String)?
    var editing:Bool {panel.editing}
    var visible:Bool {panel.isVisible}
    init(_ opts:Options) {
        options=opts;super.init()
        panel.level = .floating;panel.collectionBehavior=[.canJoinAllSpaces,.fullScreenAuxiliary,.transient]
        panel.isReleasedWhenClosed=false;panel.isOpaque=false;panel.hasShadow=true;panel.hidesOnDeactivate=false;panel.backgroundColor = .clear;panel.delegate=self
        panel.isFloatingPanel=true;panel.becomesKeyOnlyIfNeeded=true;panel.sharingType = .none
        let root=NSVisualEffectView()
        root.material = .popover;root.state = .active;root.wantsLayer=true;root.layer?.cornerRadius=11;root.layer?.masksToBounds=true
        root.layer?.borderWidth=1;root.layer?.borderColor=NSColor.gray.withAlphaComponent(0.23).cgColor
        panel.contentView=root
        label.font = .systemFont(ofSize:15);label.isSelectable=false;label.lineBreakMode = .byTruncatingHead;label.maximumNumberOfLines=1
        label.actionBlock={[weak self] in self?.edit()}
        closeButton.image=NSImage(systemSymbolName:"xmark",accessibilityDescription:"收起")
        closeButton.title="";closeButton.isBordered=false;closeButton.target=self;closeButton.action=#selector(closeNow);closeButton.toolTip="收起并保留文字"
        scroll.hasVerticalScroller=true;scroll.autohidesScrollers=true;scroll.drawsBackground=false
        input.drawsBackground=false;input.font = .systemFont(ofSize:15);input.isRichText=false;input.isAutomaticQuoteSubstitutionEnabled=false
        input.isAutomaticDashSubstitutionEnabled=false;input.isAutomaticTextReplacementEnabled=false;input.isAutomaticSpellingCorrectionEnabled=false
        input.isAutomaticLinkDetectionEnabled=false;input.allowsUndo=true;input.isVerticallyResizable=true;input.isHorizontallyResizable=false
        input.textContainer?.widthTracksTextView=true;input.textContainer?.lineFragmentPadding=1
        input.finish={[weak self] save in self?.finish(save)}
        scroll.documentView=input;root.addSubview(label);root.addSubview(scroll);root.addSubview(closeButton)
    }
    func show(_ text:String,near rect:NSRect?=nil,message:Bool=false,waiting:Bool=false) {
        guard !editing else {return}
        self.waiting=waiting
        closeButton.toolTip=waiting ? "取消等待复制" : "收起并保留文字"
        notice=message;shown=ProcessInfo.processInfo.systemUptime;moved=false;outside=nil
        lastPoint=NSEvent.mouseLocation
        anchor=rect ?? NSRect(x:lastPoint.x-12,y:lastPoint.y-8,width:24,height:16)
        let value = message ? text : (options.mask ? "已暂存，点此查看" : String(text.suffix(480)).replacingOccurrences(of:"\n",with:"  ↵  "))
        label.stringValue=value
        let width=min(416,max(184,ceil((value as NSString).size(withAttributes:[.font:label.font!]).width)+58))
        scroll.isHidden=true;label.isHidden=false
        layout(NSSize(width:width,height:40))
        panel.orderFrontRegardless()
    }
    private func layout(_ size:NSSize) {
        let near=NSScreen.screens.first(where:{$0.frame.intersects(anchor)}) ?? NSScreen.main
        guard let screen=near?.visibleFrame else{return}
        panel.setFrame(panelRect(anchor,size,screen,below:options.below),display:true)
        label.frame=NSRect(x:11,y:9,width:size.width-48,height:21)
        closeButton.frame=NSRect(x:size.width-33,y:size.height-33,width:26,height:26)
        scroll.frame=NSRect(x:11,y:10,width:size.width-49,height:size.height-20)
        input.frame=NSRect(origin:.zero,size:scroll.contentSize)
    }
    func edit(){
        guard !notice,!editing,let text=getText?(),!text.isEmpty else{return}
        panel.editing=true;scroll.isHidden=false;label.isHidden=true;panel.becomesKeyOnlyIfNeeded=false
        layout(NSSize(width:416,height:124))
        input.isContinuousSpellCheckingEnabled=options.grammar;input.isGrammarCheckingEnabled=options.grammar
        input.string=text;input.undoManager?.removeAllActions();input.setSelectedRange(NSRange(location:(text as NSString).length,length:0))
        panel.makeKeyAndOrderFront(nil);panel.makeFirstResponder(input);input.scrollRangeToVisible(input.selectedRange())
    }
    func windowDidResignKey(_ note:Notification){if editing {finish(true)}}
    func finish(_ save:Bool) {
        guard editing else {return}
        let s=input.string
        onEndEditing?()
        hide()
        if save {onEdit?(s)}
    }
    @objc private func closeNow(){if editing {finish(true)}else if waiting {onCancelWait?()}else{hide()}}
    func hide(){
        waiting=false
        panel.editing=false;panel.becomesKeyOnlyIfNeeded=true;panel.orderOut(nil)
        input.string="";input.undoManager?.removeAllActions();label.stringValue=""
    }
    func tick(){
        guard visible,!editing,!waiting else{return}
        let now=ProcessInfo.processInfo.systemUptime
        let pos=NSEvent.mouseLocation
        if !moved && hypot(lastPoint.x-pos.x,lastPoint.y-pos.y)>3 {moved=true}
        if panel.frame.insetBy(dx:-4,dy:-4).contains(pos) {shown=now;outside=nil;return}
        if notice || options.closeMode==1 {if now-shown>5 {hide()};return}
        if options.closeMode==2 || !moved {return}
        if nearBox(pos,anchor,panel.frame){outside=nil}
        else if let since=outside {if now-since>=0.13 {hide()}}
        else {outside=now}
    }
}
