using System;
using System.Collections.Generic;
using System.Globalization;

namespace ClipLine.Core;

/// <summary>
/// Tiny localisation table: Nederlands (nl), English (en), Türkçe (tr).
/// The macOS build uses the same keys and strings (ClipLine-macOS/Sources/Loc.swift).
/// </summary>
public static class Loc
{
    public static readonly (string code, string name)[] Languages =
    {
        ("nl", "Nederlands"), ("en", "English"), ("tr", "Türkçe")
    };

    public static string Current { get; private set; } = "nl";
    public static event Action? Changed;

    /// <summary>null/empty = follow the Windows UI language (fallback Dutch).</summary>
    public static void Set(string? code)
    {
        var resolved = Resolve(code);
        if (resolved == Current) return;
        Current = resolved;
        Changed?.Invoke();
    }

    public static string Resolve(string? code)
    {
        if (!string.IsNullOrWhiteSpace(code)) return Normalize(code!);
        return Normalize(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
    }

    private static string Normalize(string c) => c switch { "en" => "en", "tr" => "tr", _ => "nl" };

    public static string T(string key)
    {
        if (!Table.TryGetValue(key, out var s)) return key;
        return Current switch { "en" => s.en, "tr" => s.tr, _ => s.nl };
    }

    private static readonly Dictionary<string, (string nl, string en, string tr)> Table = new()
    {
        ["AlreadyRunning"] = ("ClipLine draait al — kijk in het systeemvak.", "ClipLine is already running — check the system tray.", "ClipLine zaten çalışıyor — sistem tepsisine bakın."),
        ["TrayTooltip"] = ("ClipLine — schermafbeeldingen aan de lijn", "ClipLine — screenshots on a line", "ClipLine — ekran görüntüsü ipi"),
        ["TrayToggle"] = ("Lijn tonen / verbergen", "Show / hide line", "İpi göster / gizle"),
        ["TrayFolder"] = ("Map met schermafbeeldingen openen", "Open screenshots folder", "Ekran görüntüleri klasörünü aç"),
        ["TraySettings"] = ("Instellingen…", "Settings…", "Ayarlar…"),
        ["TrayQuit"] = ("Afsluiten", "Quit", "Çıkış"),
        ["BalloonTitle"] = ("ClipLine draait", "ClipLine is running", "ClipLine çalışıyor"),
        ["BalloonText"] = ("Maak een schermafbeelding met Win + Shift + S: links verschijnt een pijltje, klik erop om de lijn te openen. Het systeemvakpictogram opent de lijn ook.",
                           "Take a screenshot with Win + Shift + S: an arrow appears on the left edge, click it to open the line. The tray icon opens it too.",
                           "Win + Shift + S ile ekran görüntüsü al: sol kenarda bir ok belirir, tıkla ve ipi aç. Tepsi simgesi de ipi açar."),
        ["TbFolder"] = ("Map openen", "Open folder", "Klasörü aç"),
        ["TbSettings"] = ("Instellingen", "Settings", "Ayarlar"),
        ["TbClose"] = ("Lijn oprollen (Esc)", "Roll up line (Esc)", "İpi topla (Esc)"),
        ["EmptyTitle"] = ("De lijn is nog leeg", "The line is still empty", "İp şimdilik boş"),
        ["EmptyText"] = ("Maak een schermafbeelding met Win + Shift + S — die komt hier te hangen.", "Take a screenshot with Win + Shift + S — it will hang here.", "Win + Shift + S ile bir ekran görüntüsü al — buraya asılır."),
        ["Copied"] = ("✓  Gekopieerd", "✓  Copied", "✓  Kopyalandı"),
        ["CardHint"] = ("Klik: kopiëren · Dubbelklik: openen · Slepen: delen", "Click: copy · Double-click: open · Drag: share", "Tıkla: kopyala · Çift tıkla: aç · Sürükle: paylaş"),
        ["MenuCopy"] = ("Kopiëren", "Copy", "Kopyala"),
        ["MenuOpen"] = ("Openen", "Open", "Aç"),
        ["MenuReveal"] = ("Tonen in map", "Show in folder", "Klasörde göster"),
        ["MenuRemove"] = ("Van de lijn halen", "Remove from line", "İpten kaldır"),
        ["Clipboard"] = ("Klembord", "Clipboard", "Pano"),
        ["NoPreview"] = ("Geen voorbeeld", "No preview", "Önizleme yok"),

        ["SetTitle"] = ("ClipLine-instellingen", "ClipLine Settings", "ClipLine Ayarları"),
        ["SetTagline"] = ("Je schermafbeeldingen, aan de waslijn.", "Your screenshots, on the clothesline.", "Ekran görüntülerin, çamaşır ipinde."),
        ["SecLine"] = ("LIJN", "LINE", "İP"),
        ["MaxTitle"] = ("Maximaal aantal schermafbeeldingen", "Maximum screenshots", "Maksimum ekran görüntüsü"),
        ["MaxSub"] = ("Hoeveel er tegelijk aan de lijn hangen", "How many hang on the line at once", "İpte aynı anda asılı kalacak sayı"),
        ["WindTitle"] = ("Wind / animatie", "Wind / animation", "Rüzgar / animasyon"),
        ["WindSub"] = ("Hoe sterk lijn en kaarten wapperen", "How strongly the line and cards sway", "İpin ve kartların dalgalanma şiddeti"),
        ["SpeedTitle"] = ("Uitschietsnelheid", "Launch speed", "Fırlama hızı"),
        ["SpeedSub"] = ("Hoe snel de lijn uitschiet en oprolt", "How fast the line shoots out and rolls up", "İpin açılma ve toplanma hızı"),
        ["ThemeTitle"] = ("Thema", "Theme", "Tema"),
        ["ThemeSub"] = ("Licht of donker uiterlijk", "Light or dark appearance", "Açık veya koyu görünüm"),
        ["ThemeSystem"] = ("Systeem", "System", "Sistem"),
        ["ThemeLight"] = ("Licht", "Light", "Açık"),
        ["ThemeDark"] = ("Donker", "Dark", "Koyu"),
        ["LangTitle"] = ("Taal", "Language", "Dil"),
        ["LangSub"] = ("Taal van de app", "App language", "Uygulama dili"),
        ["SecBehavior"] = ("GEDRAG", "BEHAVIOUR", "DAVRANIŞ"),
        ["ChkClipboard"] = ("Schermafbeeldingen van het klembord vastleggen (Win + Shift + S)", "Capture screenshots copied to the clipboard (Win + Shift + S)", "Panoya alınan ekran görüntülerini yakala (Win + Shift + S)"),
        ["ChkClipText"] = ("Ook kopieën met tekst vastleggen (bijv. uit Word, Excel of de browser)", "Also capture copies that contain text (e.g. from Word, Excel or the browser)", "Metin içeren kopyaları da yakala (ör. Word, Excel veya tarayıcıdan)"),
        ["ChkAutostart"] = ("Automatisch starten met Windows", "Start automatically with Windows", "Windows açılışında otomatik başlat"),
        ["ChkAlwaysTab"] = ("Pijltje aan de rand altijd tonen (uit: alleen bij een nieuwe schermafbeelding)", "Always show the edge arrow (off: only after a new screenshot)", "Kenardaki ok her zaman görünsün (kapalı: sadece yeni ekran görüntüsünde)"),
        ["ChkHover"] = ("Lijn openen als de muis het pijltje raakt", "Open the line when the mouse touches the arrow", "Fare kenardaki oka gelince ipi aç"),
        ["ChkDesktop"] = ("Ook het bureaublad volgen", "Also watch the desktop", "Masaüstünü de izle"),
        ["SecFolder"] = ("GEVOLGDE MAP", "WATCHED FOLDER", "İZLENEN KLASÖR"),
        ["Pick"] = ("Kiezen…", "Choose…", "Seç…"),
        ["Default"] = ("Standaard", "Default", "Varsayılan"),
        ["NoCustomFolder"] = ("(alleen de standaardmappen)", "(default folders only)", "(yalnızca varsayılan klasörler)"),
        ["Watching"] = ("Nu gevolgd:", "Currently watching:", "Şu an izlenenler:"),
        ["PickTitle"] = ("Kies de map met schermafbeeldingen", "Choose the screenshots folder", "İzlenecek ekran görüntüsü klasörünü seç"),
        ["Done"] = ("Klaar", "Done", "Tamam"),
        ["SettingsFile"] = ("instellingen", "settings", "ayarlar"),
        ["Auto"] = ("Systeem", "System", "Sistem"),

        ["WindOff"] = ("Uit", "Off", "Kapalı"),
        ["WindLight"] = ("Licht", "Light", "Hafif"),
        ["WindMedium"] = ("Gemiddeld", "Medium", "Orta"),
        ["SpeedSlow"] = ("Langzaam", "Slow", "Yavaş"),
        ["SpeedNormal"] = ("Normaal", "Normal", "Normal"),
        ["SpeedFast"] = ("Snel", "Fast", "Hızlı"),
        ["ChkAutoUpdate"] = ("Automatisch op updates controleren", "Check for updates automatically", "Güncellemeleri otomatik denetle"),
        ["UpdCheck"] = ("Nu controleren", "Check now", "Şimdi denetle"),
        ["UpdChecking"] = ("Controleren…", "Checking…", "Denetleniyor…"),
        ["UpdLatest"] = ("Je hebt de nieuwste versie.", "You have the latest version.", "En son sürümü kullanıyorsun."),
        ["UpdAvailable"] = ("Versie {0} is beschikbaar.", "Version {0} is available.", "{0} sürümü hazır."),
        ["UpdInstall"] = ("Nu bijwerken", "Update now", "Şimdi güncelle"),
        ["UpdInstalling"] = ("Update wordt geïnstalleerd…", "Installing update…", "Güncelleme kuruluyor…"),
        ["UpdFailed"] = ("Kon niet op updates controleren.", "Could not check for updates.", "Güncellemeler denetlenemedi."),
        ["TrayUpdate"] = ("Bijwerken naar {0}", "Update to {0}", "{0} sürümüne güncelle"),
        ["BalloonUpdTitle"] = ("ClipLine-update beschikbaar", "ClipLine update available", "ClipLine güncellemesi var"),
        ["BalloonUpdText"] = ("Versie {0} staat klaar. Klik hier om bij te werken.", "Version {0} is ready. Click here to update.", "{0} sürümü hazır. Güncellemek için tıkla."),
    };
}
