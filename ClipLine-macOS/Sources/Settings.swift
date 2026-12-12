import AppKit
import ServiceManagement

enum WindLevel: String, Codable, CaseIterable, Identifiable {
    case off = "Off", light = "Light", medium = "Medium"
    var id: String { rawValue }
    var label: String {
        switch self {
        case .off: return Loc.t("WindOff")
        case .light: return Loc.t("WindLight")
        case .medium: return Loc.t("WindMedium")
        }
    }
}

enum AppTheme: String, Codable, CaseIterable, Identifiable {
    case system = "System", light = "Light", dark = "Dark"
    var id: String { rawValue }
    var label: String {
        switch self {
        case .system: return Loc.t("ThemeSystem")
        case .light: return Loc.t("ThemeLight")
        case .dark: return Loc.t("ThemeDark")
        }
    }
    /// nil = follow macOS.
    var appearance: NSAppearance? {
        switch self {
        case .system: return nil
        case .light: return NSAppearance(named: .aqua)
        case .dark: return NSAppearance(named: .darkAqua)
        }
    }
}

enum DeploySpeed: String, Codable, CaseIterable, Identifiable {
    case slow = "Slow", normal = "Normal", fast = "Fast"
    var id: String { rawValue }
    var label: String {
        switch self {
        case .slow: return Loc.t("SpeedSlow")
        case .normal: return Loc.t("SpeedNormal")
        case .fast: return Loc.t("SpeedFast")
        }
    }
}

/// Same JSON schema as the Windows build (settings.json).
struct SettingsData: Codable, Equatable {
    var maxItems = 20
    var wind = WindLevel.medium
    var speed = DeploySpeed.normal
    var theme = AppTheme.system
    var language: String? = nil      // "nl", "en", "tr" or nil = system
    var tabPosition: Double = 0      // fraction of the visible screen height, 0 = default
    var launchAtStartup = false
    var captureClipboard = true
    var openOnHover = false
    var alwaysShowTab = false
    var watchDesktop = true
    var customFolder: String? = nil
    var firstRun = true
    var checkUpdates = true
    var captureTextCopies = false

    enum CodingKeys: String, CodingKey {
        case maxItems = "MaxItems", wind = "Wind", speed = "Speed", theme = "Theme", language = "Language", tabPosition = "TabPosition",
             launchAtStartup = "LaunchAtStartup",
             captureClipboard = "CaptureClipboard", openOnHover = "OpenOnHover", alwaysShowTab = "AlwaysShowTab",
             watchDesktop = "WatchDesktop", customFolder = "CustomFolder", firstRun = "FirstRun", checkUpdates = "CheckUpdates", captureTextCopies = "CaptureTextCopies"
    }

    init() {}

    init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        maxItems = (try? c.decode(Int.self, forKey: .maxItems)) ?? 20
        wind = (try? c.decode(WindLevel.self, forKey: .wind)) ?? .medium
        speed = (try? c.decode(DeploySpeed.self, forKey: .speed)) ?? .normal
        theme = (try? c.decode(AppTheme.self, forKey: .theme)) ?? .system
        language = try? c.decode(String.self, forKey: .language)
        tabPosition = (try? c.decode(Double.self, forKey: .tabPosition)) ?? 0
        launchAtStartup = (try? c.decode(Bool.self, forKey: .launchAtStartup)) ?? false
        captureClipboard = (try? c.decode(Bool.self, forKey: .captureClipboard)) ?? true
        openOnHover = (try? c.decode(Bool.self, forKey: .openOnHover)) ?? false
        alwaysShowTab = (try? c.decode(Bool.self, forKey: .alwaysShowTab)) ?? false
        watchDesktop = (try? c.decode(Bool.self, forKey: .watchDesktop)) ?? true
        customFolder = try? c.decode(String.self, forKey: .customFolder)
        firstRun = (try? c.decode(Bool.self, forKey: .firstRun)) ?? true
        checkUpdates = (try? c.decode(Bool.self, forKey: .checkUpdates)) ?? true
        captureTextCopies = (try? c.decode(Bool.self, forKey: .captureTextCopies)) ?? false
    }
}

enum AppPaths {
    static var support: URL {
        let base = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
        return base.appendingPathComponent("ClipLine", isDirectory: true)
    }
    static var clips: URL { support.appendingPathComponent("Clips", isDirectory: true) }
    static var settingsFile: URL { support.appendingPathComponent("settings.json") }
}

/// Observable wrapper: every change is written to ~/Library/Application Support/ClipLine/settings.json.
final class AppSettings: ObservableObject {
    static let allowedMax = [10, 20, 30, 50]

    @Published var data: SettingsData {
        didSet {
            guard data != oldValue else { return }
            save()
            if data.launchAtStartup != oldValue.launchAtStartup { applyLoginItem() }
            onChange?(oldValue)
        }
    }

    var onChange: ((SettingsData) -> Void)?

    init() {
        var d = SettingsData()
        if let raw = try? Data(contentsOf: AppPaths.settingsFile),
           let loaded = try? JSONDecoder().decode(SettingsData.self, from: raw) {
            d = loaded
        }
        if !AppSettings.allowedMax.contains(d.maxItems) { d.maxItems = 20 }
        if let f = d.customFolder, !FileManager.default.fileExists(atPath: f) { d.customFolder = nil }
        data = d
    }

    func save() {
        do {
            try FileManager.default.createDirectory(at: AppPaths.support, withIntermediateDirectories: true)
            let enc = JSONEncoder()
            enc.outputFormatting = [.prettyPrinted, .sortedKeys]
            try enc.encode(data).write(to: AppPaths.settingsFile, options: .atomic)
        } catch { NSLog("ClipLine: settings save failed: \(error)") }
    }

    private func applyLoginItem() {
        do {
            if data.launchAtStartup { try SMAppService.mainApp.register() }
            else { try SMAppService.mainApp.unregister() }
        } catch { NSLog("ClipLine: login item failed: \(error)") }
    }
}
