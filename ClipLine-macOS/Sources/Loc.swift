import Foundation

/// Nederlands / English / Türkçe. Generated from ClipLine-Windows/Core/Loc.cs (same keys),
/// with macOS wording for shortcuts and the menu bar.
enum Loc {
    static let languages: [(code: String, name: String)] = [("nl", "Nederlands"), ("en", "English"), ("tr", "Türkçe")]

    private(set) static var current = "nl"

    /// nil/empty = follow the macOS language (fallback Dutch).
    static func set(_ code: String?) { current = resolve(code) }

    static func resolve(_ code: String?) -> String {
        let c = (code?.isEmpty == false ? code! : (Locale.preferredLanguages.first ?? "nl")).prefix(2).lowercased()
        return c == "en" || c == "tr" ? c : "nl"
    }

    static func t(_ key: String) -> String {
        guard let s = table[key] else { return key }
        switch current {
        case "en": return s.1
        case "tr": return s.2
        default: return s.0
        }
    }

    private static let table: [String: (String, String, String)] = [
        "AlreadyRunning": ("ClipLine draait al — kijk in de menubalk.", "ClipLine is already running — check the menu bar.", "ClipLine zaten çalışıyor — menü çubuğuna bakın."),
        "TrayTooltip": ("ClipLine — schermafbeeldingen aan de lijn", "ClipLine — screenshots on a line", "ClipLine — ekran görüntüsü ipi"),
        "TrayToggle": ("Lijn tonen / verbergen", "Show / hide line", "İpi göster / gizle"),
        "TrayFolder": ("Map met schermafbeeldingen openen", "Open screenshots folder", "Ekran görüntüleri klasörünü aç"),
        "TraySettings": ("Instellingen…", "Settings…", "Ayarlar…"),
        "TrayQuit": ("Afsluiten", "Quit", "Çıkış"),
        "BalloonTitle": ("ClipLine draait", "ClipLine is running", "ClipLine çalışıyor"),
        "BalloonText": ("Maak een schermafbeelding met ⌘⇧3 / ⌘⇧4: links verschijnt een pijltje, klik erop om de lijn te openen. Het menubalkpictogram opent de lijn ook.", "Take a screenshot with ⌘⇧3 / ⌘⇧4: an arrow appears on the left edge, click it to open the line. The menu-bar icon opens it too.", "⌘⇧3 / ⌘⇧4 ile ekran görüntüsü al: sol kenarda bir ok belirir, tıkla ve ipi aç. Menü çubuğu simgesi de ipi açar."),
        "TbFolder": ("Map openen", "Open folder", "Klasörü aç"),
        "TbSettings": ("Instellingen", "Settings", "Ayarlar"),
        "TbClose": ("Lijn oprollen (Esc)", "Roll up line (Esc)", "İpi topla (Esc)"),
        "EmptyTitle": ("De lijn is nog leeg", "The line is still empty", "İp şimdilik boş"),
        "EmptyText": ("Maak een schermafbeelding met ⌘⇧4 — die komt hier te hangen.", "Take a screenshot with ⌘⇧4 — it will hang here.", "⌘⇧4 ile bir ekran görüntüsü al — buraya asılır."),
        "Copied": ("✓  Gekopieerd", "✓  Copied", "✓  Kopyalandı"),
        "CardHint": ("Klik: kopiëren · Dubbelklik: openen · Slepen: delen", "Click: copy · Double-click: open · Drag: share", "Tıkla: kopyala · Çift tıkla: aç · Sürükle: paylaş"),
        "MenuCopy": ("Kopiëren", "Copy", "Kopyala"),
        "MenuOpen": ("Openen", "Open", "Aç"),
        "MenuReveal": ("Tonen in Finder", "Show in Finder", "Finder'da göster"),
        "MenuRemove": ("Van de lijn halen", "Remove from line", "İpten kaldır"),
        "Clipboard": ("Klembord", "Clipboard", "Pano"),
        "NoPreview": ("Geen voorbeeld", "No preview", "Önizleme yok"),
        "SetTitle": ("ClipLine-instellingen", "ClipLine Settings", "ClipLine Ayarları"),
        "SetTagline": ("Je schermafbeeldingen, aan de waslijn.", "Your screenshots, on the clothesline.", "Ekran görüntülerin, çamaşır ipinde."),
        "SecLine": ("LIJN", "LINE", "İP"),
        "MaxTitle": ("Maximaal aantal schermafbeeldingen", "Maximum screenshots", "Maksimum ekran görüntüsü"),
        "MaxSub": ("Hoeveel er tegelijk aan de lijn hangen", "How many hang on the line at once", "İpte aynı anda asılı kalacak sayı"),
        "WindTitle": ("Wind / animatie", "Wind / animation", "Rüzgar / animasyon"),
        "WindSub": ("Hoe sterk lijn en kaarten wapperen", "How strongly the line and cards sway", "İpin ve kartların dalgalanma şiddeti"),
        "SpeedTitle": ("Uitschietsnelheid", "Launch speed", "Fırlama hızı"),
        "SpeedSub": ("Hoe snel de lijn uitschiet en oprolt", "How fast the line shoots out and rolls up", "İpin açılma ve toplanma hızı"),
        "ThemeTitle": ("Thema", "Theme", "Tema"),
        "ThemeSub": ("Licht of donker uiterlijk", "Light or dark appearance", "Açık veya koyu görünüm"),
        "ThemeSystem": ("Systeem", "System", "Sistem"),
        "ThemeLight": ("Licht", "Light", "Açık"),
        "ThemeDark": ("Donker", "Dark", "Koyu"),
        "LangTitle": ("Taal", "Language", "Dil"),
        "LangSub": ("Taal van de app", "App language", "Uygulama dili"),
        "SecBehavior": ("GEDRAG", "BEHAVIOUR", "DAVRANIŞ"),
        "ChkClipboard": ("Schermafbeeldingen van het klembord vastleggen (⌘⌃⇧4)", "Capture screenshots copied to the clipboard (⌘⌃⇧4)", "Panoya alınan ekran görüntülerini yakala (⌘⌃⇧4)"),
        "ChkClipText": ("Ook kopieën met tekst vastleggen (bijv. uit Word, Excel of de browser)", "Also capture copies that contain text (e.g. from Word, Excel or the browser)", "Metin içeren kopyaları da yakala (ör. Word, Excel veya tarayıcıdan)"),
        "ChkAutostart": ("Automatisch starten bij inloggen", "Start automatically at login", "Oturum açılışında otomatik başlat"),
        "ChkAlwaysTab": ("Pijltje aan de rand altijd tonen (uit: alleen bij een nieuwe schermafbeelding)", "Always show the edge arrow (off: only after a new screenshot)", "Kenardaki ok her zaman görünsün (kapalı: sadece yeni ekran görüntüsünde)"),
        "ChkHover": ("Lijn openen als de muis het pijltje raakt", "Open the line when the mouse touches the arrow", "Fare kenardaki oka gelince ipi aç"),
        "ChkDesktop": ("Ook het bureaublad volgen", "Also watch the desktop", "Masaüstünü de izle"),
        "SecFolder": ("GEVOLGDE MAP", "WATCHED FOLDER", "İZLENEN KLASÖR"),
        "Pick": ("Kiezen…", "Choose…", "Seç…"),
        "Default": ("Standaard", "Default", "Varsayılan"),
        "NoCustomFolder": ("(alleen de standaardmappen)", "(default folders only)", "(yalnızca varsayılan klasörler)"),
        "Watching": ("Nu gevolgd:", "Currently watching:", "Şu an izlenenler:"),
        "PickTitle": ("Kies de map met schermafbeeldingen", "Choose the screenshots folder", "İzlenecek ekran görüntüsü klasörünü seç"),
        "Done": ("Klaar", "Done", "Tamam"),
        "SettingsFile": ("instellingen", "settings", "ayarlar"),
        "Auto": ("Systeem", "System", "Sistem"),
        "WindOff": ("Uit", "Off", "Kapalı"),
        "WindLight": ("Licht", "Light", "Hafif"),
        "WindMedium": ("Gemiddeld", "Medium", "Orta"),
        "SpeedSlow": ("Langzaam", "Slow", "Yavaş"),
        "SpeedNormal": ("Normaal", "Normal", "Normal"),
        "SpeedFast": ("Snel", "Fast", "Hızlı"),
        "ChkAutoUpdate": ("Automatisch op updates controleren", "Check for updates automatically", "Güncellemeleri otomatik denetle"),
        "UpdCheck": ("Nu controleren", "Check now", "Şimdi denetle"),
        "UpdChecking": ("Controleren…", "Checking…", "Denetleniyor…"),
        "UpdLatest": ("Je hebt de nieuwste versie.", "You have the latest version.", "En son sürümü kullanıyorsun."),
        "UpdAvailable": ("Versie {0} is beschikbaar.", "Version {0} is available.", "{0} sürümü hazır."),
        "UpdInstall": ("Nu bijwerken", "Update now", "Şimdi güncelle"),
        "UpdInstalling": ("Update wordt geïnstalleerd…", "Installing update…", "Güncelleme kuruluyor…"),
        "UpdFailed": ("Kon niet op updates controleren.", "Could not check for updates.", "Güncellemeler denetlenemedi."),
        "TrayUpdate": ("Bijwerken naar {0}", "Update to {0}", "{0} sürümüne güncelle"),
        "BalloonUpdTitle": ("ClipLine-update beschikbaar", "ClipLine update available", "ClipLine güncellemesi var"),
        "BalloonUpdText": ("Versie {0} staat klaar. Klik hier om bij te werken.", "Version {0} is ready. Click here to update.", "{0} sürümü hazır. Güncellemek için tıkla."),
    ]
}
