import AppKit

let size: CGFloat = 1024
let img = NSImage(size: NSSize(width: size, height: size))
img.lockFocus()
let rect = NSRect(x: 80, y: 80, width: size - 160, height: size - 160)
let path = NSBezierPath(roundedRect: rect, xRadius: 190, yRadius: 190)
let grad = NSGradient(starting: NSColor(calibratedRed: 0.85, green: 0.47, blue: 0.34, alpha: 1),
                      ending: NSColor(calibratedRed: 0.45, green: 0.22, blue: 0.75, alpha: 1))!
grad.draw(in: path, angle: -60)

let para = NSMutableParagraphStyle(); para.alignment = .center
let big: [NSAttributedString.Key: Any] = [
  .font: NSFont.systemFont(ofSize: 380, weight: .heavy),
  .foregroundColor: NSColor.white, .paragraphStyle: para]
NSString(string: ">_").draw(in: NSRect(x: 80, y: 330, width: size - 160, height: 460), withAttributes: big)
let small: [NSAttributedString.Key: Any] = [
  .font: NSFont.systemFont(ofSize: 110, weight: .bold),
  .foregroundColor: NSColor.white.withAlphaComponent(0.9), .paragraphStyle: para]
NSString(string: "SWITCH").draw(in: NSRect(x: 80, y: 170, width: size - 160, height: 160), withAttributes: small)
img.unlockFocus()

let rep = NSBitmapImageRep(data: img.tiffRepresentation!)!
try! rep.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: CommandLine.arguments[1]))
