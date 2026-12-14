import AppKit
import Foundation

enum Join: Int, CaseIterable {
    case smart, raw, space, line, blank, comma
    var name: String { ["智能间距","直接相连","空格","换行","空一行","英文逗号"][rawValue] }
    func combine(_ a: String, _ b: String, mixed: Bool = true) -> String {
        guard let x = a.last, let y = b.first else { return a+b }
        let gap = x.isWhitespace || y.isWhitespace
        switch self {
        case .raw: return a+b
        case .space: return a+(gap ? "" : " ")+b
        case .comma: return a+(y.isWhitespace ? "," : ", ")+b
        case .line, .blank:
            // A CR at the left boundary and LF at the right form a single newline.
            let tail = a.reversed().prefix(2).prefix(while: { $0.isNewline }).count
            let head = b.prefix(2).prefix(while: { $0.isNewline }).count
            let needed = self == .line ? 1 : 2
            var extra = max(0, needed - tail - head)
            if x == "\r" && (y == "\n" || extra > 0) {
                extra = max(0, needed - tail - head + 1)
            }
            return a + String(repeating: "\n", count: extra) + b
        case .smart: break
        }
        if gap { return a+b }
        func url(_ s: Substring) -> Bool {
            let prefix = s.prefix(8).lowercased()
            guard prefix.hasPrefix("https://") || prefix.hasPrefix("http://"), !s.contains(where: {$0.isWhitespace}) else { return false }
            return URL(string:String(s))?.host != nil
        }
        if url(b[...]) {
            let start = a.lastIndex(where: { $0.isNewline }).map { a.index(after: $0) } ?? a.startIndex
            if url(a[start...]) { return a+"\n"+b }
        }
        let punctuation = "。，、：；？！…—～《》〈〉【】〔〕（）「」『』“”‘’·"
        if punctuation.contains(x) || punctuation.contains(y) || ",.;:!?%)}]".contains(y) || "([{".contains(x) {return a+b}
        if ".:".contains(x) && a.dropLast().last?.isNumber == true && y.isNumber {return a+b}
        if x == "," && a.dropLast().last?.isNumber == true && b.prefix(while:{$0.isNumber}).count == 3 {return a+b}
        if url(a[...]) && ("?&#=/:".contains(x) || "/#&=".contains(y)) { return a+b }
        func initial(_ c: Character?) -> Bool {
            guard let c = c else { return false }
            return c.isASCII && c.isLetter
        }
        if x == ".", initial(a.dropLast().last), !initial(a.dropLast(2).last),
           initial(y), b.dropFirst().first == "." { return a+b }
        let quotes = "\"'"
        if quotes.contains(x) {
            guard let previous = a.dropLast().last, !previous.isWhitespace,
                  !"([{".contains(previous) else { return a+b }
        }
        // Check the contraction before treating an apostrophe as a quotation mark.
        if x == "'" || y == "'" {
            let right = y == "'" ? b.dropFirst() : b[...]
            let suffix = right.prefix(3).prefix { $0.isASCII && ($0.isLetter || $0.isNumber || $0 == "_") }
            if ["s", "t", "ll", "d", "m", "ve", "re"].contains(suffix.lowercased()) { return a+b }
        }
        func east(_ c: Character) -> Bool {
            guard let v=c.unicodeScalars.first?.value else {return false}
            return (0x3400...0x9fff).contains(v) || (0x3040...0x30ff).contains(v) || (0x20000...0x323af).contains(v) || (0xf900...0xfaff).contains(v)
        }
        let left = x.isLetter || x.isNumber, right = y.isLetter || y.isNumber
        if east(x) && east(y) {return a+b}
        if left && right && east(x) != east(y) {return a + (mixed ? " " : "") + b}
        if quotes.contains(y), let next = b.dropFirst().first, initial(next) || next.isNumber,
           (left && !east(x)) || ".,;:!?".contains(x) { return a+" "+b }
        let space = (left || ".,;:!?)]}%".contains(x) || quotes.contains(x)) && (right || "([{".contains(y))
        return a+(space ? " " : "")+b
    }
}

struct PendingCopy {
    let pid:pid_t
    private let deadline:TimeInterval
    init(pid:pid_t, now:TimeInterval=ProcessInfo.processInfo.systemUptime) {
        self.pid=pid;deadline=now+8
    }
    func accepts(_ source:pid_t?, now:TimeInterval=ProcessInfo.processInfo.systemUptime) -> Bool {
        source==pid && now<deadline
    }
}

