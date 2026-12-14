import AppKit
import ApplicationServices
import Carbon.HIToolbox

struct Selection {
    var value:String?
    var rect:NSRect?
    var secure=false
    static func read(_ app:NSRunningApplication?,text:Bool) -> Selection {
        guard let app=app,AXIsProcessTrusted() else{return Selection()}
        let target=AXUIElementCreateApplication(app.processIdentifier)
        AXUIElementSetMessagingTimeout(target,0.12)
        func attribute(_ obj:AXUIElement,_ name:String)->CFTypeRef?{
            var v:CFTypeRef?
            guard AXUIElementCopyAttributeValue(obj,name as CFString,&v) == .success else{return nil}
            return v
        }
        guard let focus=attribute(target,kAXFocusedUIElementAttribute),CFGetTypeID(focus)==AXUIElementGetTypeID() else{return Selection()}
        let obj=focus as! AXUIElement
        AXUIElementSetMessagingTimeout(obj,0.12)
        if attribute(obj,kAXSubroleAttribute) as? String == "AXSecureTextField" {return Selection(secure:true)}
        var result=Selection()
        if text {result.value=attribute(obj,kAXSelectedTextAttribute) as? String}
        var raw:CFTypeRef?
        if let range=attribute(obj,kAXSelectedTextRangeAttribute),AXUIElementCopyParameterizedAttributeValue(obj,kAXBoundsForRangeParameterizedAttribute as CFString,range,&raw) == .success,
           let v=raw, CFGetTypeID(v)==AXValueGetTypeID(),let base=NSScreen.screens.first?.frame.maxY {
            var box=CGRect.zero
            if AXValueGetValue(v as! AXValue,.cgRect,&box),box.width>0,box.height>0,box.height<=110,box.width<1200 {
                result.rect=NSRect(x:box.minX,y:base-box.maxY,width:box.width,height:box.height)
            }
        }
        return result
    }
}
final class Hotkey {
    var triggered:(()->Void)?
    private var key:EventHotKeyRef?
    private var handler:EventHandlerRef?
    init(){
        var type=EventTypeSpec(eventClass:OSType(kEventClassKeyboard),eventKind:UInt32(kEventHotKeyPressed))
        InstallEventHandler(GetApplicationEventTarget(),{_,_,data in
            guard let data=data else{return OSStatus(eventNotHandledErr)}
            Unmanaged<Hotkey>.fromOpaque(data).takeUnretainedValue().triggered?()
            return noErr
        },1,&type,Unmanaged.passUnretained(self).toOpaque(),&handler)
    }
    static let combos:[(Int,Int)] = [(kVK_ANSI_C,cmdKey|shiftKey),(kVK_ANSI_1,cmdKey),(kVK_ANSI_C,controlKey|cmdKey),(kVK_ANSI_Equal,cmdKey|shiftKey),(0,0),(kVK_ANSI_C,controlKey|optionKey)]
    func bind(_ i:Int)->Bool {
        if i==4 {if let key=key {UnregisterEventHotKey(key)}; key=nil;return true}
        let combos=Self.combos
        guard combos.indices.contains(i) else{return false}
        let (code,flags)=combos[i]; var new:EventHotKeyRef?
        guard RegisterEventHotKey(UInt32(code),UInt32(flags),EventHotKeyID(signature:0x47494E4B,id:1),GetApplicationEventTarget(),0,&new)==noErr else{return false}
        if let key=key {UnregisterEventHotKey(key)}
        key=new;return true
    }
    deinit{if let key=key {UnregisterEventHotKey(key)};if let h=handler{RemoveEventHandler(h)}}
}
