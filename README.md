# ForkPlus

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Build](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml/badge.svg)](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/hebin123456/ForkPlus)](https://github.com/hebin123456/ForkPlus/releases)
[![Pages](https://img.shields.io/badge/docs-GitHub%20Pages-blue?logo=githubpages&logoColor=white)](https://hebin123456.github.io/ForkPlus/)

ForkPlus 是一款跨平台 Git 桌面客户端。你可以沿提交轨道图追踪分支，逐行比较和暂存改动，解决冲突，或在同一工作区里管理多个仓库和关联工作树。

**[下载](https://github.com/hebin123456/ForkPlus/releases/latest)** · [用户手册](https://hebin123456.github.io/ForkPlus/) · [版本记录](RELEASE_NOTE.md) · [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest)

> 构建环境与编译步骤详见 [BUILDING.md](BUILDING.md)。

[English](README.en.md) | [简体中文](README.md) | [繁體中文](README.zh-Hant.md) | [日本語](README.ja.md) | [한국어](README.ko.md) | [Français](README.fr.md) | [Deutsch](README.de.md) | [Español](README.es.md)

## 主要特性

- **提交与历史**　查看提交轨道图、文件历史和差异，按行或按块暂存，交互式变基，撤销支持的本地操作。在合并提交中回顾冲突解决，在 Reflog 中对比变基前后的补丁。
- **[稀疏检出](docs/manual/ch-15-submodule-worktree.html#sparse)**　按目录缩小当前工作树，只保留需要的项目。可以先预览文件范围，之后恢复完整检出。
- **[工作区总览](docs/evidence/e2e/workspace-overview/01-workspace.png)**　对照仓库、关联工作树和 Git MM 子仓库的改动、冲突及上游差异。可以锁定工作树或修复移动后的目录。轨道图上的工作树标记显示改动数，点击可打开对应路径。批量获取或仅快进拉取后，可按仓库、结果和提交号筛选报告。
- **[批量获取](docs/evidence/e2e/workspace-overview/02-fetch.png)**　勾选多个仓库获取远端更新，可中途停止或只重试失败项。获取不会合并代码。需要更新本地分支时，另选「仅快进拉取」，核对可更新的仓库和跳过原因后再确认。
- **Git MM 同步**　[预检](docs/manual/screenshots/current/check.png)会检查本地发现的仓库，包括隐藏项。操作结束后可打开[同步报告](docs/manual/screenshots/current/report.png)，对照前后分支、HEAD、文件变化和本地改动数。强制同步需逐次确认。选中可同步的子仓后，可单独预检并同步它。
- **[Git MM 命令参考](gitmm/README.md)**　点击子仓库列表上方的「?」可离线查阅 Start、Sync 和 Upload。用鼠标或方向键[切换手册语言](docs/manual/screenshots/18-gitmm/reference.png)，客户端语言保持不变。
- **[改动分组](docs/evidence/e2e/change-tasks/01-tasks.png)**　按任务整理文件、保存提交草稿，可选用 AI 建议分组。[筛选任务](docs/evidence/e2e/change-tasks/02-filter.png)时仍显示全部已暂存文件。从“分支”菜单可快速切换工作树。
- **Git 2.56 功能**　预览已合并的本地分支，查看工作树专属目录和共享目录，或仅暂存选中且已解决的冲突文件。
- **AI 辅助**　在偏好设置中配置模型服务后，可审查改动、生成提交信息和辅助修改代码。另装 `git-ai` 可查看 AI 代码归属与统计。
- **仓库统计**　用热力图查看提交活动，用树图查找占用空间较大的文件，按工作区、分支或标签统计各语言的代码行数。
- **平台与界面**　支持 Windows、Linux、macOS 的 x64 和 ARM64 版本。发布包自带 .NET 10 运行时，界面基于 Avalonia 12，内置 8 种语言和 22 套主题。

[轨道图性能测试](docs/performance-6.0.0.md) · [Git 凭据与弹窗](docs/credential-popup-unification.md)

## 工具与安装

| 工具 | 如何获取 | 用途 |
| --- | --- | --- |
| Git 2.56.1 | 随包提供 | 执行提交、获取、拉取、推送和工作树操作。 |
| Git LFS | 随内置 Git 提供 | 跟踪大文件。使用系统 Git 时，确认 `git lfs version` 可以运行。 |
| [Biturbo](https://github.com/hebin123456/Biturbo) | 随包提供 | 读取提交和引用、缓存提交图、计算仓库树图布局并运行部分 Git 子进程。 |
| [tokei](https://github.com/hebin123456/tokei) | 随包提供 | 按语言统计工作区、分支或标签中的代码、注释与空行。在搭载 Apple 芯片的 Mac 上，运行此工具需要 Rosetta 2。 |
| [gitflow-avh](https://github.com/petervanderdoes/gitflow-avh) | 按需安装 | 从界面启动或完成 Git Flow 分支时会调用 `git flow`。 |
| [`git-mm` 3.0+](gitmm/README.md) | 按需安装 | 根据清单初始化工作区并同步多个子仓库。 |
| [`git-ai`](https://github.com/hebin123456/git-ai-release/releases) | 按需安装 | 查看提交和代码片段的 AI 归属与统计。 |
| [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest) | 按需安装 | 扩展文件对比视图。图片与二进制（Hex）对比已内置，其他插件请按平台下载。 |

### Git 实例与凭据

内置 Git 在首次使用时离线解压。ForkPlus 优先使用环境变量 `forkgitinstance` 指向的程序，其次是偏好设置中选定的有效路径。要使用内置版本，请确认没有设置该变量，再到 **偏好设置 → Git** 选择 **ForkPlus Git**。

在 **偏好设置 → 凭据** 管理 HTTP(S) 账号，主机名可带端口，例如 `git.example.com:8443`。Git MM 初始化与同步使用 ForkPlus.AskPass。已记住的密码可自动填入，关闭“不再询问”会清除 ForkPlus 保存的密码并保留用户名。无主机名的 Git MM 提示只在当前会话复用。

> **密码存储**　勾选记住密码后，ForkPlus 会将密码以明文写入本机的 `credentials.json`。请限制该文件的访问权限，不要将它附在问题报告中。

## 项目结构

```
ForkPlus/
├── src/
│   ├── ForkPlus/              # 主应用程序源码（Avalonia 12 跨平台 UI）、XAML、资源
│   │   ├── Biturbo/           # biturbo native 三方件的 P/Invoke 绑定
│   │   ├── Languages/         # 多语言翻译文件（JSON）
│   │   │   ├── zh-Hans.json   # 简体中文
│   │   │   ├── zh-Hant.json   # 繁體中文
│   │   │   ├── ja-JP.json     # 日本語
│   │   │   ├── ko-KR.json     # 한국어
│   │   │   ├── fr-FR.json     # Français
│   │   │   ├── de-DE.json     # Deutsch
│   │   │   ├── es-ES.json     # Español
│   │   │   └── README.md      # 语言文件格式说明
│   │   └── ...
│   ├── ForkPlus.AskPass/      # Git/SSH 密码输入辅助程序
│   ├── ForkPlus.RI/           # 交互式 rebase 编辑器辅助程序
│   ├── ForkPlus.AutoUpdater/  # 自动更新辅助程序（下载、校验、替换安装目录并重启主程序）
│   ├── ForkPlus.Plugins.Abstractions/ # 插件契约（IDiffViewPlugin / IPluginMetadata 等，宿主与插件共享）
│   ├── ForkPlus.Plugins.Ui/   # 宿主与内置插件共享的对比视图 UI 组件
│   ├── ForkPlus.Plugins.Image/# 内置图片对比插件（按 plugins/<AssemblyName>/ 目录分发）
│   ├── ForkPlus.Plugins.Hex/  # 内置二进制 / Hex 对比插件（同上）
│   ├── ForkPlus.Tests/        # xUnit 单元测试（含 Avalonia.Headless UI 冒烟测试）
│   ├── ForkPlus.AskPass.Tests/# AskPass 辅助程序单元测试
│   ├── ForkPlus.RI.Tests/     # RI 辅助程序单元测试
│   ├── ForkPlus.AutoUpdaterTests/ # 自动更新辅助程序单元测试
│   └── ForkPlus.Plugins.Tests/# 插件契约与内置插件单元测试
├── third_party/               # 构建期拉取的原生二进制（见下文「Biturbo 原生库来源」）
├── gitmm/                     # git mm 工作流参考文档
└── .github/workflows/         # GitHub Actions CI 配置
```

## 编译

### 环境要求

- Windows 10 或更高版本 / Linux / macOS（跨平台支持）
- .NET 10 SDK
- IDE（可选）：Visual Studio 2026（Windows，可用仓库根目录的 `OpenForkPlusInVS2026.cmd` 一键打开解决方案）、Rider 或 VS Code
- 自行选择 [Git](https://github.com/hebin123456/git-release/releases) 时最低需要 2.31，建议 2.40 或更高版本。Git MM 工作流另需 `git-mm` 3.0 或更高版本，可在偏好设置中指定路径。

### 编译步骤

首次构建需要访问 NuGet 和 GitHub。请在仓库根目录执行以下命令。

```bash
dotnet build ForkPlus.sln -c Release
```

发布时从 [desktop/dugite-native](https://github.com/desktop/dugite-native/releases) 下载对应平台的 Git 压缩包，按 [BundledGit.props](src/ForkPlus/Git/BundledGit.props) 校验 SHA-256。普通 `dotnet build` 不打包 Git。

也可用 Visual Studio 2026 直接打开仓库根目录的 `ForkPlus.sln` 编译。

### Biturbo 原生库来源

应用、测试和发布都使用 [Biturbo v1.1.8](https://github.com/hebin123456/Biturbo/releases/tag/v1.1.8)。[Biturbo.targets](src/Biturbo.targets) 按目标 RID 选择原生库，无 RID 时使用当前 .NET SDK 的平台。首次构建从 GitHub 下载并缓存到 `third_party/biturbo/v1.1.8/<RID>/`，构建和发布时校验 SHA-256。切换目标架构无需清理 Biturbo 缓存。

| RID | GitHub Release → `third_party/biturbo/v1.1.8/<RID>/` |
|-----|-------------------------|
| win-x64 | `biturbo.dll` |
| win-arm64 | `biturbo-arm64.dll` → `biturbo.dll` |
| linux-x64 | `libbiturbo.so` |
| linux-arm64 | `libbiturbo-arm64.so` → `libbiturbo.so` |
| osx-arm64 | `libbiturbo.dylib` |
| osx-x64 | `libbiturbo-x64.dylib` → `libbiturbo.dylib` |

### tokei 来源

[tokei](https://github.com/XAMPPRocky/tokei)（MIT 协议）用于统计面板的"代码行数"功能。构建期从 [hebin123456/tokei](https://github.com/hebin123456/tokei) 仓库的最新 Release 拉取**预编译二进制**，不再需要本地 Rust 工具链：

- Windows x64 / ARM64 → 裸 exe，存为 `third_party/tokei.exe`
- Linux x64 / Linux arm64 / macOS → tar.gz（内含裸 `tokei` 二进制），解压存为 `third_party/tokei`
- Linux arm64 使用 `tokei-aarch64-unknown-linux-gnu.tar.gz` 资产；macOS 资产为 x86_64，Apple Silicon 经 Rosetta 2 运行

`RestoreTokei` target（`BeforeTargets=Build`）自动拉取，CI 显式下载并校验，`.gitignore` 忽略产物。

### OxyPlot.Avalonia 来源

图表库 [OxyPlot.Avalonia](https://github.com/oxyplot/oxyplot-avalonia)（MIT 协议）用于统计面板的绘图控件。**官方仓库停留在 Avalonia 11 且不发布二进制**，本仓库消费 [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) fork 发行的**预编译 NuGet 包**（按 Avalonia 12.1.1 原生编译，net8.0 / net10.0 双目标）：

- 包版本带 `-avalonia12.x` 预发布后缀（如 `2.1.2-avalonia12.1`），与 nuget.org 官方 `2.1.2`（面向 Avalonia 11）永不混淆，恢复只命中 fork 包
- 构建期从 fork 仓库 latest Release 下载 `OxyPlot.Avalonia.<版本>.nupkg` 到 `third_party/nuget/`（仓库根 `nuget.config` 注册的本地目录源），由 `PackageReference` 恢复
- 拉取机制：ForkPlus.csproj 的 `RestoreOxyPlotAvalonia` target（`BeforeTargets=Restore;Build`，本地开发）+ CI 显式下载步骤（build.yml，规避 macOS runner 上 MSBuild Exec 差异），`.gitignore` 忽略产物
- 升级 = fork 仓库改 `AvaloniaVersion` 后打 `v*` tag 发新 Release，本仓库改 `ForkPlus.csproj` 的 `OxyPlotAvaloniaPackageVersion` 单点即可

### 持续集成

[GitHub Actions](.github/workflows/build.yml) · 默认运行六个平台的构建和 Linux 测试。推送 `v*` 标签并通过构建和测试后才会自动发布。手动运行可选择仅测试。

| 矩阵 | Runner | RID |
|------|--------|-----|
| windows-x64 | windows-latest | win-x64 |
| windows-arm64 | windows-11-arm（原生 ARM64 runner，公开仓库免费，v5.4.2 起） | win-arm64 |
| linux-x64 | ubuntu-latest | linux-x64 |
| linux-arm64 | ubuntu-22.04-arm（原生 ARM64 runner，公开仓库免费） | linux-arm64 |
| macos-arm64 | ubuntu-latest | osx-arm64 |
| macos-x64 | ubuntu-latest | osx-x64 |

发布包包含 .NET 10 运行时、Git、AskPass、RI、自动更新程序、Biturbo、tokei、语言文件及图片和 Hex 插件。 [Releases](https://github.com/hebin123456/ForkPlus/releases) · [Actions](https://github.com/hebin123456/ForkPlus/actions)

## 测试

- 单元测试：`dotnet test src/ForkPlus.Tests/ForkPlus.Tests.csproj`（含 Avalonia.Headless UI 冒烟与端到端测试，跨平台，随单测一起运行）
- CI 在 tag 构建与手动触发时于 ubuntu runner 上运行全量测试（含 AskPass / RI 辅助程序测试），环境依赖 gitflow-avh 与 git-lfs（见 workflow 注释）

## 多语言支持

### 内置语言

| 语言代码 | 显示名称 | 状态 |
|---------|---------|------|
| `en` | English | 源语言 |
| `zh-Hans` | 简体中文 | 完整 |
| `zh-Hant` | 繁體中文 | 完整 |
| `ja-JP` | 日本語 | 完整 |
| `ko-KR` | 한국어 | 完整 |
| `fr-FR` | Français | 完整 |
| `de-DE` | Deutsch | 完整 |
| `es-ES` | Español | 完整 |

### 添加新语言

在 `src/ForkPlus/Languages/` 目录下新建 `<语言代码>.json` 文件即可，无需修改代码。文件格式：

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

详见 [src/ForkPlus/Languages/README.md](src/ForkPlus/Languages/README.md)。

### 国际化 API

代码中通过以下 API 实现国际化：

- `PreferencesLocalization.Current("English text")` — 简单字符串翻译
- `PreferencesLocalization.FormatCurrent("...{0}...", args)` — 带参数的字符串翻译
- `PreferencesLocalization.Translate(text, language)` — 指定语言的翻译

## 下载

- 正式发布版本：[Releases 页面](https://github.com/hebin123456/ForkPlus/releases)（六个平台分别提供自带 .NET 10 运行时的 ZIP 包）
- Windows ([Scoop](https://scoop.sh/)) · `scoop install https://github.com/hebin123456/ForkPlus/releases/latest/download/forkplus.json` → `scoop update forkplus`
- 各版本变更详情请查阅 [Release Notes](RELEASE_NOTE.md)（含 WPF 版历史）

## 开发约定

- 修改应用程序本身时，保持在 `src/ForkPlus` 目录内；`third_party/` 下的运行时二进制（biturbo native 库、tokei）由构建期自动拉取，不要手动提交二进制文件
- 构建时会复用 `third_party/` 中已有的文件。升级 Biturbo 或 tokei 时，请先移走对应平台的旧文件再重新构建。
- 图表库 OxyPlot.Avalonia 消费 [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) fork 的预编译 nupkg（按 Avalonia 12.1.1 编译；官方包停留在 Avalonia 11，其 XAML IL 在 12 运行时会 MissingMethodException），构建期从该 fork 的 latest Release 拉取

## 许可证

本项目基于 [MIT License](LICENSE) 开源。

Copyright (c) 2026 hebin123456
