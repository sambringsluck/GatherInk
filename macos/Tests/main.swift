import AppKit
import Foundation

let examples = try JSONSerialization.jsonObject(with: Data(contentsOf: URL(fileURLWithPath: "../linux/tests/cases.json"))) as! [[Any]]
precondition(examples.count == 99)
var failed = 0
for (index, values) in examples.enumerated() {
    let key = values.count > 3 ? values[3] as! String : "smart"
    let mode = Join.allCases.first { String(describing:$0) == key }!
    let mixed = values.count > 4 ? values[4] as! Bool : true
    let a = values[0] as! String, b = values[1] as! String
    let expected = values[2] as! String
    let result = mode.combine(a, b, mixed:mixed)
    if !result.utf8.elementsEqual(expected.utf8) {
        print("FAIL \(index+1)", result.debugDescription, "expected", expected.debugDescription)
        failed += 1
    }
}
print("Passed", examples.count-failed, "/", examples.count, "exact UTF-8 comparisons")
if failed > 0 {exit(1)}

let fragments = ["", "a", "b", "你好", "测试2", "，", "3.", " . ", "1", "\t", "\n",
                 "\r\n", "💬", "🍏a", "🧑‍🔬", "https://a.test", "e\u{0301}", "\u{00a0}",
                 "\u{200d}", "🙂‍↕️"]
var combinations = 0
for mode in Join.allCases {
    for mixed in [false, true] {
        for a in fragments {
            for b in fragments {
                let result = mode.combine(a, b, mixed:mixed)
                let bytes = Array(result.utf8)
                precondition(bytes.starts(with:a.utf8) && bytes.suffix(b.utf8.count).elementsEqual(b.utf8))
                let sep = String(decoding:bytes[a.utf8.count..<(bytes.count - b.utf8.count)],as:UTF8.self)
                precondition(["", "\n", "\n\n", " ", ",", ", "].contains(sep))
                if a.isEmpty || b.isEmpty || mode == .raw ||
                   (mode == .smart && (a.last!.isWhitespace || b.first!.isWhitespace)) {
                    precondition(sep == "")
                }
                combinations += 1
            }
        }
    }
}
precondition(combinations == 4800)
print("Passed", combinations, "fragment preservation checks")

let anchor = NSRect(x:410,y:420,width:60,height:18)
let box = NSRect(x:315,y:448,width:250,height:40)
var pathChecks = 0
func test(_ holds: Bool, _ label: String) {
    precondition(holds, label)
    pathChecks += 1
}
func point(_ x:CGFloat, _ y:CGFloat) -> NSPoint { NSPoint(x:x,y:y) }
for start in [point(-1550,-200), point(1400,815), point(460,-600), point(450,1000),
              point(70,460), point(1700,460)] {
    for end in [point(325,465), point(440,475), point(555,455)] {
        var p = PreviewPath(start:start)
        test(!p.shouldDismiss(at:start,anchor:anchor,panel:box,now:9), "keyboard start")
        for i in 1...40 {
            let f=CGFloat(i)/40
            let pos=point((1-f)*start.x+f*end.x,(1-f)*start.y+f*end.y)
            let t=9.0+Double(i)*0.075
            test(!p.shouldDismiss(at:pos,anchor:anchor,panel:box,now:t), "heading toward preview")
            if i==15 {
                test(!p.shouldDismiss(at:pos,anchor:anchor,panel:box,now:t+0.07), "short pause")
            }
        }
        test(!p.shouldDismiss(at:end,anchor:anchor,panel:box,now:900), "staying on preview")
        test(!p.shouldDismiss(at:point(700,470),anchor:anchor,panel:box,now:901), "just left")
        test(p.shouldDismiss(at:point(740,470),anchor:anchor,panel:box,now:901.14), "leaving preview")
    }
}
var away = PreviewPath(start:point(1010,1000))
test(!away.shouldDismiss(at:point(1012,1000),anchor:anchor,panel:box,now:100), "initial jitter")
test(!away.shouldDismiss(at:point(1030,1010),anchor:anchor,panel:box,now:101), "moving away starts grace")
test(!away.shouldDismiss(at:point(1070,1020),anchor:anchor,panel:box,now:101.12), "before 130ms")
test(away.shouldDismiss(at:point(1090,1030),anchor:anchor,panel:box,now:101.14), "after 130ms")
var reverse = PreviewPath(start:point(-940,320))
test(!reverse.shouldDismiss(at:point(-400,330),anchor:anchor,panel:box,now:1), "approach")
test(!reverse.shouldDismiss(at:point(-405,330),anchor:anchor,panel:box,now:1.1), "reverse")
test(reverse.shouldDismiss(at:point(-450,300),anchor:anchor,panel:box,now:1.24), "reverse cancels grace")
var stopped = PreviewPath(start:point(-500,400))
test(!stopped.shouldDismiss(at:point(-50,430),anchor:anchor,panel:box,now:1), "start approach")
test(!stopped.shouldDismiss(at:point(-50,430),anchor:anchor,panel:box,now:1.3), "pause movement")
test(!stopped.shouldDismiss(at:point(-50,430),anchor:anchor,panel:box,now:1.4), "pause timeout")
test(stopped.shouldDismiss(at:point(-50,430),anchor:anchor,panel:box,now:1.6), "stopped mid-journey")
test(nearBox(point(500,444),anchor,box), "gap protection")
print("Passed", pathChecks, "simulated pointer checks")
