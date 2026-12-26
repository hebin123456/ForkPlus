# ForkPlus

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Build](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml/badge.svg)](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/hebin123456/ForkPlus)](https://github.com/hebin123456/ForkPlus/releases)
[![Pages](https://img.shields.io/badge/docs-GitHub%20Pages-blue?logo=githubpages&logoColor=white)](https://hebin123456.github.io/ForkPlus/)

ForkPlus ist ein Git-Client für Windows, Linux und macOS auf Basis von .NET 10, Avalonia 12 und Rust. Sie können den Commit-Graphen durchsuchen, Dateien vergleichen, Arbeitsbäume verwalten und mehrere Repositorys gleichzeitig aktualisieren. Im selben Fenster können Sie einzelne Änderungen vormerken, Diffs prüfen, Konflikte lösen und Aktionen rückgängig machen.

**[Download](https://github.com/hebin123456/ForkPlus/releases/latest)** · [Versionshinweise](RELEASE_NOTE.md) · [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest)

> Build-Umgebung und Kompilierungsschritte finden Sie in [BUILDING.md](BUILDING.md).

[English](README.en.md) | [简体中文](README.md) | [繁體中文](README.zh-Hant.md) | [日本語](README.ja.md) | [한국어](README.ko.md) | [Français](README.fr.md) | [Deutsch](README.de.md) | [Español](README.es.md)

## Hauptfunktionen

- **Plattformübergreifend**: Auf Avalonia 12 basierende UI-Schicht; die CI erzeugt parallel Builds für Windows x64 / Windows ARM64 / Linux x64 / Linux ARM64 / macOS arm64 / macOS x64, veröffentlicht als eigenständige (self-contained) Builds (keine Installation der .NET-Runtime nötig)
- **Mehrsprachigkeit**: 8 integrierte Sprachen (Englisch, vereinfachtes Chinesisch, traditionelles Chinesisch, Japanisch, Koreanisch, Französisch, Deutsch, Spanisch), per JSON-Dateien erweiterbar
- **Mehrere Themes**: 22 eingebaute Preset-Skins (Light/Dark, Solarized, GitHub, Dracula, Monokai sowie Rot/Orange/Gelb/Grün/Cyan/Blau/Violett — jeweils in heller und dunkler Variante) sowie benutzerdefinierte Farbüberschreibungen, die sofort angewendet werden
- **[Arbeitsbereichsübersicht](docs/evidence/e2e/workspace-overview/01-workspace.png)** Vergleichen Sie Änderungen, Konflikte und den Upstream-Status von Repositorys, verknüpften Arbeitsbäumen und Git-MM-Unterrepositorys. Beim Schließen eines Tabs bleibt der Eintrag im Arbeitsbereich.
- **Gesammelter Abruf** aktualisiert in der Arbeitsbereichsübersicht die Remotes der markierten Repositories ohne Merge. Der Abruf kann gestoppt oder nur für fehlgeschlagene Einträge wiederholt werden.
- **Git MM** Lokale Repositorys einschließlich ausgeblendeter Einträge vor der Synchronisierung prüfen. Änderungen an HEAD, Commits und Dateien bleiben auch nach einem Abbruch sichtbar. Eine erzwungene Synchronisierung muss jedes Mal bestätigt werden.
- **Änderungen gruppieren** Ordnen Sie Dateien Aufgaben zu und speichern Sie Commit-Entwürfe pro Arbeitsbaum. Auf Wunsch schlägt die KI Gruppen vor. Alle Dateien im Index bleiben sichtbar. Über das Branch-Menü wechseln Sie den Arbeitsbaum.
- **Git 2.56+** Zeigen Sie bereits zusammengeführte lokale Branches und gemeinsam genutzte oder arbeitsspezifische Verzeichnisse an. Sie können gezielt Dateien mit gelösten Konflikten zum Index hinzufügen.
- **Beitrags-Heatmap**: GitHub-artige Commit-Heatmap über 53 Wochen × 7 Tage mit Farbskala-Legende und Statistikzusammenfassung (Gesamtcommits / längste Serie / aktivster Tag); beim Hovern werden Commits des Tages und Top-3-Autoren angezeigt
- **Tracking entfernter Branches**: Der Rechtsklick-Befehl „Tracken“ ist ein zweistufiges, nach Remote gruppiertes Menü mit angedocktem Suchfeld für das schnelle Auffinden unter vielen Remote-Branches
- Für die Zuordnung von KI-Code und Statistiken benötigen Sie `git-ai`. Code-Reviews, Commit-Nachrichten und Entwicklungsunterstützung nutzen den in den Einstellungen festgelegten Modelldienst.

## Werkzeuge und Installation

| Werkzeug | Verfügbarkeit | Aufgabe |
| --- | --- | --- |
| Git 2.56.1 | Enthalten | Führt Commits, Fetch, Pull, Push und Worktree-Operationen aus. |
| Git LFS | Mit dem mitgelieferten Git | Verwaltet große Dateien. Prüfen Sie bei System-Git, ob `git lfs version` funktioniert. |
| [Biturbo](https://github.com/hebin123456/Biturbo) | Enthalten | Liest Commits und Referenzen, speichert den Commit-Graphen zwischen, berechnet Treemaps und startet einzelne Git-Unterprozesse. |
| [tokei](https://github.com/hebin123456/tokei) | Enthalten | Zählt Code-, Kommentar- und Leerzeilen nach Sprache im Arbeitsverzeichnis, in einem Branch oder einem Tag. Auf Apple Silicon benötigt dieses Werkzeug Rosetta 2. |
| [gitflow-avh](https://github.com/petervanderdoes/gitflow-avh) | Separat erhältlich | ForkPlus ruft zum Starten und Abschließen von Git-Flow-Branches `git flow` auf. |
| [`git-mm` 3.0+](gitmm/README.de.md) | Separat erhältlich | Initialisiert den Arbeitsbereich anhand eines Manifests und synchronisiert die Repositorys. |
| [`git-ai`](https://github.com/hebin123456/git-ai-release/releases) | Separat erhältlich | Zeigt KI-Anteile und Statistiken für Commits und einzelne Änderungen. |
| [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest) | Separat erhältlich | Ergänzt den Dateivergleich. Bild- und Hex-Ansicht sind enthalten. Wählen Sie weitere Plugins passend zur Plattform. |

### Git-Auswahl und Anmeldedaten

Alle sechs Pakete enthalten Git 2.56.1. Die Umgebungsvariable `forkgitinstance` und ein gültiger eigener Pfad haben Vorrang. In den Einstellungen lässt sich **ForkPlus Git** auswählen.

HTTP(S)-Konten verwalten Sie unter **Einstellungen → Anmeldedaten**. Geben Sie bei Bedarf den Port an, etwa `git.example.com:8443`. Git MM verwendet ForkPlus.AskPass beim Initialisieren und Synchronisieren. Wenn Sie die Abfrage wieder aktivieren, löscht ForkPlus das gespeicherte Passwort und behält den Benutzernamen. Antworten ohne Host gelten nur für die aktuelle Sitzung. Schützen Sie `credentials.json`, da gespeicherte Passwörter darin im Klartext stehen.

## Repository-Struktur

```
ForkPlus/
├── src/
│   ├── ForkPlus/              # Hauptanwendungsquelle (plattformübergreifende Avalonia-12-UI), XAML, Assets
│   │   ├── Biturbo/           # P/Invoke-Bindungen für die native biturbo-Bibliothek
│   │   ├── Languages/         # Mehrsprachige Übersetzungsdateien (JSON)
│   │   │   ├── zh-Hans.json   # Vereinfachtes Chinesisch
│   │   │   ├── zh-Hant.json   # Traditionelles Chinesisch
│   │   │   ├── ja-JP.json     # Japanisch
│   │   │   ├── ko-KR.json     # Koreanisch
│   │   │   ├── fr-FR.json     # Französisch
│   │   │   ├── de-DE.json     # Deutsch
│   │   │   ├── es-ES.json     # Spanisch
│   │   │   └── README.md      # Beschreibung des Sprachdateiformats
│   │   └── ...
│   ├── ForkPlus.AskPass/      # Git/SSH-Askpass-Hilfsprogramm
│   ├── ForkPlus.RI/           # Interaktiver Rebase-Editor-Hilfsprogramm
│   ├── ForkPlus.AutoUpdater/  # Hilfsprogramm für automatische Updates (Herunterladen, Prüfen, Ersetzen des Installationsverzeichnisses und Neustart der Haupt-App)
│   ├── ForkPlus.Plugins.Abstractions/ # Plugin-Verträge (IDiffViewPlugin / IPluginMetadata usw., von Host und Plugins gemeinsam genutzt)
│   ├── ForkPlus.Plugins.Ui/   # Von Host und integrierten Plugins gemeinsam genutzte UI-Komponenten der Vergleichsansicht
│   ├── ForkPlus.Plugins.Image/# Integriertes Bildvergleichs-Plugin (Verteilung über das Verzeichnis plugins/<AssemblyName>/)
│   ├── ForkPlus.Plugins.Hex/  # Integriertes Binär-/Hex-Vergleichs-Plugin (wie oben)
│   ├── ForkPlus.Tests/        # xUnit-Einheitentests (inkl. Avalonia.Headless-UI-Rauchtests)
│   ├── ForkPlus.AskPass.Tests/# Einheitentests des AskPass-Hilfsprogramms
│   ├── ForkPlus.RI.Tests/     # Einheitentests des RI-Hilfsprogramms
│   ├── ForkPlus.AutoUpdaterTests/ # Einheitentests des Hilfsprogramms für automatische Updates
│   └── ForkPlus.Plugins.Tests/# Einheitentests der Plugin-Verträge und integrierten Plugins
├── third_party/               # Zur Build-Zeit bezogene native Binärdateien (siehe „Native biturbo-Bibliothek“ unten)
├── gitmm/                     # git mm-Workflow-Referenzdokumentation
└── .github/workflows/         # GitHub Actions CI-Konfiguration
```

## Kompilierung

### Voraussetzungen

- Windows 10 oder höher / Linux / macOS (plattformübergreifend)
- .NET 10 SDK
- IDE (optional): Visual Studio 2026 (Windows; die Lösung lässt sich per `OpenForkPlusInVS2026.cmd` im Repository-Stammverzeichnis mit einem Klick öffnen), Rider oder VS Code
- Für eine eigene [Git](https://github.com/hebin123456/git-release/releases)-Installation ist mindestens Version 2.31 erforderlich. Empfohlen wird 2.40 oder neuer. Git MM setzt separat installiertes `git-mm` ab 3.0 voraus. Den Pfad können Sie in den Einstellungen angeben.

### Kompilierungsschritte

Der erste Build benötigt Zugriff auf NuGet und GitHub. Im Stammverzeichnis des Repositorys ausführen.

```bash
dotnet build ForkPlus.sln -c Release
```

Beim Veröffentlichen wird das Git-Archiv von [desktop/dugite-native](https://github.com/desktop/dugite-native/releases) geladen und der SHA-256-Wert anhand von [BundledGit.props](src/ForkPlus/Git/BundledGit.props) geprüft. Ein normales `dotnet build` enthält kein Git.

Alternativ können Sie `ForkPlus.sln` im Repository-Stammverzeichnis direkt mit Visual Studio 2026 öffnen.

### Native biturbo-Bibliothek

Das native biturbo-Add-on (Rust) bietet Treemap-Layout, Commit-Graph-Caching, Revision-Header-Parsing und mehr. **Die Binärdatei wird nicht in dieses Repository eingecheckt**, sondern zur Build-Zeit automatisch aus dem neuesten Release des [Biturbo-Repositorys](https://github.com/hebin123456/Biturbo) bezogen — plattformabhängig:

| Plattform | Datei |
|------|------|
| Windows x64 | `third_party/biturbo.dll` |
| Windows ARM64 | `biturbo-arm64.dll` → `third_party/biturbo.dll` |
| Linux x64 | `third_party/libbiturbo.so` |
| Linux arm64 | `third_party/libbiturbo.so` (das Artefakt `libbiturbo-arm64.so` aus dem Biturbo-Release herunterladen und umbenennen) |
| macOS arm64 | `third_party/libbiturbo.dylib` |
| macOS x64 | `libbiturbo-x64.dylib` → `third_party/libbiturbo.dylib` |

Mechanismen (siehe [ForkPlus.csproj](src/ForkPlus/ForkPlus.csproj)):

- `RestoreBiturbo`-Target (`BeforeTargets=Build`): lädt die fehlende native Bibliothek der aktuellen Plattform automatisch herunter (PowerShell unter Windows, bash + curl unter Linux/macOS mit Auswahl von `.so` / `.dylib` per `uname -s`, unter Linux zusätzlich aarch64-Verzweigung per `uname -m`, jeweils mit Wiederholungen)
- `CopyHelperExecutables` / `PublishHelperExecutables`-Targets (`AfterTargets=Build` / `Publish`): kopieren die native Bibliothek und die AskPass/RI-Hilfsprogrammausgaben in die Build-/Publish-Verzeichnisse
- `.gitignore` schließt diese Dateien unter `third_party/` bereits aus

Daher benötigt der erste Build Netzwerkzugriff auf GitHub; in der CI lädt der Workflow sie explizit herunter und prüft sie (nicht leer und > 1 MB), wobei `RestoreBiturbo` im csproj als Rückfallebene dient.

### tokei

[tokei](https://github.com/XAMPPRocky/tokei) (MIT-lizenziert) treibt das Panel „Codezeilen“ an. Zur Build-Zeit wird das **vorkompilierte Binärprogramm** aus dem neuesten Release des Repositorys [hebin123456/tokei](https://github.com/hebin123456/tokei) bezogen — keine lokale Rust-Toolchain nötig:

- Windows x64 / ARM64 → reine exe, gespeichert als `third_party/tokei.exe`
- Linux x64 / Linux arm64 / macOS → tar.gz (enthält das reine `tokei`-Binärprogramm), entpackt nach `third_party/tokei`
- Linux arm64 verwendet das Artefakt `tokei-aarch64-unknown-linux-gnu.tar.gz`; das macOS-Artefakt ist x86_64 und läuft auf Apple Silicon über Rosetta 2

Gleicher Mechanismus wie bei biturbo: das `RestoreTokei`-Target (`BeforeTargets=Build`) holt es automatisch, die CI lädt und prüft es explizit, und `.gitignore` schließt die Artefakte aus.

### Quelle für OxyPlot.Avalonia

Die Diagrammbibliothek [OxyPlot.Avalonia](https://github.com/oxyplot/oxyplot-avalonia) (MIT-lizenziert) liefert die Plotting-Steuerelemente des Statistik-Panels. **Das offizielle Repository hängt auf Avalonia 11 fest und veröffentlicht keine Binärdateien**; dieses Repo konsumiert das **vorkompilierte NuGet-Paket** des Forks [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) (nativ gegen Avalonia 12.1.1 kompiliert, Dual-Targeting net8.0 / net10.0):

- Die Paketversionen tragen ein Vorabrelease-Suffix `-avalonia12.x` (z. B. `2.1.2-avalonia12.1`) und kollidieren nie mit dem offiziellen `2.1.2` auf nuget.org (für Avalonia 11); die Wiederherstellung trifft ausschließlich das Fork-Paket
- Zur Buildzeit wird `OxyPlot.Avalonia.<Version>.nupkg` aus der neuesten Release des Forks nach `third_party/nuget/` heruntergeladen (vom `nuget.config` im Repo-Stamm registrierte lokale Verzeichnisquelle) und per `PackageReference` wiederhergestellt
- Abrufmechanismus: `RestoreOxyPlotAvalonia`-Target in ForkPlus.csproj (`BeforeTargets=Restore;Build`, für lokale Entwicklung) plus expliziter CI-Download-Schritt (build.yml, um MSBuild-Exec-Unterschieden auf macOS-Runnern auszuweichen); `.gitignore` schließt die Artefakte aus
- Upgrade = im Fork `AvaloniaVersion` ändern, ein `v*`-Tag setzen und eine neue Release veröffentlichen; dieses Repo ändert nur den einzelnen Punkt `OxyPlotAvaloniaPackageVersion` in `ForkPlus.csproj`

### Kontinuierliche Integration

[GitHub Actions](.github/workflows/build.yml) · Der Standardworkflow erstellt Builds für sechs Ziele und testet unter Linux. Ein Push eines `v*`-Tags veröffentlicht nach erfolgreichen Builds und Tests ein Release. Manuell können auch nur die Tests ausgeführt werden.

| Matrix | Runner | RID |
|--------|--------|-----|
| windows-x64 | windows-latest | win-x64 |
| windows-arm64 | windows-11-arm | win-arm64 |
| linux-x64 | ubuntu-latest | linux-x64 |
| linux-arm64 | ubuntu-22.04-arm (nativer ARM64-Runner, für öffentliche Repositories kostenlos) | linux-arm64 |
| macos-arm64 | macos-latest | osx-arm64 |
| macos-x64 | macos-latest | osx-x64 |

Die Pakete enthalten die .NET-10-Laufzeit, Git, AskPass, RI, das Updateprogramm, Biturbo, tokei, Sprachdateien und die Plugins Image und Hex. [Releases](https://github.com/hebin123456/ForkPlus/releases) · [Actions](https://github.com/hebin123456/ForkPlus/actions)

## Tests

- Einheitentests: `dotnet test src/ForkPlus.Tests/ForkPlus.Tests.csproj` (inkl. plattformübergreifender Avalonia.Headless-UI-Rauch- und End-to-End-Tests, zusammen mit den Einheitentests)
- Die CI führt bei Tag-Builds und manuellem Start auf einem Ubuntu-Runner die vollständige Suite (inkl. der Tests der AskPass-/RI-Hilfsprogramme) aus; sie hängt von gitflow-avh und git-lfs ab (siehe die Workflow-Kommentare)

## Mehrsprachigkeitsunterstützung

### Integrierte Sprachen

| Sprachcode | Anzeigename | Status |
|------------|-------------|--------|
| `en` | English | Quellsprache |
| `zh-Hans` | 简体中文 | Vollständig |
| `zh-Hant` | 繁體中文 | Vollständig |
| `ja-JP` | 日本語 | Vollständig |
| `ko-KR` | 한국어 | Vollständig |
| `fr-FR` | Français | Vollständig |
| `de-DE` | Deutsch | Vollständig |
| `es-ES` | Español | Vollständig |

### Hinzufügen einer neuen Sprache

Erstellen Sie eine neue `<sprachcode>.json`-Datei im Verzeichnis `src/ForkPlus/Languages/` — keine Codeänderungen erforderlich. Dateiformat:

```json
{
  "code": "ko",
  "name": "한국어",
  "translations": {
    "Preferences": "환경설정",
    "General": "일반",
    "Commit": "커밋"
  }
}
```

Siehe [src/ForkPlus/Languages/README.md](src/ForkPlus/Languages/README.md) für Details.

### Internationalisierungs-API

Die Codebasis verwendet die folgenden APIs für die Internationalisierung:

- `PreferencesLocalization.Current("English text")` — Einfache Zeichenfolgenübersetzung
- `PreferencesLocalization.FormatCurrent("...{0}...", args)` — Parametrisierte Zeichenfolgenübersetzung
- `PreferencesLocalization.Translate(text, language)` — Übersetzung für eine bestimmte Sprache

## Download

- CI-Build-Artefakte (manuelle, ungetaggte Läufe): [Actions](https://github.com/hebin123456/ForkPlus/actions)-Seite → der entsprechende Build-Lauf → Artifacts (eigenständig, .NET-10-Runtime gebündelt, nichts zu installieren)
- Offizielle Releases: [Releases-Seite](https://github.com/hebin123456/ForkPlus/releases) (eigenständig, .NET-10-Runtime gebündelt, nichts zu installieren, ZIP-Dateien für sechs Plattformen)
- Die Änderungen der einzelnen Versionen finden Sie in den [Release Notes](RELEASE_NOTE.md) (inkl. der Geschichte der WPF-Edition)

## Entwicklungskonventionen

- Beim Ändern der Anwendung selbst bleiben Sie im Verzeichnis `src/ForkPlus`; Laufzeit-Binärdateien unter `third_party/` (native biturbo-Bibliothek, tokei) werden zur Build-Zeit automatisch bezogen — Binärdateien nicht manuell einchecken
- Der Build verwendet vorhandene Dateien in `third_party/`. Verschieben Sie vor einem Update von Biturbo oder tokei die alte Binärdatei und starten Sie den Build erneut.
- OxyPlot.Avalonia wird als vorkompiliertes nupkg aus dem Fork [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) konsumiert (kompiliert gegen Avalonia 12.1.1; das offizielle Paket steckt auf Avalonia 11 fest und sein XAML IL wirft zur Laufzeit auf 12 eine MissingMethodException), zur Build-Zeit aus dem latest Release dieses Forks bezogen

## Lizenz

Dieses Projekt ist Open Source unter der [MIT-Lizenz](LICENSE).

Copyright (c) 2026 hebin123456
