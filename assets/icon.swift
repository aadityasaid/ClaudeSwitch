// Draws the Claude Switch app icon.
//   swift icon.swift out.png   -> 2048x2048 PNG (macOS .icns is made from this)
//   swift icon.swift out.ico   -> multi-size Windows icon (16-64 px BMP frames + 256 px PNG)
import AppKit

/// Draws the icon into a 1024x1024 coordinate space.
func drawIcon(small: Bool) {
    let size: CGFloat = 1024
    let inset: CGFloat = small ? 24 : 80
    let rect = NSRect(x: inset, y: inset, width: size - 2 * inset, height: size - 2 * inset)
    let path = NSBezierPath(roundedRect: rect, xRadius: 190, yRadius: 190)
    let grad = NSGradient(starting: NSColor(calibratedRed: 0.85, green: 0.47, blue: 0.34, alpha: 1),
                          ending: NSColor(calibratedRed: 0.45, green: 0.22, blue: 0.75, alpha: 1))!
    grad.draw(in: path, angle: -60)

    let para = NSMutableParagraphStyle(); para.alignment = .center
    if small {
        // Tiny sizes: just a big ">_" so it stays readable.
        let big: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 560, weight: .heavy),
            .foregroundColor: NSColor.white, .paragraphStyle: para]
        NSString(string: ">_").draw(in: NSRect(x: 0, y: 150, width: size, height: 700), withAttributes: big)
        return
    }
    let big: [NSAttributedString.Key: Any] = [
        .font: NSFont.systemFont(ofSize: 380, weight: .heavy),
        .foregroundColor: NSColor.white, .paragraphStyle: para]
    NSString(string: ">_").draw(in: NSRect(x: 80, y: 330, width: size - 160, height: 460), withAttributes: big)
    let label: [NSAttributedString.Key: Any] = [
        .font: NSFont.systemFont(ofSize: 110, weight: .bold),
        .foregroundColor: NSColor.white.withAlphaComponent(0.9), .paragraphStyle: para]
    NSString(string: "SWITCH").draw(in: NSRect(x: 80, y: 170, width: size - 160, height: 160), withAttributes: label)
}

/// Renders the icon at an exact pixel size.
func render(_ px: Int) -> NSBitmapImageRep {
    let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: px, pixelsHigh: px,
                               bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
                               colorSpaceName: .deviceRGB, bytesPerRow: px * 4, bitsPerPixel: 32)!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
    NSGraphicsContext.current?.imageInterpolation = .high
    let scale = CGFloat(px) / 1024
    NSAffineTransform(transform: { let t = NSAffineTransform(); t.scale(by: scale); return t }() as AffineTransform).concat()
    drawIcon(small: px <= 48)
    NSGraphicsContext.restoreGraphicsState()
    return rep
}

/// 32-bit BMP (DIB) frame for an ICO: BITMAPINFOHEADER + bottom-up BGRA + AND mask.
func bmpFrame(_ rep: NSBitmapImageRep) -> Data {
    let px = rep.pixelsWide
    var d = Data()
    func u32(_ v: UInt32) { var x = v.littleEndian; d.append(Data(bytes: &x, count: 4)) }
    func u16(_ v: UInt16) { var x = v.littleEndian; d.append(Data(bytes: &x, count: 2)) }
    u32(40); u32(UInt32(px)); u32(UInt32(px * 2)); u16(1); u16(32); u32(0)
    u32(UInt32(px * px * 4)); u32(0); u32(0); u32(0); u32(0)
    let bytes = rep.bitmapData!
    for y in stride(from: px - 1, through: 0, by: -1) {
        for x in 0..<px {
            let i = y * rep.bytesPerRow + x * 4
            var r = Int(bytes[i]), g = Int(bytes[i + 1]), b = Int(bytes[i + 2])
            let a = Int(bytes[i + 3])
            if a > 0 && a < 255 { r = r * 255 / a; g = g * 255 / a; b = b * 255 / a } // un-premultiply
            d.append(contentsOf: [UInt8(min(b, 255)), UInt8(min(g, 255)), UInt8(min(r, 255)), UInt8(a)])
        }
    }
    d.append(Data(count: ((px + 31) / 32) * 4 * px)) // AND mask (unused with alpha)
    return d
}

func writeICO(to url: URL) {
    let sizes = [16, 24, 32, 48, 64, 256]
    let frames: [Data] = sizes.map { px in
        let rep = render(px)
        return px == 256 ? rep.representation(using: .png, properties: [:])! : bmpFrame(rep)
    }
    var d = Data()
    func u32(_ v: UInt32) { var x = v.littleEndian; d.append(Data(bytes: &x, count: 4)) }
    func u16(_ v: UInt16) { var x = v.littleEndian; d.append(Data(bytes: &x, count: 2)) }
    u16(0); u16(1); u16(UInt16(sizes.count))
    var offset = 6 + 16 * sizes.count
    for (px, frame) in zip(sizes, frames) {
        d.append(UInt8(px == 256 ? 0 : px)); d.append(UInt8(px == 256 ? 0 : px)); d.append(0); d.append(0)
        u16(1); u16(32); u32(UInt32(frame.count)); u32(UInt32(offset))
        offset += frame.count
    }
    frames.forEach { d.append($0) }
    try! d.write(to: url)
}

let out = URL(fileURLWithPath: CommandLine.arguments[1])
if out.pathExtension.lowercased() == "ico" {
    writeICO(to: out)
} else {
    try! render(2048).representation(using: .png, properties: [:])!.write(to: out)
}
