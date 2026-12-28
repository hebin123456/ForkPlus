# ForkPlus 6.5.3 排查结果与 6.6.0 交付记录

6.6.0 已实现轨道图工作树标记、工作树锁定与路径修复、Git MM 前后状态对照、多仓库仅快进拉取和批量分支删除预览。下文保留原始排查数据及竞品参考。日期索引缓存与堆叠分支仍是后续候选。

## 6.6.0 复测

- 两个本地分支共享一个提交时，只选一个，独有提交计数为 0。两个一起选时计数为 1。再添加一个指向相同提交的远端跟踪分支后，计数回到 0。同时选择移除该上游时，计数为 1。
- 在同一临时仓库中分别模拟旧版和新版批量预览所需的 Git 命令。50 个未合并分支的初始查询由 151 次减少到 2 次。预热一次后各测 7 次，中位耗时分别为 725.21 ms 和 19.88 ms。该对照不包括 UI 渲染和展开明细后的查询。
- 使用本地裸仓库验证了取消拉取预览、分支切换、本地文件改动、确认后分叉和正常快进。工作树测试覆盖同一提交上的多条路径、带空格的新目录、锁定原因和错误登记拒绝。

## 6.5.3 已处理的问题

基线为 [6.5.2 源码](https://github.com/hebin123456/ForkPlus/tree/c702b9e)，在 Linux x64、Git 2.56.1 和 .NET 10 下使用隔离仓库复现。

| 操作 | 6.5.2 观察结果 | 6.5.3 行为 |
| --- | --- | --- |
| 单独移除工作树，或删除分支时一并移除工作树 | [执行命令](https://github.com/hebin123456/ForkPlus/blob/c702b9e/src/ForkPlus/Git/Commands/RemoveWorktreeGitCommand.cs#L10)带有强制参数。分别准备已修改、已暂存和未跟踪文件，普通移除都返回 128，强删都返回 0 并移除目录 | 两个入口都保留 Git 的检查，锁定或有上述改动时保留目录。**忽略文件仍可能被删除**，操作前会提示此风险，请单独备份 |
| 以 main 为基准检查合并状态 | [短引用](https://github.com/hebin123456/ForkPlus/blob/c702b9e/src/ForkPlus/Git/Commands/GetMergedBranchesGitCommand.cs#L16)与同名标签冲突，标签指向更新的提交。Git 打印警告但成功退出，客户端把仅在标签上可达的分支列入已合并 | 基准明确为本地分支时使用完整引用。原测试分支已从结果中排除 |
| 打开删除确认后外部更新分支，或另一个工作树检出分支 | 强制删除可能作用于新提交。批量操作中 Git 可能先删除部分分支，随后因另一分支被占用而失败 | 删除前重新核对选中分支的提交和工作树占用，关闭撤销功能时同样检查。仓库健康页按实际删除结果更新。外部 Git 仍可能在检查与执行之间更改仓库 |
| 统计当前提交 | [统计入口](https://github.com/hebin123456/ForkPlus/blob/c702b9e/src/ForkPlus/Git/Commands/GetCodeLineStatsGitCommand.cs#L159)在提交与 HEAD 相同时可能使用工作区 | 指定引用统一按 Git 归档扫描，工作区单独扫描。分支与标签同名时显示完整引用 |

统计对照使用真实 tokei 和两个版本的 ForkPlus 程序。提交中只有一行 C#，随后在同一文件追加一行，另建一份未跟踪的单行文件。

| 选择范围 | 6.5.2 代码行 / 文件 | 6.5.3 代码行 / 文件 |
| --- | --- | --- |
| 工作区 | 3 / 2 | 3 / 2 |
| HEAD、main、完整提交 ID、轻量标签，逐项执行 | 各 3 / 2 | 各 1 / 1 |
| 附注标签 | 1 / 1 | 1 / 1 |

指定引用时会占用临时空间，统计范围遵循 git archive 的导出规则，包括 export-ignore。大仓库后续应单独测量归档、解压、扫描三个阶段。

## 性能与剩余风险

合成仓库包含 5 万条线性空提交、200 名作者和 2 万个已打包标签。以下 Git 命令均预热一次后取 9 次中位数，含进程启动和读取输出。数据不代表整个窗口的耗时。

| 测量 | 结果 | 后续处理 |
| --- | --- | --- |
| 列出 20,001 个引用 | `%(refname:short)` 用时 203.77 ms，`%(refname)` 用时 12.01 ms。单引用短名 1.62 ms | 6.5.3 已改用完整引用，在后台生成显示名并区分重名。约 17 倍的差距只适用于这组 Git 命令 |
| 读取时间戳和作者 | git log 输出 1,022,500 字节，中位数 534.99 ms。单独测 6.5.2 的托管聚合，热运行约 16.48 ms，分配约 7.36 MiB | [日期切换](https://github.com/hebin123456/ForkPlus/blob/c702b9e/src/ForkPlus/UI/UserControls/StatisticsUserControl.axaml.cs#L531)可复用窗口内的作者与日期索引。按仓库、HEAD、时区区分，刷新或提交变化后失效。保留作者日期语义 |
| 批量删除预览 | 模拟[当前调用序列](https://github.com/hebin123456/ForkPlus/blob/c702b9e/src/ForkPlus/UI/Dialogs/RemoveLocalBranchWindow.axaml.cs#L158)，选 1、10、50 个未合并分支分别启动 4、31、151 个进程，耗时 13.29、97.84、531.73 ms。此项取 7 次中位数 | 在后台合并检查，支持取消。展开分支时再读取提交明细。风险统计完成前禁用确认 |

**以下两个边界场景已在 6.6.0 修复。**

1. 两个待删分支指向同一个未合并提交，其余引用均不可达。逐支计算时各自独有提交数为 0，合并选集后为 1。应同时计算整组选中引用相对保留引用的独有提交，提供保留分支入口。此实验检查的是计数口径，现有未推送警告仍有作用。
2. [Git MM 前后快照](https://github.com/hebin123456/ForkPlus/blob/c702b9e/src/ForkPlus/Git/Commands/GitMmSyncReview.cs#L22)只把提交移动、仓库新增或移除计为变化。相同提交上的分支切换、原先有改动但后来变干净，都可能被筛选隐藏。分开显示分支、提交、改动数和冲突数的前后值。没有文件级证据时只陈述观察到的状态，不能据此断言文件丢失。

## 值得借鉴的功能

| 建议顺序 | 同类工具 | ForkPlus 可以怎么做 | 验收重点 |
| --- | --- | --- | --- |
| 6.6.0 首选 | [GitKraken Desktop 工作树](https://help.gitkraken.com/gitkraken-desktop/worktrees/)在图里展示其他工作树的未提交改动，[GitLens](https://help.gitkraken.com/gitlens/gl-worktrees/)支持按工作树限定范围 | 在关联 HEAD 所在行显示改动数，点击打开工作树或查看同一提交上的多个路径。复用工作区扫描，限制并发并按路径去重 | 滚动时不对每个提交调用 status，不改变轨道布局。同一提交的多个工作树均可打开，失效路径有明确提示 |
| 6.6.0 配套 | [Tower 工作树修复](https://www.git-tower.com/help/guides/worktrees/repair/mac)支持重新定位移动后的目录，GitKraken 提供锁定与解锁 | 从总览打开缺失工作树，选择新位置，预览 git worktree repair，确认后执行。锁定操作保留原因 | 验证目标归属，取消不写入，无效路径不自动清理 |
| 评估后再做 | [GitKraken 工作区](https://help.gitkraken.com/gitkraken-desktop/workspaces/)支持多仓库获取和拉取 | 在现有批量获取与重试之上，增加显式选择的仅快进拉取，先列出将执行和跳过的仓库 | 跳过脏目录、分叉、冲突、无上游和分离 HEAD，单仓失败可重试，不隐式触发 Git MM 同步 |
| 后续版本 | [Tower 堆叠分支](https://www.git-tower.com/help/guides/workflows/stacked-branches/mac)管理父分支和重排，[GitButler](https://docs.gitbutler.com/features/branch-management/stacked-branches)组织连续 PR | 先支持只读依赖关系、手动确认父分支和 [range-diff](https://git-scm.com/docs/git-range-diff) 对比变基前后的补丁 | 不自动改写历史。用户可区分重排、删除和内容变化 |

[GitHub Desktop 的储藏切换](https://docs.github.com/en/desktop/making-changes-in-a-branch/stashing-changes-in-github-desktop)与 [Fork 的交互式变基、按行暂存和图片对比](https://git-fork.com/)已有相应入口。建议在现有流程上优化提示和发现方式，暂缓新增重复入口。
