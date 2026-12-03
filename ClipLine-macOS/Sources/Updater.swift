import AppKit

/// In-app updates: asks GitHub for the latest release and, on request, runs the same one-line installer
/// as the README (it quits ClipLine, replaces /Applications/ClipLine.app and opens it again).
final class Updater: ObservableObject {
    static let shared = Updater()

    private static let api = URL(string: "https://api.github.com/repos/gokerbekir66/ClipLine/releases/latest")!
    private static let installer = "https://github.com/gokerbekir66/ClipLine/releases/latest/download/install-mac.sh"

    let current: String = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "1.0.0"

    /// Latest released version, nil until a check succeeded.
    @Published private(set) var latest: String?
    @Published private(set) var checking = false
    @Published private(set) var failed = false
    @Published private(set) var installing = false

    /// Called on the main thread after every check.
    var onChange: (() -> Void)?

    var updateAvailable: Bool { latest.map { Updater.compare($0, current) > 0 } ?? false }

    private static func parts(_ s: String) -> [Int] {
        s.trimmingCharacters(in: CharacterSet(charactersIn: "vV")).split(separator: ".").map { Int($0) ?? 0 }
    }

    static func compare(_ a: String, _ b: String) -> Int {
        let x = parts(a), y = parts(b)
        for i in 0..<max(x.count, y.count) {
            let p = i < x.count ? x[i] : 0, q = i < y.count ? y[i] : 0
            if p != q { return p < q ? -1 : 1 }
        }
        return 0
    }

    func check() {
        guard !checking else { return }
        checking = true
        failed = false
        var req = URLRequest(url: Updater.api, timeoutInterval: 15)
        req.setValue("ClipLine-Updater", forHTTPHeaderField: "User-Agent")
        req.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")
        URLSession.shared.dataTask(with: req) { data, _, _ in
            var tag: String?
            if let data = data, let obj = try? JSONSerialization.jsonObject(with: data) as? [String: Any] {
                tag = obj["tag_name"] as? String
            }
            DispatchQueue.main.async {
                self.checking = false
                if let tag = tag {
                    self.latest = tag.trimmingCharacters(in: CharacterSet(charactersIn: "vV"))
                } else {
                    self.failed = true
                }
                self.onChange?()
            }
        }.resume()
    }

    func install() {
        installing = true
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/bin/bash")
        p.arguments = ["-c", "curl -fsSL \(Updater.installer) | bash >> \"$HOME/Library/Logs/ClipLine-update.log\" 2>&1"]
        do { try p.run() } catch { installing = false }
    }
}
