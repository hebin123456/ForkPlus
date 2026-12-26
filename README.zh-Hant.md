# ForkPlus

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Build](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml/badge.svg)](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/hebin123456/ForkPlus)](https://github.com/hebin123456/ForkPlus/releases)
[![Pages](https://img.shields.io/badge/docs-GitHub%20Pages-blue?logo=githubpages&logoColor=white)](https://hebin123456.github.io/ForkPlus/)

ForkPlus 是適用於 Windows、Linux 和 macOS 的 Git 桌面用戶端，採用 .NET 10、Avalonia 12 和 Rust。可在同一個視窗查看提交圖、比較檔案、管理工作樹和批次擷取更新。可在同一個視窗中暫存部分變更、檢視差異、解決衝突與復原操作。

**[下載](https://github.com/hebin123456/ForkPlus/releases/latest)** · [版本記錄](RELEASE_NOTE.md) · [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest)

> 建置環境與編譯步驟詳見 [BUILDING.md](BUILDING.md)。

[English](README.en.md) | [简体中文](README.md) | [繁體中文](README.zh-Hant.md) | [日本語](README.ja.md) | [한국어](README.ko.md) | [Français](README.fr.md) | [Deutsch](README.de.md) | [Español](README.es.md)

## 主要特性

- **跨平台**：基於 Avalonia 12 的跨平台 UI 層，CI 同時產出 Windows x64 / Windows ARM64 / Linux x64 / Linux ARM64 / macOS arm64 / macOS x64 六平台建置，產物為自包含（self-contained）發布，無需安裝 .NET 執行時
- **多語言支援**：內建英語、簡體中文、繁體中文、日本語、한국어、Français、Deutsch、Español 8 種語言，並支援透過 JSON 檔案擴充更多語言
- **多主題皮膚**：內建 22 套預設皮膚（Light/Dark、Solarized、GitHub、Dracula、Monokai，以及紅/橙/黃/綠/青/藍/紫各含淺色與深色兩套），並支援使用者自訂顏色覆蓋，即時生效
- **[工作區總覽](docs/evidence/e2e/workspace-overview/01-workspace.png)** 可將儲存庫、關聯工作樹和 Git MM 子儲存庫加入工作區，查看變更、衝突與上游差異。關閉分頁後仍保留成員。
- **批次擷取** 在工作區總覽勾選儲存庫即可取得遠端更新，不合併程式碼。可以中途停止或只重試失敗的項目。
- **Git MM 同步**　同步前檢查本機探索到的儲存庫，包括隱藏項目。即使同步中斷，也可檢視 HEAD、提交和檔案變更。每次強制同步都需確認。
- **變更分組**　依任務整理檔案並在各工作樹儲存提交草稿，也可請 AI 建議分組。篩選時仍會顯示所有已暫存檔案。從「分支」選單即可切換工作樹。
- **Git 2.56+** 可預覽已合併的本機分支、查看工作樹專屬與共用目錄，以及只暫存已解決衝突的選取檔案。
- **貢獻熱力圖**：GitHub 風格 53 週 × 7 天提交熱力圖，附帶色階圖例和統計摘要（總提交數 / 最長連續提交天數 / 最活躍日期），滑鼠懸停顯示當日提交數和 Top 3 作者
- **遠端分支追蹤**：右鍵「追蹤」改為按遠端分組的二級選單，選單內嵌置頂搜尋框，支援大量遠端分支快速檢索
- 安裝 `git-ai` 可查看 AI 程式碼歸屬和統計。AI 審查、提交訊息產生與輔助開發使用偏好設定中的模型服務。

## 工具與安裝

| 工具 | 取得方式 | 用途 |
| --- | --- | --- |
| Git 2.56.1 | 隨附 | 執行提交、擷取、拉取、推送與工作樹操作。 |
| Git LFS | 內建 Git 隨附 | 追蹤大型檔案。使用系統 Git 時，請確認可執行 `git lfs version`。 |
| [Biturbo](https://github.com/hebin123456/Biturbo) | 隨附 | 讀取提交與參照、快取提交圖、計算倉庫樹圖配置並執行部分 Git 子行程。 |
| [tokei](https://github.com/hebin123456/tokei) | 隨附 | 依語言統計工作區、分支或標籤的程式碼、註解與空白行。Apple 晶片的 Mac 需透過 Rosetta 2 執行此工具。 |
| [gitflow-avh](https://github.com/petervanderdoes/gitflow-avh) | 按需安裝 | 透過介面開始或完成 Git Flow 分支時會呼叫 `git flow`。 |
| [`git-mm` 3.0+](gitmm/README.zh-Hant.md) | 按需安裝 | 依資訊清單初始化工作區並同步多個子倉庫。 |
| [`git-ai`](https://github.com/hebin123456/git-ai-release/releases) | 按需安裝 | 查看提交與程式碼片段的 AI 歸屬和統計。 |
| [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest) | 按需安裝 | 擴充檔案比對檢視。已內建圖片與二進位（Hex）比對，其他外掛請依平台下載。 |

### Git 執行個體與認證

六個平台的發行包都內建 Git 2.56.1。首次使用時在本機解壓。環境變數 `forkgitinstance` 和有效的自訂路徑優先。在偏好設定中選擇 **ForkPlus Git** 即可切換。

在 **偏好設定 → 憑證** 管理 HTTP(S) 帳號。主機名稱可含連接埠，例如 `git.example.com:8443`。Git MM 初始化與同步使用 ForkPlus.AskPass。關閉「不再詢問」會清除 ForkPlus 儲存的密碼並保留使用者名稱。沒有主機名稱的提示只在目前工作階段重用。請保護以明文儲存密碼的 `credentials.json`。

## 專案結構

```
ForkPlus/
├── src/
│   ├── ForkPlus/              # 主應用程式原始碼（Avalonia 12 跨平台 UI）、XAML、資源
│   │   ├── Biturbo/           # biturbo native 三方件的 P/Invoke 綁定
│   │   ├── Languages/         # 多語言翻譯檔案（JSON）
│   │   │   ├── zh-Hans.json   # 簡體中文
│   │   │   ├── zh-Hant.json   # 繁體中文
│   │   │   ├── ja-JP.json     # 日本語
│   │   │   ├── ko-KR.json     # 한국어
│   │   │   ├── fr-FR.json     # Français
│   │   │   ├── de-DE.json     # Deutsch
│   │   │   ├── es-ES.json     # Español
│   │   │   └── README.md      # 語言檔案格式說明
│   │   └── ...
│   ├── ForkPlus.AskPass/      # Git/SSH 密碼輸入輔助程式
│   ├── ForkPlus.RI/           # 互動式 rebase 編輯器輔助程式
│   ├── ForkPlus.AutoUpdater/  # 自動更新輔助程式（下載、校驗、替換安裝目錄並重啟主程式）
│   ├── ForkPlus.Plugins.Abstractions/ # 外掛契約（IDiffViewPlugin / IPluginMetadata 等，宿主與外掛共享）
│   ├── ForkPlus.Plugins.Ui/   # 宿主與內建外掛共享的對比檢視 UI 元件
│   ├── ForkPlus.Plugins.Image/# 內建圖片對比外掛（按 plugins/<AssemblyName>/ 目錄分發）
│   ├── ForkPlus.Plugins.Hex/  # 內建二進位 / Hex 對比外掛（同上）
│   ├── ForkPlus.Tests/        # xUnit 單元測試（含 Avalonia.Headless UI 冒煙測試）
│   ├── ForkPlus.AskPass.Tests/# AskPass 輔助程式單元測試
│   ├── ForkPlus.RI.Tests/     # RI 輔助程式單元測試
│   ├── ForkPlus.AutoUpdaterTests/ # 自動更新輔助程式單元測試
│   └── ForkPlus.Plugins.Tests/# 外掛契約與內建外掛單元測試
├── third_party/               # 建置期拉取的原生二進位檔案（見下文「biturbo native 庫來源」）
├── gitmm/                     # git mm 工作流參考文件
└── .github/workflows/         # GitHub Actions CI 配置
```

## 編譯

### 環境要求

- Windows 10 或更高版本 / Linux / macOS（跨平台支援）
- .NET 10 SDK
- IDE（可選）：Visual Studio 2026（Windows，可用倉庫根目錄的 `OpenForkPlusInVS2026.cmd` 一鍵開啟解決方案）、Rider 或 VS Code
- 自行選用 [Git](https://github.com/hebin123456/git-release/releases) 時最低需要 2.31，建議 2.40 或以上。Git MM 工作流程另需 `git-mm` 3.0 或以上，可在偏好設定中指定路徑。

### 編譯步驟

首次建置需要存取 NuGet 和 GitHub。請在倉庫根目錄執行下列指令。

```bash
dotnet build ForkPlus.sln -c Release
```

發行時從 [desktop/dugite-native](https://github.com/desktop/dugite-native/releases) 下載對應平台的 Git 壓縮檔，依 [BundledGit.props](src/ForkPlus/Git/BundledGit.props) 驗證 SHA-256。一般的 `dotnet build` 不會封裝 Git。

也可用 Visual Studio 2026 直接開啟倉庫根目錄的 `ForkPlus.sln` 編譯。

### biturbo native 庫來源

biturbo native 三方件（Rust）提供倉庫樹圖佈局、提交圖快取、revision header 解析等能力。**該檔案不以二進位形式提交到本倉庫**，而是在建置期自動從 [Biturbo 倉庫](https://github.com/hebin123456/Biturbo) 的最新 Release 拉取，按平台選擇檔案：

| 平台 | 檔案 |
|------|------|
| Windows x64 | `third_party/biturbo.dll` |
| Windows ARM64 | `biturbo-arm64.dll` → `third_party/biturbo.dll` |
| Linux x64 | `third_party/libbiturbo.so` |
| Linux arm64 | `third_party/libbiturbo.so`（下載 Biturbo release 的 `libbiturbo-arm64.so` 資產後重命名） |
| macOS arm64 | `third_party/libbiturbo.dylib` |
| macOS x64 | `libbiturbo-x64.dylib` → `third_party/libbiturbo.dylib` |

具體機制（見 [ForkPlus.csproj](src/ForkPlus/ForkPlus.csproj)）：

- `RestoreBiturbo` target（`BeforeTargets=Build`）：偵測到當前平台的 native 庫缺失時自動下載（Windows 走 PowerShell，Linux/macOS 走 bash + curl 並按 `uname -s` 選擇 `.so` / `.dylib`、Linux 再按 `uname -m` 分流 aarch64，均帶重試）
- `CopyHelperExecutables` / `PublishHelperExecutables` target（`AfterTargets=Build` / `Publish`）：將 native 庫與 AskPass/RI 子程序產物拷貝到 Build / Publish 輸出目錄
- `.gitignore` 已忽略 `third_party/` 下這些檔案

因此首次編譯需要網路存取 GitHub；CI 上由 workflow 明確下載並校驗（非空且 >1MB），csproj 的 `RestoreBiturbo` 作為兜底。

### tokei 來源

[tokei](https://github.com/XAMPPRocky/tokei)（MIT 授權）用於統計面板的「代碼行數」功能。建置期從 [hebin123456/tokei](https://github.com/hebin123456/tokei) 倉庫的最新 Release 拉取**預編譯二進位**，不再需要本地 Rust 工具鏈：

- Windows x64 / ARM64 → 裸 exe，存為 `third_party/tokei.exe`
- Linux x64 / Linux arm64 / macOS → tar.gz（內含裸 `tokei` 二進位），解壓存為 `third_party/tokei`
- Linux arm64 使用 `tokei-aarch64-unknown-linux-gnu.tar.gz` 資產；macOS 資產為 x86_64，Apple Silicon 經 Rosetta 2 執行

機制與 biturbo 相同：`RestoreTokei` target（`BeforeTargets=Build`）自動拉取，CI 明確下載並校驗，`.gitignore` 忽略產物。

### OxyPlot.Avalonia 來源

圖表庫 [OxyPlot.Avalonia](https://github.com/oxyplot/oxyplot-avalonia)（MIT 授權）用於統計面板的繪圖控制項。**官方倉庫停留在 Avalonia 11 且不發布二進位**，本倉庫消費 [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) fork 發行的**預編譯 NuGet 套件**（按 Avalonia 12.1.1 原生編譯，net8.0 / net10.0 雙目標）：

- 套件版本帶 `-avalonia12.x` 預發布後綴（如 `2.1.2-avalonia12.1`），與 nuget.org 官方 `2.1.2`（面向 Avalonia 11）永不混淆，還原只會命中 fork 套件
- 建置期從 fork 倉庫 latest Release 下載 `OxyPlot.Avalonia.<版本>.nupkg` 到 `third_party/nuget/`（倉庫根 `nuget.config` 註冊的本地目錄來源），由 `PackageReference` 還原
- 拉取機制：ForkPlus.csproj 的 `RestoreOxyPlotAvalonia` target（`BeforeTargets=Restore;Build`，本地開發用）+ CI 明確下載步驟（build.yml，規避 macOS runner 上 MSBuild Exec 的差異），`.gitignore` 忽略產物
- 升級 = fork 倉庫改 `AvaloniaVersion` 後打 `v*` tag 發布新 Release，本倉庫只需改 `ForkPlus.csproj` 中 `OxyPlotAvaloniaPackageVersion` 單點

### 持續整合

[GitHub Actions](.github/workflows/build.yml) · 預設建置六個平台並在 Linux 執行測試。推送 `v*` 標籤且建置和測試通過後才會自動發行。手動執行可選擇僅測試。

| 矩陣 | Runner | RID |
|------|--------|-----|
| windows-x64 | windows-latest | win-x64 |
| windows-arm64 | windows-11-arm（原生 ARM64 runner，公開倉庫免費，v5.4.2 起） | win-arm64 |
| linux-x64 | ubuntu-latest | linux-x64 |
| linux-arm64 | ubuntu-22.04-arm（原生 ARM64 runner，公開倉庫免費） | linux-arm64 |
| macos-arm64 | macos-latest | osx-arm64 |
| macos-x64 | macos-latest（Apple Silicon 上交叉 publish，v5.2.1 起） | osx-x64 |

發行包包含 .NET 10 執行階段、Git、AskPass、RI、自動更新程式、Biturbo、tokei、語言檔及圖片與 Hex 外掛。 [Releases](https://github.com/hebin123456/ForkPlus/releases) · [Actions](https://github.com/hebin123456/ForkPlus/actions)

## 測試

- 單元測試：`dotnet test src/ForkPlus.Tests/ForkPlus.Tests.csproj`（含 Avalonia.Headless UI 冒煙與端到端測試，跨平台，隨單測一起執行）
- CI 在標籤建置與手動觸發時於 ubuntu runner 上執行全量測試（含 AskPass / RI 輔助程式測試），環境依賴 gitflow-avh 與 git-lfs（見 workflow 註釋）

## 多語言支援

### 內建語言

| 語言代碼 | 顯示名稱 | 狀態 |
|---------|---------|------|
| `en` | English | 來源語言 |
| `zh-Hans` | 简体中文 | 完整 |
| `zh-Hant` | 繁體中文 | 完整 |
| `ja-JP` | 日本語 | 完整 |
| `ko-KR` | 한국어 | 完整 |
| `fr-FR` | Français | 完整 |
| `de-DE` | Deutsch | 完整 |
| `es-ES` | Español | 完整 |

### 新增新語言

在 `src/ForkPlus/Languages/` 目錄下新建 `<語言代碼>.json` 檔案即可，無需修改程式碼。檔案格式：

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

詳見 [src/ForkPlus/Languages/README.md](src/ForkPlus/Languages/README.md)。

### 國際化 API

程式碼中透過以下 API 實現國際化：

- `PreferencesLocalization.Current("English text")` — 簡單字串翻譯
- `PreferencesLocalization.FormatCurrent("...{0}...", args)` — 帶參數的字串翻譯
- `PreferencesLocalization.Translate(text, language)` — 指定語言的翻譯

## 下載

- CI 建置產物（未打標籤的手動執行）：[Actions](https://github.com/hebin123456/ForkPlus/actions) 頁面 → 對應 build 執行 → Artifacts（自包含式，自帶 .NET 10 執行時，無需安裝任何框架）
- 正式發布版本：[Releases 頁面](https://github.com/hebin123456/ForkPlus/releases)（自包含式，自帶 .NET 10 執行時，無需安裝任何框架，六平台 zip）
- 各版本變更詳情請查閱 [Release Notes](RELEASE_NOTE.md)（含原 WPF 版歷史）

## 開發約定

- 修改應用程式本身時，保持在 `src/ForkPlus` 目錄內；`third_party/` 下的執行時二進位（biturbo native 庫、tokei）由建置期自動拉取，不要手動提交二進位檔案
- 建置會重用 `third_party/` 中的檔案。升級 Biturbo 或 tokei 時，請先移走對應平台的舊檔案再重新建置。
- 圖表庫 OxyPlot.Avalonia 消費 [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) fork 的預編譯 nupkg（按 Avalonia 12.1.1 編譯；官方包停留在 Avalonia 11，其 XAML IL 在 12 執行時會 MissingMethodException），建置期從該 fork 的 latest Release 拉取

## 授權條款

本專案基於 [MIT License](LICENSE) 開源。

Copyright (c) 2026 hebin123456
