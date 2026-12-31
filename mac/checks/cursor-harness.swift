// Appended to main.swift (without its last lines) by cursor-check.sh. Not part of SnapNote.app.
//
// Shows the real capture overlay on a plain grey picture, moves the pointer from the middle of the screen
// to the very top at several places, and prints which cursor macOS is showing at each step.
// It never clicks, types or captures the screen. It waits until the Mac has been left alone for a minute,
// stops as soon as somebody else moves the pointer, and always closes itself.

func say(_ s: String) { print(s); fflush(stdout) }
@_silgen_name("CGCursorIsVisible") func cursorIsVisibleC() -> Int32   // Swift hides this C function

// Lets this process set the pointer while another app is active (WindowServer connection property).
func allowBackgroundCursor() -> String {
    typealias Main = @convention(c) () -> Int32
    typealias SetProp = @convention(c) (Int32, Int32, CFString, CFTypeRef) -> Int32
    let h = UnsafeMutableRawPointer(bitPattern: -2)   // RTLD_DEFAULT
    guard let a = dlsym(h, "CGSMainConnectionID"), let b = dlsym(h, "CGSSetConnectionProperty") else { return "not available" }
    let cid = unsafeBitCast(a, to: Main.self)()
    return "result \(unsafeBitCast(b, to: SetProp.self)(cid, cid, "SetsCursorInBackground" as CFString, kCFBooleanTrue))"
}

final class CursorCheck {
    let variant = ProcessInfo.processInfo.environment["VARIANT"] ?? "asis"
    let app = AppController()
    var points: [CGPoint] = []      // global, top-left origin
    var labels: [String] = []
    var screen = NSScreen.main ?? NSScreen.screens[0]
    var home = CGPoint.zero
    var bad = 0, i = 0
    var start = Date()

    func at(_ p: CGPoint) -> CGPoint { return CGPoint(x: p.x, y: NSScreen.screens[0].frame.maxY - p.y) }

    func name(_ c: NSCursor?) -> String {
        guard let c = c else { return "none" }
        let d = c.image.tiffRepresentation
        for (n, k) in [("crosshair", NSCursor.crosshair), ("arrow", NSCursor.arrow), ("iBeam", NSCursor.iBeam), ("hand", NSCursor.pointingHand)]
            where k.hotSpot == c.hotSpot && k.image.size == c.image.size && k.image.tiffRepresentation == d { return n }
        return "other(size \(c.image.size.width)x\(c.image.size.height), hotspot \(c.hotSpot.x),\(c.hotSpot.y))"
    }

    func topWindow(_ p: CGPoint) -> String {
        let info = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []
        for w in info {
            guard let bd = w[kCGWindowBounds as String] as? NSDictionary, let r = CGRect(dictionaryRepresentation: bd as CFDictionary),
                  r.contains(p) else { continue }
            return "\(w[kCGWindowOwnerName as String] as? String ?? "?")@\((w[kCGWindowLayer as String] as? NSNumber)?.intValue ?? 0)"
        }
        return "nothing"
    }

    func move(_ p: CGPoint) {
        CGEvent(mouseEventSource: nil, mouseType: .mouseMoved, mouseCursorPosition: p, mouseButton: .left)?.post(tap: .cghidEventTap)
    }

    func finish(_ code: Int32) {
        app.overlay?.orderOut(nil)
        CGWarpMouseCursorPosition(home)
        exit(code)
    }

