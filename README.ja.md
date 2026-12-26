# ForkPlus

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Build](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml/badge.svg)](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/hebin123456/ForkPlus)](https://github.com/hebin123456/ForkPlus/releases)
[![Pages](https://img.shields.io/badge/docs-GitHub%20Pages-blue?logo=githubpages&logoColor=white)](https://hebin123456.github.io/ForkPlus/)

ForkPlus は .NET 10、Avalonia 12、Rust で開発した Windows、Linux、macOS 向け Git クライアントです。コミットグラフの表示、ファイルの比較、ワークツリーの管理、複数リポジトリの一括フェッチができます。同じウィンドウで変更の一部をステージし、差分の確認、競合の解決、操作の取り消しができます。

**[ダウンロード](https://github.com/hebin123456/ForkPlus/releases/latest)** · [リリースノート](RELEASE_NOTE.md) · [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest)

> ビルド環境とコンパイル手順は [BUILDING.md](BUILDING.md) を参照してください。

[English](README.en.md) | [简体中文](README.md) | [繁體中文](README.zh-Hant.md) | [日本語](README.ja.md) | [한국어](README.ko.md) | [Français](README.fr.md) | [Deutsch](README.de.md) | [Español](README.es.md)

## 主な特徴

- **クロスプラットフォーム**: Avalonia 12 ベースのクロスプラットフォーム UI 層。CI では Windows x64 / Windows ARM64 / Linux x64 / Linux ARM64 / macOS arm64 / macOS x64 の 6 プラットフォーム分を並行ビルドし、自己完結型（self-contained、.NET ランタイムのインストール不要）で公開
- **多言語サポート**: 英語、簡体字中国語、繁体字中国語、日本語、한국어、Français、Deutsch、Español の 8 言語を内蔵し、JSON ファイルによる追加言語の拡張も可能
- **マルチテーマスキン**: 22 種類の内蔵プリセットスキン（Light/Dark、Solarized、GitHub、Dracula、Monokai、および赤/橙/黄/緑/青/藍/紫の各色にライトとダークの 2 種）に加え、ユーザーカスタムカラーの上書きが即時反映
- **[ワークスペースの概要](docs/evidence/e2e/workspace-overview/01-workspace.png)** リポジトリ、リンクされたワークツリー、Git MM の子リポジトリの変更、競合、上流との差分を確認できます。タブを閉じても登録は維持されます。
- **一括フェッチ** では、ワークスペースの概要で選択したリポジトリのリモート情報をマージせずに更新し、途中停止や失敗した項目のみの再試行ができます。
- **Git MM 同期** 非表示のものを含むローカルリポジトリを同期前に確認します。中断後も HEAD、コミット、ファイルの変更を確認できます。強制同期には毎回確認が必要です。
- **変更のグループ化**　ファイルをタスク別に整理し、ワークツリーごとにコミットメッセージの下書きを保存できます。AI にグループ分けを提案させることもできます。絞り込み中もステージ済みの全ファイルが表示されます。ブランチメニューからワークツリーを切り替えられます。
- **Git 2.56+** マージ済みのローカルブランチやワークツリーごとの専用・共有ディレクトリを確認できます。選択したファイルのうち競合を解決したものだけをステージできます。
- **コントリビューションヒートマップ**: GitHub 風の 53 週 × 7 日コミットヒートマップ。カラースケール凡例と統計サマリー（総コミット数 / 最長連続コミット日数 / 最もアクティブな日）を表示し、ホバーでその日のコミット数と Top 3 作成者を表示
- **リモートブランチ追跡**: 右クリックの「追跡」をリモート別にグループ化した 2 段階メニューに変更。メニュー内に固定検索ボックスを内蔵し、多数のリモートブランチから高速に検索
- AI による変更の帰属と統計には `git-ai` を使用します。コードレビュー、コミットメッセージ生成、開発支援には環境設定で指定したモデルサービスを使用します。

## ツールとインストール

| ツール | 入手方法 | 用途 |
| --- | --- | --- |
| Git 2.56.1 | 同梱 | コミット、フェッチ、プル、プッシュ、ワークツリーの操作を実行します。 |
| Git LFS | 内蔵 Git に同梱 | 大容量ファイルを追跡します。システムの Git を使う場合は `git lfs version` が動作することを確認してください。 |
| [Biturbo](https://github.com/hebin123456/Biturbo) | 同梱 | コミットと参照の読み取り、コミットグラフのキャッシュ、ツリーマップの配置、一部の Git 子プロセスの実行を担当します。 |
| [tokei](https://github.com/hebin123456/tokei) | 同梱 | 作業ツリー、ブランチ、タグのコード行、コメント行、空行を言語別に集計します。Apple シリコンではこのツールに Rosetta 2 が必要です。 |
| [gitflow-avh](https://github.com/petervanderdoes/gitflow-avh) | 別途インストール | Git Flow ブランチの開始と終了には `git flow` を呼び出します。 |
| [`git-mm` 3.0+](gitmm/README.ja.md) | 別途インストール | マニフェストからワークスペースを初期化し、複数のリポジトリを同期します。 |
| [`git-ai`](https://github.com/hebin123456/git-ai-release/releases) | 別途インストール | コミットや変更箇所ごとに AI による変更と統計を表示します。 |
| [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest) | 別途インストール | ファイル比較を拡張します。画像と Hex 表示は同梱されています。追加プラグインは環境に合うものを選んでください。 |

### Git の選択と認証情報

全 6 種類の配布パッケージに Git 2.56.1 が含まれます。環境変数 `forkgitinstance` と有効なカスタムパスが優先されます。内蔵版を使うには設定で **ForkPlus Git** を選択してください。

HTTP(S) アカウントは **設定 → 認証情報** で管理します。必要に応じて `git.example.com:8443` のようにポートを指定してください。Git MM の初期化と同期では ForkPlus.AskPass を使用します。再確認を有効にすると保存済みパスワードが削除され、ユーザー名は残ります。ホストのない入力はセッション内でのみ再利用します。保存したパスワードは `credentials.json` に平文で記録されるため、ファイルを保護してください。

## プロジェクト構成

```
ForkPlus/
├── src/
│   ├── ForkPlus/              # メインアプリケーションソース（Avalonia 12 クロスプラットフォーム UI）、XAML、アセット
│   │   ├── Biturbo/           # biturbo native ライブラリの P/Invoke バインディング
│   │   ├── Languages/         # 多言語翻訳ファイル（JSON）
│   │   │   ├── zh-Hans.json   # 簡体字中国語
│   │   │   ├── zh-Hant.json   # 繁体字中国語
│   │   │   ├── ja-JP.json     # 日本語
│   │   │   ├── ko-KR.json     # 한국어
│   │   │   ├── fr-FR.json     # フランス語
│   │   │   ├── de-DE.json     # ドイツ語
│   │   │   ├── es-ES.json     # スペイン語
│   │   │   └── README.md      # 言語ファイル形式の説明
│   │   └── ...
│   ├── ForkPlus.AskPass/      # Git/SSH パスワード入力ヘルパー
│   ├── ForkPlus.RI/           # インタラクティブ rebase エディタヘルパー
│   ├── ForkPlus.AutoUpdater/  # 自動更新ヘルパー（ダウンロード、検証、インストールディレクトリの置換とメインプログラムの再起動）
│   ├── ForkPlus.Plugins.Abstractions/ # プラグイン契約（IDiffViewPlugin / IPluginMetadata など、ホストとプラグインで共有）
│   ├── ForkPlus.Plugins.Ui/   # ホストと組み込みプラグインで共有する差分ビュー UI コンポーネント
│   ├── ForkPlus.Plugins.Image/# 組み込み画像差分プラグイン（plugins/<AssemblyName>/ ディレクトリで配布）
│   ├── ForkPlus.Plugins.Hex/  # 組み込みバイナリ / Hex 差分プラグイン（同上）
│   ├── ForkPlus.Tests/        # xUnit 単体テスト（Avalonia.Headless UI スモークテストを含む）
│   ├── ForkPlus.AskPass.Tests/# AskPass ヘルパーの単体テスト
│   ├── ForkPlus.RI.Tests/     # RI ヘルパーの単体テスト
│   ├── ForkPlus.AutoUpdaterTests/ # 自動更新ヘルパーの単体テスト
│   └── ForkPlus.Plugins.Tests/# プラグイン契約と組み込みプラグインの単体テスト
├── third_party/               # ビルド時に取得するネイティブバイナリ（下記「biturbo native ライブラリの入手元」参照）
├── gitmm/                     # git mm ワークフローリファレンスドキュメント
└── .github/workflows/         # GitHub Actions CI 設定
```

## ビルド

### 前提条件

- Windows 10 以降 / Linux / macOS（クロスプラットフォーム対応）
- .NET 10 SDK
- IDE（任意）：Visual Studio 2026（Windows。リポジトリ直下の `OpenForkPlusInVS2026.cmd` でワンクリックでソリューションを開けます）、Rider、または VS Code
- [Git](https://github.com/hebin123456/git-release/releases) を使用する場合は 2.31 以上が必要です。推奨は 2.40 以上です。Git MM には別途 `git-mm` 3.0 以上をインストールし、環境設定でパスを指定できます。

### ビルド手順

初回ビルドには NuGet と GitHub への接続が必要です。リポジトリのルートで実行してください。

```bash
dotnet build ForkPlus.sln -c Release
```

配布時に対象の Git を [desktop/dugite-native](https://github.com/desktop/dugite-native/releases) から取得し、[BundledGit.props](src/ForkPlus/Git/BundledGit.props) にある SHA-256 と照合します。通常の `dotnet build` では Git は同梱されません。

Visual Studio 2026 でリポジトリ直下の `ForkPlus.sln` を直接開いてビルドすることもできます。

### biturbo native ライブラリの入手元

biturbo native（Rust 製）はリポジトリツリーマップのレイアウト、コミットグラフのキャッシュ、revision header の解析などの機能を提供します。**このバイナリは本リポジトリにはコミットされず**、ビルド時に [Biturbo リポジトリ](https://github.com/hebin123456/Biturbo)の最新 Release から自動取得されます。プラットフォームごとのファイル：

| プラットフォーム | ファイル |
|------|------|
| Windows x64 | `third_party/biturbo.dll` |
| Windows ARM64 | `biturbo-arm64.dll` → `third_party/biturbo.dll` |
| Linux x64 | `third_party/libbiturbo.so` |
| Linux arm64 | `third_party/libbiturbo.so`（Biturbo release の `libbiturbo-arm64.so` アセットをダウンロード後リネーム） |
| macOS arm64 | `third_party/libbiturbo.dylib` |
| macOS x64 | `libbiturbo-x64.dylib` → `third_party/libbiturbo.dylib` |

具体的な仕組み（[ForkPlus.csproj](src/ForkPlus/ForkPlus.csproj) 参照）：

- `RestoreBiturbo` ターゲット（`BeforeTargets=Build`）：現在のプラットフォームのネイティブライブラリが欠損している場合に自動ダウンロード（Windows は PowerShell、Linux/macOS は bash + curl で `uname -s` により `.so` / `.dylib` を選択、Linux はさらに `uname -m` で aarch64 に分岐、いずれもリトライ付き）
- `CopyHelperExecutables` / `PublishHelperExecutables` ターゲット（`AfterTargets=Build` / `Publish`）：ネイティブライブラリと AskPass/RI サブプロセスの成果物を Build / Publish 出力ディレクトリへコピー
- `.gitignore` により `third_party/` 配下のこれらのファイルは除外済み

そのため初回ビルドには GitHub へのネットワークアクセスが必要です。CI では workflow が明示的にダウンロードして検証し（空でなく 1MB 超）、csproj の `RestoreBiturbo` がフォールバックとして機能します。

### tokei の入手元

[tokei](https://github.com/XAMPPRocky/tokei)（MIT ライセンス）は統計パネルの「コード行数」機能に使用されます。ビルド時に [hebin123456/tokei](https://github.com/hebin123456/tokei) リポジトリの最新 Release から**プリコンパイル済みバイナリ**を取得するため、ローカルの Rust ツールチェーンは不要です：

- Windows x64 / ARM64 → 単体 exe、`third_party/tokei.exe` として保存
- Linux x64 / Linux arm64 / macOS → tar.gz（単体の `tokei` バイナリを含む）、解凍して `third_party/tokei` として保存
- Linux arm64 は `tokei-aarch64-unknown-linux-gnu.tar.gz` アセットを使用。macOS 用アセットは x86_64 で、Apple Silicon では Rosetta 2 経由で実行

仕組みは biturbo と同じ：`RestoreTokei` ターゲット（`BeforeTargets=Build`）が自動取得し、CI が明示的にダウンロードして検証、`.gitignore` が成果物を除外します。

### OxyPlot.Avalonia の入手元

チャートライブラリ [OxyPlot.Avalonia](https://github.com/oxyplot/oxyplot-avalonia)（MIT ライセンス）は統計パネルの描画コントロールに使用されます。**公式リポジトリは Avalonia 11 で止まっておりバイナリを公開していない**ため、本リポジトリは [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) フォークが発行する**プリビルド NuGet パッケージ**を利用します（Avalonia 12.1.1 対応のネイティブコンパイル、net8.0 / net10.0 デュアルターゲット）：

- パッケージバージョンには `-avalonia12.x` プレリリースサフィックスが付く（例：`2.1.2-avalonia12.1`）ため、nuget.org の公式 `2.1.2`（Avalonia 11 向け）と混同されることはなく、復元は必ずフォークのパッケージだけにヒットします
- ビルド時にフォークリポジトリの最新 Release から `OxyPlot.Avalonia.<バージョン>.nupkg` を `third_party/nuget/` へダウンロードし（リポジトリ直下の `nuget.config` に登録されたローカルディレクトリソース）、`PackageReference` で復元されます
- 取得メカニズム：ForkPlus.csproj の `RestoreOxyPlotAvalonia` ターゲット（`BeforeTargets=Restore;Build`、ローカル開発用）+ CI の明示的ダウンロードステップ（build.yml、macOS ランナーでの MSBuild Exec の差異を回避）、`.gitignore` が成果物を除外
- アップグレード = フォークリポジトリで `AvaloniaVersion` を変更し `v*` タグを打って新規 Release を公開、本リポジトリ側は `ForkPlus.csproj` の `OxyPlotAvaloniaPackageVersion` の 1 点を変更するだけです

### 継続的インテグレーション

[GitHub Actions](.github/workflows/build.yml) · 既定では 6 環境のビルドと Linux でのテストを実行します。`v*` タグをプッシュし、ビルドとテストが成功するとリリースを公開します。手動実行ではテストのみも選択できます。

| マトリクス | Runner | RID |
|------|--------|-----|
| windows-x64 | windows-latest | win-x64 |
| windows-arm64 | windows-11-arm（ネイティブ ARM64 ランナー、公開リポジトリは無料） | win-arm64 |
| linux-x64 | ubuntu-latest | linux-x64 |
| linux-arm64 | ubuntu-22.04-arm（ネイティブ ARM64 ランナー、公開リポジトリは無料） | linux-arm64 |
| macos-arm64 | macos-latest | osx-arm64 |
| macos-x64 | macos-latest（Apple Silicon 上でクロス publish） | osx-x64 |

配布物には .NET 10 ランタイム、Git、AskPass、RI、更新ツール、Biturbo、tokei、言語ファイル、画像と Hex のプラグインが含まれます。 [Releases](https://github.com/hebin123456/ForkPlus/releases) · [Actions](https://github.com/hebin123456/ForkPlus/actions)

## テスト

- 単体テスト: `dotnet test src/ForkPlus.Tests/ForkPlus.Tests.csproj`（クロスプラットフォーム対応の Avalonia.Headless UI スモーク・E2E テストを含み、単体テストと一緒に実行されます）
- CI ではタグビルドと手動トリガー時に ubuntu ランナーでフルテストスイート（AskPass / RI ヘルパーのテストを含む）を実行します。gitflow-avh と git-lfs に依存します（workflow のコメントを参照）

## 多言語サポート

### 内蔵言語

| 言語コード | 表示名 | 状態 |
|-----------|--------|------|
| `en` | English | ソース言語 |
| `zh-Hans` | 简体中文 | 完全 |
| `zh-Hant` | 繁體中文 | 完全 |
| `ja-JP` | 日本語 | 完全 |
| `ko-KR` | 한국어 | 完全 |
| `fr-FR` | Français | 完全 |
| `de-DE` | Deutsch | 完全 |
| `es-ES` | Español | 完全 |

### 新しい言語の追加

`src/ForkPlus/Languages/` ディレクトリに `<言語コード>.json` ファイルを新規作成するだけで、コード変更なしで追加できます。ファイル形式:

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

詳細は [src/ForkPlus/Languages/README.md](src/ForkPlus/Languages/README.md) を参照してください。

### 国際化 API

コードベースでは以下の API を使用して国際化を実現しています:

- `PreferencesLocalization.Current("English text")` — 単純な文字列の翻訳
- `PreferencesLocalization.FormatCurrent("...{0}...", args)` — パラメータ付き文字列の翻訳
- `PreferencesLocalization.Translate(text, language)` — 特定の言語の翻訳

## ダウンロード

- CI ビルド成果物（タグなしの手動実行）: [Actions](https://github.com/hebin123456/ForkPlus/actions) ページ → 該当する build 実行 → Artifacts（自己完結型、.NET 10 ランタイム同梱、インストール不要）
- 正式リリース: [Releases ページ](https://github.com/hebin123456/ForkPlus/releases)（自己完結型、.NET 10 ランタイム同梱、インストール不要、6 プラットフォームの zip）
- 各バージョンの変更内容は [Release Notes](RELEASE_NOTE.md) を参照してください（元 WPF 版の履歴を含む）

## 開発規約

- アプリケーション自体を変更する場合は `src/ForkPlus` ディレクトリ内にとどまってください。`third_party/` 配下のランタイムバイナリ（biturbo native ライブラリ、tokei）はビルド時に自動取得されるため、バイナリを手動でコミットしないでください
- ビルドでは `third_party/` の既存ファイルを再利用します。Biturbo や tokei を更新する際は対象のバイナリを移動してから再ビルドしてください。
- OxyPlot.Avalonia は [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) フォークのプリビルド nupkg として利用されます（Avalonia 12.1.1 対応でコンパイル済み。公式パッケージは Avalonia 11 で止まっており、その XAML IL は 12 のランタイムで MissingMethodException をスローします）。ビルド時にこのフォークの最新 Release から自動取得されます

## ライセンス

本プロジェクトは [MIT License](LICENSE) の下でオープンソースです。

Copyright (c) 2026 hebin123456