struct Draft {
    static let limit = 262144
    var text = ""
    var revision = -1
    var history: [String] = []
    var fresh = Date()
    mutating func reset(_ new: String = "", _ count: Int = -1) {
        self = Draft(text:new, revision:count)
    }
    mutating func update(_ new: String, on board: NSPasteboard, expected: Int, undo: Bool = false) -> Bool {
        guard !new.isEmpty, new.utf8.count <= Self.limit, board.changeCount == expected else {return false}
        let owner = board.clearContents()
        guard board.changeCount == owner, board.setString(new,forType:.string),
              board.changeCount == owner, board.string(forType:.string)==new,
              board.changeCount == owner else {return false}
        if undo { _ = history.popLast() }
        else if !text.isEmpty { history.append(text); if history.count > 20 {history.removeFirst()} }
        text=new;revision=owner;fresh=Date()
        return true
    }
}

func readable(_ b: NSPasteboard) -> Bool {
    guard let types=b.types, types.contains(.string) else { return false }
    return !types.contains {
        let type=$0.rawValue.lowercased()
        return ["concealed","transient","autogenerated","password","1password","public.file-url","promised-file"].contains(where:type.contains)
    }
}
func textFrom(_ b:NSPasteboard) -> String? {
    guard readable(b), let s=b.string(forType:.string), !s.trimmingCharacters(in:.whitespacesAndNewlines).isEmpty,
          s.utf8.count <= Draft.limit else {return nil}
    return s
}
func panelRect(_ a:NSRect,_ size:NSSize,_ screen:NSRect,below:Bool) -> NSRect {
    let fitsTop = a.maxY + size.height + 18 < screen.maxY
    let fitsBottom = a.minY - size.height - 18 > screen.minY
    let useBottom = fitsBottom && (below || !fitsTop)
    let y = useBottom ? a.minY - 10 - size.height : a.maxY + 10
    return NSRect(x:min(max(screen.minX+8,a.midX-size.width/2),screen.maxX-size.width-8),
                  y:min(max(screen.minY+8,y),screen.maxY-size.height-8),width:size.width,height:size.height)
}
func nearBox(_ pt:NSPoint, _ a:NSRect, _ b:NSRect) -> Bool {
    if a.insetBy(dx:-9,dy:-9).contains(pt) || b.insetBy(dx:-9,dy:-9).contains(pt) {return true}
    let bottom = min(a.maxY,b.maxY), top = max(a.minY,b.minY)
    return pt.x >= min(a.minX,b.minX)-8 && pt.x <= max(a.maxX,b.maxX)+8 && pt.y >= bottom-6 && pt.y <= top+6
}

/// Track the pointer relative to the actual panel, including panels shifted at screen edges.
/// No global event monitor is needed. The caller supplies monotonic time for each sample.
struct PreviewPath {
    private var previous: NSPoint
    private var moved = false
    private var outsideSince: TimeInterval?
    private var approachingUntil: TimeInterval?

    init(start: NSPoint) { previous = start }

    mutating func shouldDismiss(at point: NSPoint, anchor: NSRect,
                                panel: NSRect, now: TimeInterval) -> Bool {
        // Keyboard selections can start several screens away from a stationary pointer.
        if !moved {
            guard hypot(previous.x-point.x, previous.y-point.y) > 3 else { return false }
            moved = true
        }
        defer { previous = point }
        if nearBox(point, anchor, panel) {
            outsideSince = nil
            approachingUntil = nil
            return false
        }

        func distance(_ p: NSPoint) -> CGFloat {
            let dx = max(panel.minX-p.x, 0, p.x-panel.maxX)
            let dy = max(panel.minY-p.y, 0, p.y-panel.maxY)
            return hypot(dx, dy)
        }
        let progress = distance(previous) - distance(point)
        if progress > 0.25 {
            // Keep the preview alive throughout the journey, including brief trackpad pauses.
            approachingUntil = now + 0.35
            outsideSince = nil
            return false
        }
        if progress < -0.25 { approachingUntil = nil }
        if let until = approachingUntil, now < until { return false }
        if let since = outsideSince { return now-since >= 0.13 }
        outsideSince = now
        return false
    }
}