    func run() {
        let any = CGEventType(rawValue: ~0)!
        // IDLE_OK is set by cursor-check.sh for the later runs of one series, which follow each other directly.
        if ProcessInfo.processInfo.environment["IDLE_OK"] == nil, CGEventSource.secondsSinceLastEventType(.combinedSessionState, eventType: any) < 60 { say("SKIPPED: the Mac is in use"); exit(3) }
        DispatchQueue.main.asyncAfter(deadline: .now() + 40) { say("TIMED OUT"); self.finish(4) }
        Theme.load("system")
        home = at(NSEvent.mouseLocation)
        let f = screen.frame
        let top = NSScreen.screens[0].frame.maxY - f.maxY
        say("variant \(variant), macOS \(ProcessInfo.processInfo.operatingSystemVersionString), screen \(f), visible \(screen.visibleFrame), notch inset \(screen.safeAreaInsets.top)")
        // Four seconds in the middle first, so losing the crosshair over time isn't mistaken for the top edge.
        for k in 0..<12 {
            points.append(CGPoint(x: f.minX + f.width * 0.4 + CGFloat(k % 2) * 40, y: top + f.height * 0.5))
            labels.append("middle \(k)")
        }
        for (n, fx) in [("left", 0.12), ("centre", 0.5)] {
            for y in [300.0, 60, 30, 15, 5, 1, 0, 60, 300] {
                points.append(CGPoint(x: f.minX + f.width * CGFloat(fx), y: top + CGFloat(y)))
                labels.append("\(n) y=\(Int(y))")
            }
        }
        start = Date()
        NSWorkspace.shared.notificationCenter.addObserver(forName: NSWorkspace.didActivateApplicationNotification, object: nil, queue: .main) { n in
            let a = n.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
            say(String(format: "  %.2f s: \(a?.localizedName ?? "?") became active", Date().timeIntervalSince(self.start)))
        }
        NotificationCenter.default.addObserver(forName: NSApplication.didResignActiveNotification, object: nil, queue: .main) { _ in
            say(String(format: "  %.2f s: the check lost active status", Date().timeIntervalSince(self.start)))
            if self.variant == "reactivate" { NSApp.activate(ignoringOtherApps: true); self.app.overlay?.makeKeyAndOrderFront(nil) }
        }
        if variant.hasPrefix("background") { say("background cursor: " + allowBackgroundCursor()) }
        let ctx = CGContext(data: nil, width: Int(f.width), height: Int(f.height), bitsPerComponent: 8, bytesPerRow: 0,
                            space: CGColorSpace(name: CGColorSpace.sRGB)!, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
        ctx.setFillColor(CGColor(gray: 0.6, alpha: 1)); ctx.fill(CGRect(origin: .zero, size: f.size))
        app.showOverlay(ctx.makeImage()!, screen, [])
        if variant == "background-inactive" { DispatchQueue.main.asyncAfter(deadline: .now() + 1.5) { NSApp.deactivate() } }
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.8) {
            say("overlay frame \(self.app.overlay?.frame ?? .zero), app active \(NSApp.isActive), overlay key \(self.app.overlay?.isKeyWindow ?? false)")
            self.step()
        }
    }

    func step() {
        if i >= points.count { say(bad == 0 ? "PASS" : "FAIL: \(bad) of \(points.count) places without the crosshair"); finish(bad == 0 ? 0 : 1) }
        let p = points[i]
        move(p)
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.35) {
            let now = self.at(NSEvent.mouseLocation)
            if abs(now.x - p.x) > 4 || abs(now.y - p.y) > 4 {
                say(self.i == 0 ? "BLOCKED: macOS did not let this check move the pointer (Accessibility)" : "STOPPED: the pointer was moved by somebody else (at \(now), expected \(p))")
                self.finish(3)
            }
            if self.app.overlay == nil { say("STOPPED: the overlay was closed"); self.finish(3) }
            let c = self.name(NSCursor.currentSystem)
            if c != "crosshair" { self.bad += 1 }
            say("\(self.labels[self.i]): system \(c), app \(self.name(NSCursor.current)), visible \(cursorIsVisibleC() != 0), active \(NSApp.isActive), key \(self.app.overlay?.isKeyWindow ?? false), front \(NSWorkspace.shared.frontmostApplication?.localizedName ?? "?"), on top \(self.topWindow(p))")
            self.i += 1
            self.step()
        }
    }
}

let checkApp = NSApplication.shared
checkApp.setActivationPolicy(.accessory)
let check = CursorCheck()
DispatchQueue.main.async { check.run() }
checkApp.run()
