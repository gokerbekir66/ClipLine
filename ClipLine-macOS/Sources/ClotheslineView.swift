import AppKit
import SwiftUI

struct LineActions {
    var copy: (ScreenshotItem) -> Void
    var open: (ScreenshotItem) -> Void
    var reveal: (ScreenshotItem) -> Void
    var remove: (ScreenshotItem) -> Void
    var beginDrag: () -> Void
    var close: () -> Void
    var settings: () -> Void
    var folder: () -> Void
}

/// The band: shade, rope (Canvas) and the hanging cards. Re-rendered every physics frame.
struct ClotheslineView: View {
    @ObservedObject var engine: LineEngine
    @ObservedObject var store: ScreenshotStore
    @ObservedObject var settings: AppSettings
    let actions: LineActions

    var body: some View {
        let pc = min(max(engine.p, 0), 1)
        let chrome = min(max((engine.p - 0.55) / 0.45, 0), 1)

        ZStack(alignment: .topLeading) {
            // click on empty space rolls the line up
            Color.black.opacity(0.001)
                .contentShape(Rectangle())
                .onTapGesture { actions.close() }

            LinearGradient(stops: [
                .init(color: .black.opacity(0), location: 0),
                .init(color: .black.opacity(0.18), location: 0.25),
                .init(color: .black.opacity(0.15), location: 0.7),
                .init(color: .black.opacity(0), location: 1)
            ], startPoint: .top, endPoint: .bottom)
            .opacity(pc)
            .allowsHitTesting(false)

            Canvas { ctx, _ in
                let path = engine.ropePath
                ctx.stroke(path.offsetBy(dx: 0, dy: 5), with: .color(.black.opacity(0.22)),
                           style: StrokeStyle(lineWidth: 4, lineCap: .round, lineJoin: .round))
                ctx.stroke(path, with: .color(Color(red: 0.90, green: 0.84, blue: 0.71)),
                           style: StrokeStyle(lineWidth: 3.2, lineCap: .round, lineJoin: .round))
                ctx.stroke(path, with: .color(Color(red: 0.48, green: 0.40, blue: 0.27).opacity(0.55)),
                           style: StrokeStyle(lineWidth: 3.2, lineJoin: .round, dash: [1.6, 4.2]))
            }
            .allowsHitTesting(false)

            Knob().position(x: 2, y: CGFloat(kRopeY0)).allowsHitTesting(false)
            Knob().position(x: CGFloat(engine.reach), y: CGFloat(engine.ropeEndY)).opacity(pc).allowsHitTesting(false)

            ForEach(store.items) { item in
                if let c = engine.phys(item) {
                    CardView(item: item, phys: c, actions: actions, frame: engine.frame)
                }
            }
            ForEach(engine.leaving) { entry in
                CardView(item: entry.item, phys: entry.phys, actions: actions, frame: engine.frame)
                    .allowsHitTesting(false)
            }

            if store.items.isEmpty {
                EmptyHint()
                    .opacity(chrome)
                    .position(x: CGFloat(engine.width / 2), y: CGFloat(engine.ropeY(engine.width / 2) + 64))
                    .allowsHitTesting(false)
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        .overlay(alignment: .topTrailing) {
            Toolbar(count: store.items.count, max: settings.data.maxItems, actions: actions)
                .opacity(chrome)
                .allowsHitTesting(chrome > 0.5)
                .padding(.top, 14)
                .padding(.trailing, 26)
        }
    }
}

private struct Knob: View {
    var body: some View {
        Circle()
            .fill(Color(red: 0.96, green: 0.93, blue: 0.86))
            .overlay(Circle().stroke(Color(red: 0.43, green: 0.36, blue: 0.23).opacity(0.67), lineWidth: 1.5))
            .frame(width: 12, height: 12)
    }
}

private struct EmptyHint: View {
    var body: some View {
        VStack(spacing: 3) {
            Text(Loc.t("EmptyTitle")).font(.system(size: 13, weight: .semibold))
            Text(Loc.t("EmptyText")).font(.system(size: 12)).opacity(0.72)
        }
        .foregroundColor(.white)
        .multilineTextAlignment(.center)
        .padding(.horizontal, 16).padding(.vertical, 9)
        .background(RoundedRectangle(cornerRadius: 12).fill(Color(white: 0.12).opacity(0.85)))
    }
}

private struct Toolbar: View {
    let count: Int
    let max: Int
    let actions: LineActions

    var body: some View {
        HStack(spacing: 2) {
            Text("\(count) / \(max)")
                .font(.system(size: 12))
                .foregroundColor(.white.opacity(0.85))
                .padding(.trailing, 6)
            IconButton(symbol: "folder", help: Loc.t("TbFolder"), action: actions.folder)
            IconButton(symbol: "gearshape", help: Loc.t("TbSettings"), action: actions.settings)
            IconButton(symbol: "xmark", help: Loc.t("TbClose"), action: actions.close)
        }
        .padding(.leading, 12).padding(.trailing, 3).padding(.vertical, 2)
        .background(Capsule().fill(Color(white: 0.12).opacity(0.85)))
        .overlay(Capsule().stroke(Color.white.opacity(0.19), lineWidth: 1))
    }
}

private struct IconButton: View {
    let symbol: String
    let help: String
    let action: () -> Void
    @State private var hover = false

    var body: some View {
        Button(action: action) {
            Image(systemName: symbol)
                .font(.system(size: 12, weight: .medium))
                .foregroundColor(.white.opacity(0.95))
                .frame(width: 30, height: 28)
                .background(Circle().fill(Color.white.opacity(hover ? 0.2 : 0)))
        }
        .buttonStyle(.plain)
        .onHover { hover = $0 }
        .help(help)
    }
}

/// One polaroid card with its wooden peg; pivot (kCardWidth/2, kPegGrip) sits on the rope.
struct CardView: View {
    let item: ScreenshotItem
    let phys: CardPhys
    let actions: LineActions
    let frame: Int   // forces a redraw every physics frame
    @Environment(\.colorScheme) private var scheme
    private var dark: Bool { scheme == .dark }

    private var imageHeight: CGFloat {
        let w: Double = kCardWidth - 14
        let pw = Double(item.pixelSize.width), ph = Double(item.pixelSize.height)
        let h: Double = pw > 0 ? w * ph / pw : w * 0.62
        return CGFloat(min(max(h, 64), 150))
    }

    private var totalHeight: CGFloat { imageHeight + 48 }

    private var toastOpacity: Double {
        guard let s = phys.toastStart else { return 0 }
        let t = Date().timeIntervalSince(s)
        if t < 0.12 { return t / 0.12 }
        if t < 0.95 { return 1 }
        return max(0, 1 - (t - 0.95) / 0.4)
    }

    var body: some View {
        let anchor = UnitPoint(x: 0.5, y: CGFloat(kPegGrip) / totalHeight)

        ZStack(alignment: .top) {
            VStack(alignment: .leading, spacing: 0) {
                ZStack {
                    Rectangle().fill(dark ? Color(red: 0.23, green: 0.24, blue: 0.26) : Color(red: 0.91, green: 0.90, blue: 0.87))
                    if let img = item.thumb {
                        Image(nsImage: img)
                            .resizable()
                            .interpolation(.high)
                            .aspectRatio(contentMode: .fill)
                            .frame(width: CGFloat(kCardWidth - 14), height: imageHeight, alignment: .top)
                    } else {
                        Text("\(Loc.t("NoPreview"))\n\(item.url.pathExtension.uppercased())")
                            .font(.system(size: 11)).foregroundColor(.secondary).multilineTextAlignment(.center)
                    }
                }
                .frame(width: CGFloat(kCardWidth - 14), height: imageHeight)
                .clipped()

                Text("\(Self.timeFormatter.string(from: item.date))  ·  \(item.isClip ? Loc.t("Clipboard") : item.fileName)")
                    .font(.system(size: 10.5))
                    .foregroundColor(dark ? Color(red: 0.70, green: 0.68, blue: 0.65) : Color(red: 0.43, green: 0.41, blue: 0.38))
                    .lineLimit(1)
                    .truncationMode(.tail)
                    .padding(.top, 5)
            }
            .padding(EdgeInsets(top: 8, leading: 6, bottom: 6, trailing: 6))
            .background(RoundedRectangle(cornerRadius: 3).fill(dark ? Color(red: 0.165, green: 0.172, blue: 0.192) : Color(red: 0.988, green: 0.984, blue: 0.969)))
            .overlay(RoundedRectangle(cornerRadius: 3).stroke(dark ? Color.white.opacity(0.19) : Color.black.opacity(0.13), lineWidth: 1))
            .shadow(color: .black.opacity(0.35), radius: 8, x: 0, y: 5)
            .padding(.top, 8)

            PegView().offset(y: -6)

            Text(Loc.t("Copied"))
                .font(.system(size: 11.5, weight: .semibold))
                .foregroundColor(.white)
                .padding(.horizontal, 10).padding(.vertical, 4)
                .background(Capsule().fill(Color(white: 0.12).opacity(0.93)))
                .offset(y: -36)
                .opacity(toastOpacity)
                .allowsHitTesting(false)
        }
        .frame(width: CGFloat(kCardWidth), alignment: .top)
        .contentShape(Rectangle())
        .scaleEffect(CGFloat(phys.hover.value), anchor: anchor)
        .rotationEffect(.radians(phys.angle), anchor: anchor)
        .opacity(phys.alpha)
        .offset(x: CGFloat(phys.x - kCardWidth / 2), y: CGFloat(phys.y))
        .zIndex(phys.hovered ? 1000 : 0)
        .onHover { inside in
            phys.hovered = inside
            phys.hover.target = inside ? 1.12 : 1.0
            if inside && !phys.calm { phys.pend.omega += phys.pend.theta >= 0 ? -1.5 : 1.5 }
        }
        .gesture(TapGesture(count: 2).onEnded { actions.open(item) }
            .exclusively(before: TapGesture().onEnded { phys.hop(); actions.copy(item) }))
        .onDrag {
            actions.beginDrag()
            return NSItemProvider(contentsOf: item.url) ?? NSItemProvider()
        } preview: {
            Group {
                if let img = item.thumb {
                    Image(nsImage: img).resizable().aspectRatio(contentMode: .fit).frame(width: 120)
                        .padding(4).background(Color.white).cornerRadius(4)
                } else {
                    Image(systemName: "photo").font(.system(size: 28))
                }
            }
        }
        .contextMenu {
            Button(Loc.t("MenuCopy")) { phys.hop(); actions.copy(item) }
            Button(Loc.t("MenuOpen")) { actions.open(item) }
            Button(Loc.t("MenuReveal")) { actions.reveal(item) }
            Divider()
            Button(Loc.t("MenuRemove")) { actions.remove(item) }
        }
        .help("\(item.fileName)\n\(Int(item.pixelSize.width))×\(Int(item.pixelSize.height))")
    }

    static let timeFormatter: DateFormatter = {
        let f = DateFormatter()
        f.dateFormat = "HH:mm"
        return f
    }()
}

/// Wooden clothes-peg with a metal spring around the rope (rope at y = 21 inside this 16×40 view).
struct PegView: View {
    var body: some View {
        ZStack(alignment: .topLeading) {
            RoundedRectangle(cornerRadius: 2.5)
                .fill(LinearGradient(colors: [Color(red: 0.93, green: 0.77, blue: 0.55), Color(red: 0.78, green: 0.56, blue: 0.32)],
                                     startPoint: .leading, endPoint: .trailing))
                .frame(width: 7.5, height: 40)
                .offset(x: 0.5)
            RoundedRectangle(cornerRadius: 2.5)
                .fill(LinearGradient(colors: [Color(red: 0.86, green: 0.66, blue: 0.42), Color(red: 0.66, green: 0.45, blue: 0.24)],
                                     startPoint: .leading, endPoint: .trailing))
                .frame(width: 7.5, height: 40)
                .offset(x: 8)
            Rectangle().fill(Color(red: 0.36, green: 0.23, blue: 0.11).opacity(0.6))
                .frame(width: 1, height: 40).offset(x: 7.6)
            Ellipse().stroke(Color(red: 0.49, green: 0.51, blue: 0.55), lineWidth: 1.6)
                .frame(width: 15, height: 7).offset(x: 0.5, y: 17.5)
            Ellipse().stroke(LinearGradient(colors: [Color(white: 0.95), Color(red: 0.6, green: 0.63, blue: 0.67)],
                                            startPoint: .top, endPoint: .bottom), lineWidth: 1.8)
                .frame(width: 15, height: 6).offset(x: 0.5, y: 19.5)
        }
        .frame(width: 16, height: 40, alignment: .topLeading)
        .shadow(color: .black.opacity(0.45), radius: 2, x: 0, y: 1.5)
    }
}
