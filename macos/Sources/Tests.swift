import AppKit
import SwiftUI
import Carbon.HIToolbox

func runTests() {
    var passed=0
    func test(_ pass:Bool,_ name:String){guard pass else{fatalError("FAIL: "+name)};passed+=1}
    for (a,b,c) in [("We study","how","We study how"),("研究","结果","研究结果"),("hello",",","hello,"),("回到","AI","回到 AI"),("模型","。","模型。"),("a "," b","a  b"),("1.","23","1.23"),("https://a.org","https://b.org","https://a.org\nhttps://b.org"),("hello,","there","hello, there"),("中文","（示例）","中文（示例）"),("20","%","20%"),("can't","wait","can't wait")] {test(Join.smart.combine(a,b)==c,c)}
    test(Join.raw.combine("a","b")=="ab","raw");test(Join.line.combine("a\n","b")=="a\nb","line");test(Join.blank.combine("a","b")=="a\n\nb","blank")
    test(Join.comma.combine("a","b")=="a, b","comma");test(Join.smart.combine("AI","实验",mixed:false)=="AI实验","mixed")
    let a=NSRect(x:5,y:6,width:20,height:20),screen=NSRect(x:0,y:0,width:800,height:600)
    let pos=panelRect(a,NSSize(width:300,height:40),screen,below:false)
    test(screen.contains(pos),"bounded");test(nearBox(NSPoint(x:20,y:30),a,pos),"corridor");test(!nearBox(NSPoint(x:555,y:123),a,pos),"outside")
    let privateBoard=NSPasteboard.withUniqueName();defer{privateBoard.releaseGlobally()}
    let pending=PendingCopy(pid:123,now:100)
    test(pending.accepts(123,now:107.99),"pending until deadline")
    test(!pending.accepts(123,now:108),"deadline cancels")
    test(!pending.accepts(124,now:105) && !pending.accepts(nil,now:105),"different application")
    var d=Draft()
    privateBoard.clearContents();privateBoard.setString("Alpha",forType:.string)
    test(textFrom(privateBoard)=="Alpha","read")
    d.reset("Alpha",privateBoard.changeCount)
    test(d.update("Alpha beta",on:privateBoard,expected:d.revision),"append")
    test(d.revision==privateBoard.changeCount,"verified revision")
    test(d.update("Alpha",on:privateBoard,expected:d.revision,undo:true) && d.history.isEmpty,"undo")
    privateBoard.clearContents();privateBoard.setString("External",forType:.string)
    test(!d.update("old",on:privateBoard,expected:d.revision) && textFrom(privateBoard)=="External","preserve external")
    test(d.text=="Alpha" && d.revision != privateBoard.changeCount,"failed submission retains draft")
    privateBoard.clearContents();privateBoard.setString("Alpha",forType:.string)
    test(!d.update("stale",on:privateBoard,expected:d.revision) && textFrom(privateBoard)=="Alpha","same value, different ownership")
    privateBoard.setString("test",forType:.init("org.nspasteboard.ConcealedType"))
    test(textFrom(privateBoard)==nil,"privacy")
    let name="GatherInk.Test."+UUID().uuidString, db=UserDefaults(suiteName:name)!
    defer{db.removePersistentDomain(forName:name)}
    let settings=Options(db)
    test(settings.key==0 && Hotkey.combos[0] == (kVK_ANSI_C,cmdKey|shiftKey),"one-hand default")
    test(Hotkey.combos.count==Options.keys.count && Options.keys.count==Options.hints.count,"key map")
    settings.key=1
    test(Options(db).key==1 && Hotkey.combos[1] == (kVK_ANSI_1,cmdKey),"Command 1 optional")
    settings.defaults()
    test(settings.key==0,"reset shortcut")
    test(!settings.enabled,"fresh installation has not consented")
    test(settings.excludes("com.1password.1password"),"ignore")
    let hosting=NSHostingView(rootView:Preferences(prefs:settings,forget:{}))
    test(hosting.fittingSize.width>=650,"settings layout")
    print("PASS \(passed) checks on an isolated pasteboard")
}
