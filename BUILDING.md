# 构建指南

本文档说明 ForkPlus 的构建环境、编译步骤、测试运行与本地发布。三方件（biturbo / tokei / OxyPlot.Avalonia）的来源与机制详见 [README.md](README.md) 的「编译」一节，此处只讲怎么用。

## 环境要求

| 依赖 | 版本 | 用途 | 缺失时的影响 |
|------|------|------|-------------|
| .NET 10 SDK | 10.0.x | 编译 / 测试 / 发布 | 无法构建 |
| Go SDK | 建议 1.26.x | 构建提交消息校验程序 ForkPlus.GoRegex，仅用 Go 标准库，按目标系统和架构交叉编译 | 源码构建需要 PATH 中有 go，安装包用户无需安装 Go |
| Git | 最低 2.31，推荐 2.40+ | 源码运行与测试。CI 测试使用 2.44+ | 普通构建不打包 Git。正式发布包内置 Git 2.56.1 |
| git-mm | ≥ 3.0 | 多仓库清单、初始化和同步 | 仅 Git MM 工作流需要。可在偏好设置中配置路径 |
| git-ai | 可选 | AI 代码归属与统计 | 不影响通过模型服务进行代码审查和生成提交信息 |
| gitflow-avh | 兼容 git flow 命令 | Git Flow 分支操作和相关测试 | 需要将 `git-flow` 放在 PATH 中 |
| git-lfs | 兼容 git lfs 命令 | 大文件跟踪和相关测试 | 内置 Git 已包含。使用系统 Git 时需确认能运行 `git lfs` |

支持 Windows 10+、Linux 和 macOS。CI 为每个系统分别提供 x64 和 ARM64 构建。

### 安装 .NET 10 SDK

