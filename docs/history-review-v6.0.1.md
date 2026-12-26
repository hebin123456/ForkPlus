# ForkPlus 历史修复复核（截至 v6.0.1）

以 [f7ef635](https://github.com/hebin123456/ForkPlus/tree/f7ef6350f7c5e8372f23d0956b79c86b0e1a69e8) 为基线。下文列出的代码修复发生在该标签之后。已发布的 v6.0.1 安装包不包含这些修复。

[完整提交和版本索引](history-index-v6.0.1.md) 收录基线可达的 470 个提交、166 个版本标签和 150 个版本说明章节的对照结果。逐条索引覆盖的是历史元数据。行为验证选取文件丢失风险、反复修复的模块、公开问题，以及测试把异常表现写成预期的地方。没有逐版重建 166 个旧客户端，也没有逐行复核每个历史差异。

## 复现和修复

| 历史线索 | 实测问题 | 修复与验证 |
|---|---|---|
| v3.3.0 [e7cc782](https://github.com/hebin123456/ForkPlus/commit/e7cc782)、v3.4.0 [c410498](https://github.com/hebin123456/ForkPlus/commit/c410498)、[d766ce1](https://github.com/hebin123456/ForkPlus/commit/d766ce1) | `git stash create --include-untracked` 把选项当成备注。仅有新文件时无快照，混合修改时漏掉新文件。丢弃后撤销可能显示成功，文件却丢失。 | 用独立索引生成标准 stash 第三父提交。实际删除再恢复，校验二进制内容、中文路径、暂存与未暂存状态、已有 stash 和忽略文件。启用撤销后，已提交过的仓库若快照失败会中止丢弃。无首个提交时另行确认。 |
| v3.4.0 说明中的删除本地分支，[c410498](https://github.com/hebin123456/ForkPlus/commit/c410498) | 快照仅知道当前分支。删除另一条分支后点撤销，记录消失，分支没回来。旧端到端测试只断言删除成功。 | 从删除窗口和仓库健康页记录实际删除的本地分支名与提交号。恢复用 `git update-ref --stdin` 的原子 create 操作。实测原提交一致、同名冲突不覆盖、批量部分失败仅记录已删项。 |
| 撤销、重做与工具栏历史 | 恢复分离 HEAD 可能回退当前分支。分支已删、快照冲突或取消时可能误报成功。多步撤销后的重做顺序不对。 | 分离检出不改原分支。检查目标分支和快照，跨分支发现目标已移动会停止。每次选择只排队一次，本地恢复成功后才移动历史记录。自动贮藏前明确提示包含未跟踪文件。 |
| 创建分支与标签，[4fc4ef6](https://github.com/hebin123456/ForkPlus/commit/4fc4ef6)、[a7bffdc](https://github.com/hebin123456/ForkPlus/commit/a7bffdc) | 输入框允许空格、控制字符、`.lock` 路径段等 Git 拒绝的名称。附注标签可能显示空的创建者和日期。 | 区分完整引用名与 Git Flow 前缀。按标签完整引用读取创建者、邮箱、日期和正文，分别验证附注与轻量标签。 |
| 补丁导出，[a7bffdc](https://github.com/hebin123456/ForkPlus/commit/a7bffdc)、[1d989a8](https://github.com/hebin123456/ForkPlus/commit/1d989a8)、[641ffbc](https://github.com/hebin123456/ForkPlus/commit/641ffbc) | 预览方向和输出方式与实际导出不同。根提交区间可能为空。旧分隔符会吞掉含 `F\|!-` 的标题。单选合并提交可能意外导出上一条普通提交。 | 预览和导出共用范围，支持正反选择、根提交和精确单提交。用 NUL 分隔字段。分叉端点或无可导出提交时报告失败，验证已有文件没有被覆盖。 |

可复查 [撤销快照测试](../src/ForkPlus.Tests/UndoSnapshotRegressionTests.cs)、[撤销栈测试](../src/ForkPlus.Tests/UndoRedoStackTests.cs)、[分支窗口测试](../src/ForkPlus.Tests/E2e11BranchOperationsTests.cs)、[标签窗口测试](../src/ForkPlus.Tests/E2e12TagOperationsTests.cs) 和 [补丁测试](../src/ForkPlus.Tests/E2e19PatchSnapshotTests.cs)。三轮修复前的定向验证分别有 8、14、1 个失败用例。它们包含参数化输入和纠正过预期的旧测试，不能按 23 个独立缺陷计数。

### 恢复能力的边界

- 仅恢复本地分支名和指向的提交。不会重建远端、工作树、上游配置或分支 reflog，也不会通过重做自动再次强删分支。恢复分支前需要先逐步撤销其后的工作区操作。受影响的创建标签、纯建分支、删除远端或远端分支操作不再写入无法恢复这些对象的工作区撤销记录。创建并检出分支时，撤销只切回原位置。
- 工作区历史属于当前会话。快照写入本地 Git 对象库，不推送且不修改用户的 stash 列表。确认恢复前的自动贮藏会新增可见 stash。不要把它当作长期备份。未跟踪文件很多或很大时，创建快照会增加读取和写入开销。Git 忽略的文件、嵌套仓库内容和子模块内部修改不在此保证内。
- 恢复冲突会返回失败并保留历史。Git 的检出、重置与应用快照分多步执行，失败时可能已经改变工作区。若执行过自动贮藏，可从 stash 找回此前内容。

## 反复修复的模块和公开反馈

| 问题 | 追溯到的提交 | 本轮验证与缺口 |
|---|---|---|
| [#1 管道断开](https://github.com/hebin123456/ForkPlus/issues/1) | [b0af69f](https://github.com/hebin123456/ForkPlus/commit/b0af69f) | 核对 `IpcServer` 在 Windows 捕获管道异常，Unix 跳过 WaitForPipeDrain。管道测试覆盖 Unicode 往返，未重放 Windows 进程断开时序。 |
| [#2 未暂存文件与差异](https://github.com/hebin123456/ForkPlus/issues/2)、[PR #4](https://github.com/hebin123456/ForkPlus/pull/4) | [64357b5](https://github.com/hebin123456/ForkPlus/commit/64357b5)、[c149ee9](https://github.com/hebin123456/ForkPlus/commit/c149ee9)、[e58fc37](https://github.com/hebin123456/ForkPlus/commit/e58fc37)、[c939775](https://github.com/hebin123456/ForkPlus/commit/c939775) | `StatusConsistencyTests`、`E2e05ChangesAndCommitTests` 覆盖重命名、按原路径暂存、局部刷新和提交界面。没有复用反馈人的原仓库。 |
| [#5 窗口尺寸变零](https://github.com/hebin123456/ForkPlus/issues/5)、[#6 大量分支时菜单慢](https://github.com/hebin123456/ForkPlus/issues/6) | [ea26eed](https://github.com/hebin123456/ForkPlus/commit/ea26eed)、[a17d323](https://github.com/hebin123456/ForkPlus/commit/a17d323) | 窗口状态、坐标映射和侧栏交互测试通过。仍需 Windows 多显示器 DPI 和大分支量的实机菜单延迟验证。 |
| [#10 中文提交消息空格](https://github.com/hebin123456/ForkPlus/issues/10) | [d1a13a7](https://github.com/hebin123456/ForkPlus/commit/d1a13a7) | `CommitCaretNavigationRegressionTests` 验证中英文间空格宽度、光标停靠和 CRLF 删除。未验证原用户的 Windows 字体与输入法，保留原问题状态。 |
| 工作树和轨道图 | [93ca904](https://github.com/hebin123456/ForkPlus/commit/93ca904)、[d249e64](https://github.com/hebin123456/ForkPlus/commit/d249e64)、[36838f5](https://github.com/hebin123456/ForkPlus/commit/36838f5)、[ba80f4c](https://github.com/hebin123456/ForkPlus/commit/ba80f4c) | `RevisionGraphScrollTests` 验证拖动滚动条时工作树刷新。`GraphRecoveryTests` 验证首行失败重试、跨页合并、十万行跳转、过期回调和搜索导航。未重新测量物理设备帧率。 |
| Git MM 和后台获取 | [1f787e8](https://github.com/hebin123456/ForkPlus/commit/1f787e8)、[6728919](https://github.com/hebin123456/ForkPlus/commit/6728919)、[d6dcf09](https://github.com/hebin123456/ForkPlus/commit/d6dcf09)、[3681de4](https://github.com/hebin123456/ForkPlus/commit/3681de4)、[d265687](https://github.com/hebin123456/ForkPlus/commit/d265687) | `GitMmPerformanceTests`、`GitMmWorkspaceRegressionTests`、`WorkspaceFetchTests` 覆盖嵌套工作树、重命名、默认分支、状态复用、相对远端及撤销排队获取。未连接用户生产远端。 |
| Git AI 与作者归属 | [593010a](https://github.com/hebin123456/ForkPlus/commit/593010a)、[b6ddb29](https://github.com/hebin123456/ForkPlus/commit/b6ddb29)、[712c7eb](https://github.com/hebin123456/ForkPlus/commit/712c7eb)、[bae3e27](https://github.com/hebin123456/ForkPlus/commit/bae3e27) | `GitAiStatsTests`、`GitAiSubcommandPathTests`、`AiAuthorshipStatsEndToEndTests`、`E2e24AiTests` 覆盖解析、命令发现、归属统计与窗口。没有调用付费模型服务。 |

查看时公开记录另含 #7、#8、#11 的功能建议及 #9 的反馈，未将它们计为复现缺陷。没有修改历史问题、PR 或标签。

## 版本号与发布说明

159 个标签与当时的 `AssemblyInformationalVersion` 一致。另有 7 个差异，仅能证明当时源码的版本字段不同。

| 标签 | 源码版本 |
|---|---|
| 1.0.1 | 1.0.0 |
| v2.1.1 | 2.1.0 |
| v3.2.0 | 3.1.1 |
| v3.10.2 | 3.10.1 |
| v4.0.1、v4.0.2 | 4.0.0 |
| v4.0.4 | 4.0.3 |

v4.0.5 说明明确记载 v4.0.4 没有构建产物。144 个标签在对应版本中能找到同名章节。当前文件从 v1.3.0 开始维护，基线中缺少单独章节的 16 个标签有 10 个更早。可直接查阅旧文件中保留的 [v1.5.1](https://github.com/hebin123456/ForkPlus/blob/v1.5.1/RELEASENOTES.md#v151) 和 [v4.1.3](https://github.com/hebin123456/ForkPlus/blob/v4.1.3/RELEASE_NOTE.md#v413)。

[发布测试](../src/ForkPlus.Tests/ReleaseNotesProviderTests.cs) 在 GitHub 发布标签构建中检查客户端版本与随包说明。用本地环境变量模拟 `v6.0.1` 时校验通过，模拟错误标签 `v0.0.0` 时按预期拒绝。这个负向测试不计入下方结果。

## 测试结果和统计口径

按标题筛到 279 个修复候选，其中 225 个涉及产品代码。69 个同时修改测试项目源码，156 个未同时修改。它们包含功能性改动，标题也有遗漏。仅凭同一提交的文件变化无法判断此前或后续是否有测试。

在 Linux 上用 .NET SDK 10.0.405、运行时 10.0.16、Git 2.56.1、Git LFS 和 gitflow-avh 运行 Release 配置。主项目按发布工作流的五个筛选器执行，另跑四个附属测试项目。主项目构建有 146 条警告、0 个错误。下表统计最终回归轮次，失败和跳过均为 0。

| 套件 | 通过 |
|---|---:|
| 核心 A / B | 4,741 / 381 |
| 界面端到端三组 | 29 / 78 / 80 |
| AskPass / 交互式变基 / 自动更新 / 插件 | 10 / 6 / 65 / 42 |
| 总计 | 5,432 |

单独按类筛选，`SourceFileCoverageManifestTests` 和 `ClassCoverageManifestTests` 共 3,444 项，占总数 63.4%。包含 1,456 条文件登记、1,984 条类型登记以及 4 项整体一致性检查。1,962 条类型登记引用了同一个 `UNIT-SOURCE-COVERAGE-001` 标识符。这些检查能发现漏登记，不能证明对应类型的行为正确。其余 1,988 项还包含静态检查和单元测试，只有一部分实际操作了 Git 或窗口。未将专项重跑重复相加。

## 复查方法

在包含完整标签的非浅克隆根目录运行 `python3 tools/review-history.py v6.0.1` 即可输出历史索引。可按提交号查阅原提交，也可以从标签列进入该版本源码，核对同一版本的说明。回归测试筛选条件见 [build.yml](../.github/workflows/build.yml) 的五个分片。

实机复查建议优先覆盖三组环境。第一组在 Windows 跨屏切换 DPI、重启并重新打开多工作树仓库，确认窗口尺寸、轨道图滚动条和分支菜单。第二组用 Windows 中文输入法混排中英文及空格，同时验证光标和换行。第三组在大量未跟踪文件、Git LFS 和不同 Git 版本下记录暂存及撤销的延迟和对象库增量。
