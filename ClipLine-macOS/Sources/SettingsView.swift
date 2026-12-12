import AppKit
import SwiftUI

struct SettingsView: View {
    @ObservedObject var settings: AppSettings
    @ObservedObject var updater = Updater.shared
    var close: () -> Void

    private var langBinding: Binding<String> {
        Binding(get: { settings.data.language ?? "" },
                set: { settings.data.language = $0.isEmpty ? nil : $0 })
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack(spacing: 12) {
                Image(nsImage: NSApp.applicationIconImage)
                    .resizable().frame(width: 48, height: 48)
                VStack(alignment: .leading, spacing: 2) {
                    Text("ClipLine").font(.system(size: 21, weight: .semibold))
                    Text(Loc.t("SetTagline")).foregroundColor(.secondary)
                }
            }

            GroupBox(label: Text(Loc.t("SecLine")).font(.caption.weight(.semibold))) {
                VStack(spacing: 10) {
                    row(Loc.t("LangTitle"), Loc.t("LangSub")) {
                        Picker("", selection: langBinding) {
                            Text("\(Loc.t("Auto")) (\(Loc.resolve(nil).uppercased()))").tag("")
                            ForEach(Loc.languages, id: \.code) { l in Text(l.name).tag(l.code) }
                        }
                    }
                    row(Loc.t("ThemeTitle"), Loc.t("ThemeSub")) {
                        Picker("", selection: $settings.data.theme) {
                            ForEach(AppTheme.allCases) { Text($0.label).tag($0) }
                        }
                    }
                    row(Loc.t("MaxTitle"), Loc.t("MaxSub")) {
                        Picker("", selection: $settings.data.maxItems) {
                            ForEach(AppSettings.allowedMax, id: \.self) { Text("\($0)").tag($0) }
                        }
                    }
                    row(Loc.t("SpeedTitle"), Loc.t("SpeedSub")) {
                        Picker("", selection: $settings.data.speed) {
                            ForEach(DeploySpeed.allCases) { Text($0.label).tag($0) }
                        }
                    }
                    row(Loc.t("WindTitle"), Loc.t("WindSub")) {
                        Picker("", selection: $settings.data.wind) {
                            ForEach(WindLevel.allCases) { Text($0.label).tag($0) }
                        }
                    }
                }
                .padding(8)
            }

            GroupBox(label: Text(Loc.t("SecBehavior")).font(.caption.weight(.semibold))) {
                VStack(alignment: .leading, spacing: 8) {
                    Toggle(Loc.t("ChkClipboard"), isOn: $settings.data.captureClipboard)
                    Toggle(Loc.t("ChkClipText"), isOn: $settings.data.captureTextCopies)
                        .padding(.leading, 18).disabled(!settings.data.captureClipboard)
                    Toggle(Loc.t("ChkAutostart"), isOn: $settings.data.launchAtStartup)
                    Toggle(Loc.t("ChkAlwaysTab"), isOn: $settings.data.alwaysShowTab)
                    Toggle(Loc.t("ChkHover"), isOn: $settings.data.openOnHover)
                    Toggle(Loc.t("ChkDesktop"), isOn: $settings.data.watchDesktop)
                    Toggle(Loc.t("ChkAutoUpdate"), isOn: $settings.data.checkUpdates)
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(8)
            }

            GroupBox(label: Text(Loc.t("SecFolder")).font(.caption.weight(.semibold))) {
                VStack(alignment: .leading, spacing: 8) {
                    HStack {
                        Text(settings.data.customFolder ?? Loc.t("NoCustomFolder"))
                            .lineLimit(1).truncationMode(.middle)
                            .frame(maxWidth: .infinity, alignment: .leading)
                        Button(Loc.t("Pick")) { pickFolder() }
                        Button(Loc.t("Default")) { settings.data.customFolder = nil }
                    }
                    Text(Loc.t("Watching") + "\n• " + ScreenshotWatcher.activeFolders(settings.data).map(\.path).joined(separator: "\n• "))
                        .font(.caption).foregroundColor(.secondary)
                }
                .padding(8)
            }

            HStack {
                VStack(alignment: .leading, spacing: 2) {
                    Text("ClipLine \(updater.current)")
                    if !updateStatus.isEmpty { Text(updateStatus) }
                }
                .font(.caption).foregroundColor(.secondary)
                Spacer()
                Button(updater.updateAvailable ? Loc.t("UpdInstall") : Loc.t("UpdCheck")) {
                    if updater.updateAvailable { updater.install() } else { updater.check() }
                }
                .disabled(updater.checking || updater.installing)
                Button(Loc.t("Done"), action: close).keyboardShortcut(.defaultAction)
            }

            Text("Created by GKR Studio")
                .font(.system(size: 11.5, weight: .semibold))
                .foregroundColor(.secondary)
                .frame(maxWidth: .infinity)
                .padding(.top, 4)
        }
        .padding(22)
        .frame(width: 500)
    }

    private var updateStatus: String {
        if updater.installing { return Loc.t("UpdInstalling") }
        if updater.checking { return Loc.t("UpdChecking") }
        if updater.updateAvailable, let v = updater.latest { return Loc.t("UpdAvailable").replacingOccurrences(of: "{0}", with: v) }
        if updater.failed { return Loc.t("UpdFailed") }
        return updater.latest == nil ? "" : Loc.t("UpdLatest")
    }

    private func row<C: View>(_ title: String, _ sub: String, @ViewBuilder control: () -> C) -> some View {
        HStack {
            VStack(alignment: .leading, spacing: 1) {
                Text(title)
                Text(sub).font(.caption).foregroundColor(.secondary)
            }
            Spacer()
            control().labelsHidden().frame(width: 150)
        }
    }

    private func pickFolder() {
        let p = NSOpenPanel()
        p.canChooseDirectories = true
        p.canChooseFiles = false
        p.allowsMultipleSelection = false
        p.message = Loc.t("PickTitle")
        if p.runModal() == .OK, let url = p.url { settings.data.customFolder = url.path }
    }
}