从 [dotnet.microsoft.com](https://dotnet.microsoft.com/download/dotnet/10.0) 下载对应平台的 SDK 安装。Linux 上若采用 tar.gz 手动安装（装到 `~/.dotnet`），需自行 export：

```bash
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_ROOT="$HOME/.dotnet"
```

### 准备本地测试环境（新版 git / gitflow-avh / git-lfs）

以下命令适用于 Ubuntu。安装后，确保运行测试的终端可以通过 PATH 找到相应程序。

```bash
# 新版 git ≥ 2.44（Ubuntu 自带源版本较旧；CI 的 test job 同款步骤）
sudo add-apt-repository -y ppa:git-core/ppa
sudo apt-get update && sudo apt-get install -y git git-lfs
git --version                              # 验证 ≥ 2.44

# gitflow-avh（源码安装）
git clone --depth 1 https://github.com/petervanderdoes/gitflow-avh.git /tmp/gitflow-avh
sudo make -C /tmp/gitflow-avh install      # 或 PREFIX="$HOME/.local" make install
git flow version                            # 验证

# git-lfs（Linux apt / macOS brew / Windows 官网安装包）
git lfs version                             # 验证
```

## 获取与编译

```bash
git clone https://github.com/hebin123456/ForkPlus.git
cd ForkPlus
dotnet build ForkPlus.sln -c Release
```

首次编译需访问 NuGet 和 GitHub。构建脚本会将缺少的 Biturbo、tokei 和 OxyPlot.Avalonia 包下载到 `third_party/`。Biturbo 由 [Biturbo.targets](src/Biturbo.targets) 固定版本并按 RID 分开缓存。切换架构时请检查 tokei 的缓存。

也可用 Visual Studio 2026（Windows，仓库根目录 `OpenForkPlusInVS2026.cmd` 一键打开解决方案）、Rider 或 VS Code 打开 `ForkPlus.sln` 编译。

## 运行

```bash
dotnet run --project src/ForkPlus -c Release
```

调试运行（Debug 配置）同理。应用首次启动会在用户数据目录创建配置（Linux/macOS 为 `~/.local/share/ForkPlus/`）。

## 测试

```bash
dotnet test ForkPlus.sln --nologo --filter 'FullyQualifiedName!~ForkPlus.Tests.Manual'
```

- 以上命令运行单元测试与 Avalonia.Headless 界面测试，跳过按需生成用户手册截图的用例。界面测试使用 Skia 软件渲染，可在无桌面的 Linux 环境中运行。
- 端到端测试会运行真实 Git 命令。请先检查 `git flow version` 和 `git lfs version`。
- 部分测试会重写 `docs/evidence/` 或 `docs/manual/screenshots/` 中的截图。提交前请核对 `git status`。
- [构建工作流](.github/workflows/build.yml) 在 Ubuntu 上把常规测试分为五组并行运行，另有一组按需生成手册截图。
- 在 GitHub Actions 的 **build → Run workflow** 中勾选 `tests_only` 可单独运行五个测试分组，无需等待打包机器。推送版本标签仍会执行全部构建和测试。
- 在 Linux 上使用 .NET 10、Bash 和 jq 可复核分组。先运行 `dotnet build ForkPlus.sln`，再运行 `bash .github/scripts/verify-test-shards.sh`。若用 Release 构建，脚本末尾也加上 `Release`。校验使用 VSTest 输出的完整方法名，核对五组测试和按需截图测试是否有遗漏、重复或意外匹配。参数不同的同一方法只计一次。

## 本地发布（self-contained）

以下 Bash 示例默认发布 Linux x64 版本。请使用空输出目录。跨架构发布时，参照 [构建工作流](.github/workflows/build.yml) 准备匹配的 tokei 文件。Biturbo 根据目标 RID 自动选择。

```bash
# 可选 win-x64、win-arm64、linux-x64、linux-arm64、osx-arm64、osx-x64
(
set -e
RID=linux-x64
ARCH=${RID##*-}

# 先发布主程序，再用自包含版本覆盖主程序复制到输出目录的辅助程序。
for name in ForkPlus ForkPlus.AskPass ForkPlus.RI ForkPlus.AutoUpdater; do
  dotnet publish "src/$name/$name.csproj" -c Release -r "$RID" --self-contained true \
    -p:PlatformTarget="$ARCH" -p:DebugType=none -p:AllowedReferenceRelatedFileExtensions=none \
    -o "publish/$RID" --nologo
done
)
```

从 v6.4.3 起，CI 在 Ubuntu 上交叉发布两种 Mac 包。在 Linux 复现时先将 macOS 版 `tokei-x86_64-apple-darwin.tar.gz` 内的可执行文件放到独立工作目录的 `third_party/tokei`，把上述 RID 改为 `osx-x64` 或 `osx-arm64`。发布后执行 `python3 tools/check-macos.py "publish/$RID" "$RID"`（Python 3.11+），检查主程序及辅助程序的架构、签名数据、运行时目标、原生库和内置 Git 压缩包。代码统计工具 tokei 暂时只有 Intel 版本，Apple Silicon 需要 Rosetta 2 才能运行它。实际启动与系统签名验证仍需在 macOS 完成。

内置图片、Hex 插件及两个共享组件都是纯托管 AnyCPU 程序集，共用不含 RID 的生成目录。主程序仍按目标架构编译。`tools/check-macos.py` 也会拒绝上次构建残留的特定架构插件。

在发布目录检查主程序、ForkPlus.GoRegex、AskPass、RI、自动更新程序、`git.tar.gz`、Biturbo、tokei 及图片和 Hex 插件。缺少自包含的辅助程序时，没有安装 .NET 运行时的设备可能无法输入凭据、进行交互式变基或更新客户端。

## 常见问题

**Q：构建报 biturbo / tokei / OxyPlot nupkg 下载失败？**
三方件从 GitHub Release 拉取，需网络可达 GitHub。请检查代理设置后重试。离线构建可提前准备 `third_party/` 下的文件。Biturbo 使用 `third_party/biturbo/<版本标签>/<RID>/<运行时库名>`，可用 `-p:BiturboCache=<缓存根目录>` 指定其他目录，文件须通过 SHA-256 校验。

**Q：构建通过但启动弹"Git 版本过旧"？**
当前选择的 Git 低于 2.40。安装新版 git，或让应用使用内置 git 实例（偏好设置中的 **ForkPlus Git**）。

**Q：测试里 GitFlow / LFS 相关用例失败？**
对应 gitflow-avh / git-lfs 未安装或不在 PATH。见上文「准备本地测试环境」。跑测试的 shell 必须保证安装目录在 PATH 里（git 经 PATH 查找子命令）。

**Q：Linux 上跑测试需要桌面环境吗？**
不需要。UI 测试基于 Avalonia.Headless + Skia 软件渲染，无显示服务器依赖。

## 内置 Git 的打包与验证

带目标平台的 `dotnet publish` 会通过 `PublishBundledGit` 下载 [dugite-native v2.56.1-1](https://github.com/desktop/dugite-native/releases/tag/v2.56.1-1) 对应的原始压缩包，并按 `src/ForkPlus/Git/BundledGit.props` 校验 SHA-256。普通的 `dotnet build` 不下载 Git。离线发布可用 `-p:GitBundleCache=/path/to/cache` 指定存放上游原名压缩包的目录。只使用系统 Git 的构建可在空输出目录下传入 `-p:BundleGit=false`。

发布目录包含 `git.tar.gz` 和 `Docs/Git/` 下的许可及源码信息。保留原始归档可避免 ZIP 打包和自动更新丢失 Unix 符号链接或执行权限。首次使用时，客户端按照程序集内的清单再次校验，在用户数据目录 `ForkPlus/gitInstance/` 下解压并启动探测，通过后按平台和校验值缓存。新版本使用独立目录，避免覆盖正在运行的 Git。不会写入系统 PATH 或全局 Git 配置。主程序或必要辅助程序缺失时，客户端会在校验归档和检查新实例通过后重新安装。旧缓存保留在同级的 `.incomplete-*` 后缀目录中。

选择顺序为 `forkgitinstance`、偏好设置中有效的 Git 路径、随包 Git、已有 2.50.1 实例、系统 Git。单独安装的 Git MM 和 Git AI 仍可在偏好设置中配置。Linux 需要兼容的 glibc 和 libcurl，Unix 上的 SSH 以及依赖 Perl 等工具的脚本仍需系统提供。

升级时核对上游发布说明和六个归档的摘要，更新清单、版本断言、文档和第三方许可。发布前应核对各平台的对应源码及再分发要求。可在目标系统上执行以下验证，示例使用 Linux x64。

```bash
dotnet publish src/ForkPlus/ForkPlus.csproj -c Release -r linux-x64 --self-contained true -o publish/linux-x64
FORKPLUS_TEST_GIT_ARCHIVE="$PWD/publish/linux-x64/git.tar.gz" dotnet test src/ForkPlus.Tests -c Release --filter BundledGitTests
```
