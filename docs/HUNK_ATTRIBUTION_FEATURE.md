# v5.7.0-feature：hunk 级归属轻量版（验证指南）

> 分支：`feature/hunk-attribution`　tag：`v5.7.0-feature`
> 注意：**本次不改内部版本号**（`AssemblyInfo.cs` 仍是 5.6.5），等你验证通过合回主干时再统一升版本。

## 这是什么

借鉴竞品调研里「hunk 级归属 / 并行分支」的思想，做一个**不改工作区模型**的轻量版：

> 在同一个文件里选中不同意图的改动块（hunk）→ 分别打标签 → 按标签导出成多个 `.patch` 文件。

典型场景：一个 `OrderService.cs` 同时改了「修 bug」「新功能」「重构」三处，过去只能整文件提交或用 stash 反复切分支；现在可以把三处选区分别标记成 `fix/bug`、`feat/coupon`、`refactor`，一键导出三个独立补丁，各退各的 PR。

**边界**：只做「给 patch 快照打标签分组并导出」，不接管工作区、不做虚拟分支、不碰 git index——所以不会破坏现有的行级暂存链路。

## 怎么验证

1. 下载 `v5.7.0-feature` Release 的对应平台安装包并安装。
2. 打开任意一个仓库，进入**提交页**或**工作区 diff**，打开一个有多个改动块的文件。
3. 在 diff 编辑器里**选中一段改动行**（鼠标拖选，或点某个 hunk 让它成为活动块）。
4. **右键** → 菜单底部新增分隔线下的 **`Hunk Attribution…`**（快捷键 `Ctrl+Shift+A`）。
5. 在弹出窗口里：
   - 在「标签」框输入意图名，如 `fix/bug`；
   - 点 **「加入当前选区」**——右侧列表出现一条记录（文件 + 行数 + 时间）；
   - 回到 diff 再选另一段，换个标签 `feat/coupon`，再「加入当前选区」；
   - 左侧「分组列表」会按标签聚合，点某组右侧只显示该组记录；
   - 「移除所选」可删掉误加的记录。
6. **（可选）AI 建议标签 / 智能分组**——需在偏好设置 → AI Enhancement 配好服务（与 AI 提交消息共用一套配置）：
   - **「AI 建议标签」**：在 diff 里选中一段改动 → 点此按钮 → AI 读取该改动的 patch，自动把建议标签（如 `fix/bug`）填进标签框，下方显示理由，确认后点「加入当前选区」即可；
   - **「AI 智能分组」**：加了若干条记录后点此按钮 → AI 通读所有记录的 patch，按逻辑意图重新分配标签并批量应用（同意图自动归到同一组），适合改动多、手动分类费劲的场景。
   - 两个按钮复用现有 AI 服务的流式输出 + 重试 + 排队等待；未配置 AI 时统一弹「打开偏好设置」提示。
7. 点右下角 **「按标签全部导出…」**，选一个目录——会生成 `hunk-fix_bug.patch`、`hunk-feat_coupon.patch` 等，每个文件只含对应标签的改动。
7. 用 `git apply --check hunk-fix_bug.patch` 可验证补丁可独立应用。

工作区 diff（`FileDiffControl`）和提交 diff（`CommitFileDiffControl`，含插件文本视图）都挂了入口。

## 实现结构（改动清单）

| 文件 | 作用 |
|---|---|
| `src/ForkPlus/Git/Diff/HunkAttribution.cs` | 数据模型 `HunkAttribution` + 纯逻辑服务 `HunkAttributionService`（增删/分组/按组生成合并 patch/批量改标签） |
| `src/ForkPlus/Accounts/AiServices/OpenAiService.cs` | 新增 `SuggestHunkLabel`（单个改动建议标签）、`SuggestHunkGrouping`（智能分组）及对应 JSON 解析，复用流式/重试/本地化 |
| `src/ForkPlus/Accounts/AiServices/HunkAttributionSuggestion.cs` | AI 建议的输入/输出数据模型（3 个类） |
| `src/ForkPlus/UI/Controls/Commands/CopyAsPatchCommand.cs` | 暴露 `GetSelectedPatchString(editor)`，复用现有「选中行→patch」提取逻辑（原「Copy as Patch」行为不变） |
| `src/ForkPlus/UI/Controls/Commands/HunkAttributionCommand.cs` | 右键菜单入口 + 进程级单例服务 |
| `src/ForkPlus/UI/Dialogs/HunkAttributionWindow.axaml(.cs)` | 归属管理器：打标签、分组列表、明细、按标签批量导出 |
| `src/ForkPlus/UI/Controls/FileDiffControlCommands.cs` | 聚合类新增 `HunkAttribution` 命令 |
| `src/ForkPlus/UI/Controls/CommitFileDiffControl.cs`、`FileDiffControl.cs` | 三处右键菜单挂载入口 |
| `src/ForkPlus.Tests/HunkAttributionServiceTests.cs` | 11 个单元测试（分组、合并 patch、增删、清洗） |
| `src/ForkPlus.Tests/HunkAttributionAiTests.cs` | 8 个单元测试（AI 输出解析/规范化/去重、批量改标签） |
| `src/ForkPlus/Languages/*.json`（8 语言） | 新增 14 个 AI 建议相关 i18n key，含中英日韩法德西 |
| `src/ForkPlus.Tests/SourceFileCoverageManifest.cs`、`ClassCoverageManifest.cs` | 新源文件/类登记到覆盖清单（CI 完整性门禁要求） |

## 已知限制（验证时留意）

- 归属记录是**进程内单例**，重启 ForkPlus 后清空；本版不做持久化。
- patch 快照是加入那一刻的文本，之后文件内容再变不会自动更新快照。
- 「加入当前选区」取的是打开窗口时编辑器的选中态；若窗口打开前已清空选区，会提示「无选中改动」。
- 标签即导出文件名（非法文件名字符会替换为 `_`），同名标签的记录合并进同一个 `.patch`。
