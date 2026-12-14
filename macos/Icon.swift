import AppKit
for size in [16,32,128,256,512] {
    for factor in 1...2 {
        let n=size*factor
        let rep=NSBitmapImageRep(bitmapDataPlanes:nil,pixelsWide:n,pixelsHigh:n,bitsPerSample:8,samplesPerPixel:4,hasAlpha:true,isPlanar:false,colorSpaceName:.deviceRGB,bytesPerRow:0,bitsPerPixel:0)!
        NSGraphicsContext.saveGraphicsState()
        let context=NSGraphicsContext(bitmapImageRep:rep)!
        NSGraphicsContext.current=context
        context.cgContext.scaleBy(x:CGFloat(n)/36,y:CGFloat(n)/36)
        NSColor(srgbRed:0.01,green:0.43,blue:0.35,alpha:1).setFill()
        NSBezierPath(roundedRect:NSRect(x:2,y:2,width:32,height:32),xRadius:8,yRadius:8).fill()
        func line(_ start:NSPoint,_ end:NSPoint,_ color:NSColor) {
            let p=NSBezierPath();p.lineWidth=2.4;p.lineCapStyle = .round;p.move(to:start);p.line(to:end);color.setStroke();p.stroke()
        }
        for (y,w) in [(24,10),(18,6),(12,6)] {line(NSPoint(x:9,y:y),NSPoint(x:9+w,y:y),.white)}
        let mint=NSColor(srgbRed:0.55,green:0.94,blue:0.80,alpha:1)
        line(NSPoint(x:24,y:9),NSPoint(x:24,y:20),mint);line(NSPoint(x:18.5,y:14.5),NSPoint(x:29.5,y:14.5),mint)
        NSGraphicsContext.restoreGraphicsState()
        let suffix=factor==1 ? "" : "@2x"
        try rep.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:"build/Brand.iconset/icon_\(size)x\(size)\(suffix).png"))
    }
}
