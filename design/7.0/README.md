# ForkPlus 7.0 界面设计

7.0 保留紧凑的桌面工作区。用户可以在同一屏看清仓库、分支和本次操作的影响范围。颜色用于突出选中项、同步状态、冲突和风险。普通操作以文字和单色图标为主，避免和轨道图的分支色竞争。

[实施路线图](roadmap.md) · [126 个窗口的适配清单](windows.md) · [图标使用规范](icons/README.md) · [验收记录](validation.md) · [GitHub 里程碑](https://github.com/hebin123456/ForkPlus/milestone/1)

## 在客户端里试用

从 [Actions 的 build 记录](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml?query=branch%3Afeature%2F7.0-ui) 选择 `feature/7.0-ui` 的手动构建，在 Artifacts 下载对应平台。预览版在「关于」标明版本，正式发布仍走标签流程。

### Git 操作

获取、拉取、推送、贮藏与 Git MM 共用紧凑表单。先确认本次操作的仓库和范围，再看命令预览。选择强制推送会显示风险提示，复制命令时会隐藏凭据信息。

| 获取 | 拉取 | 强制推送 |
| --- | --- | --- |
| ![获取](screens/operations/fetch-light.png) | ![拉取](screens/operations/pull-dark.png) | ![强制推送](screens/operations/push-force-light.png) |

| Git MM 开发 | 同步 | 上传 |
| --- | --- | --- |
| ![开发](screens/operations/mm-start-dark.png) | ![同步](screens/operations/mm-sync-light.png) | ![窄窗口上传](screens/operations/mm-upload-narrow-light.png) |

[按文件贮藏](screens/operations/stash-part-narrow-dark.png) · [创建工作树](screens/operations/worktree-dark.png)

### 状态和输入

活动管理器按窗口中线定位。快速启动、获取、拉取、推送、贮藏和分支在左侧，撤销、重做、Reflog 和常用工具在右侧。两组按钮根据当前语言的文字宽度决定何时收起标题。宽度不足时，活动管理器单独占一行。如果放大后连两组图标也放不下，两组按钮各占一行。切换标签方向、打开左侧导航栏或悬停显示分支筛选时，状态文字仍在中间。

[![本地变更和提交编辑器](screens/workspace/commit.png)](screens/workspace/commit.png)

[右侧标签和深色主题](screens/workspace/tabs-right.png) · [窄窗口提交编辑器](screens/workspace/commit-narrow.png) · [Git MM 活动列表](screens/workspace/activities-1400.png) · [开启左侧导航栏](screens/workspace/atlas-opt-in.png) · [窄窗口放大 150%](screens/workspace/toolbar-zoomed.png)

Git MM 工作区在活动管理器旁提供命令历史。两个入口均为 28 × 28，分隔线留在按钮之间，进度和取消操作单独布置。选中历史命令后先预览，再确认执行。

| 活动管理器 | 命令历史 |
| --- | --- |
| ![窄窗口活动管理器](screens/workspace/activities-760.png) | ![窄窗口命令历史](screens/workspace/history-menu-760.png) |

单行控件对齐内容区中线。切换[占位状态](screens/workspace/fields-empty.png)与[输入状态](screens/workspace/fields-filled.png)时，文字起点和基线都保持稳定。多行编辑区从顶部开始。

### 提交历史

同一个 Atlas 示例仓库有两条并行分支、一次合并、两个标签和三位作者。下面是两次预览版在 1440 × 900 窗口中的实际截图。

| preview.4 | preview.12 |
| --- | --- |
| [![原有上下布局](https://raw.githubusercontent.com/hebin123456/ForkPlus/540f52f026bebe8dfeebfa43941922afcef64b82/design/7.0/screens/workspace/atlas-history-light.png)](https://github.com/hebin123456/ForkPlus/blob/540f52f/design/7.0/screens/workspace/atlas-history-light.png) | [![自适应提交历史](screens/workspace/atlas-history-light.png)](screens/workspace/atlas-history-light.png) |
| [![原有本地变更](https://raw.githubusercontent.com/hebin123456/ForkPlus/540f52f026bebe8dfeebfa43941922afcef64b82/design/7.0/screens/workspace/atlas-changes-light.png)](https://github.com/hebin123456/ForkPlus/blob/540f52f/design/7.0/screens/workspace/atlas-changes-light.png) | [![自适应本地变更](screens/workspace/atlas-changes-light.png)](screens/workspace/atlas-changes-light.png) |

- 历史与详情的可用区域达到 980 × 410 时并排展示。查看摘要时突出历史，打开文件时扩大差异视图。拖动分隔条可以固定详情宽度，双击恢复。窗口变窄会保留选择和当前滚动位置。
- 升级时会保留旧版的右侧详情布局。旧版上下布局采用「跟随窗口宽度」，仍可在「外观」中选择固定方向。
- 在包含 12 个及以上文件的提交中，可以按新旧路径搜索所有文件。列表至多显示前 100 个匹配项。按 Esc 清空筛选，切换提交时自动清空。

[深色提交历史](screens/workspace/atlas-history-dark.png) · [深色差异](screens/workspace/atlas-review-dark.png) · [浅色差异](screens/workspace/atlas-review-light.png) · [窄窗差异](screens/workspace/atlas-review-stacked-light.png) · [760 像素宽窗口](screens/workspace/atlas-small.png) · [上下排列](screens/workspace/atlas-stacked.png) · [从 150 个变更中查找文件](screens/workspace/atlas-file-filter.png)

### 本地变更

文件、消息和提交按钮在宽窗口中上下排列，右侧用整列显示差异。工作区小于 930 × 570 时，消息框移到差异下方，给暂存区留出高度。两种布局分别记忆文件列宽。任务分组只过滤未暂存项，已暂存区始终反映实际索引。

![深色本地变更](screens/workspace/atlas-changes-dark.png)

[浅色本地变更](screens/workspace/atlas-changes-light.png) · [切换分支与布局](screens/workspace/history.png)

### 工作区操作

| 快速启动 | 工作区设置 |
| --- | --- |
| ![快速启动](screens/workspace/quick-launch.png) | ![工作区设置](screens/workspace/workspace-settings.png) |

在快速启动中输入「推」就能查到推送命令。用 ↑ ↓ 选择，Enter 执行或进入参数输入。编辑参数时，退格键先删除文字，输入为空后再退回命令列表。

在分支、提交历史、修订文件树、变更文件、仓库管理器和工作区设置中，可以右击列表项、按菜单键或用 Shift+F10 打开菜单。键盘打开的菜单贴近当前行。用方向键选择命令，Enter 执行，Esc 退出。右击已选中的文件可对整组选中项执行操作。

[分支下拉菜单](screens/workspace/branch-menu.png) · [分支右键菜单](screens/workspace/row-branch.png) · [提交右键菜单](screens/workspace/row-history.png) · [变更文件右键菜单](screens/workspace/changed-file-menu.png) · [未提交行的历史提示](screens/workspace/uncommitted-lines.png)

[紧凑菜单向右展开](screens/workspace/atlas-menu-open.png) · [5,040 条提交中的可见行](screens/workspace/atlas-density.png)

- 左上角保留原应用图标和名称。点展开按钮显示菜单，再点一次收起。窄窗口使用下拉菜单。键盘直接打开，Windows 关闭系统动画时跳过动画。
- 「获取、拉取、推送」与「撤销、重做、Reflog」各自成组。文字和图标紧凑横排，窗口变窄时分组收起文字。右侧 AI 入口和相邻工具保持相同显示方式。
- 打开仓库后，在「外观 → 提交列表布局」中选择「详情在下方」「详情在右侧」或「跟随窗口宽度」。提交、变更、文件树一起移动。窄详情栏内的文件列表和代码差异也会[上下排列](screens/workspace/atlas-review-stacked-dark.png)。

- [可选导航栏](screens/workspace/atlas-opt-in.png)默认收起。可以从「外观」开启。宽度不足 930 时自动隐藏，隐藏后整列宽度为零。
- 在「外观」切换紧凑菜单栏。Windows 和 Linux 默认收起，macOS 默认展开。F10 或 Alt+M 打开紧凑菜单，Alt+F、V、R、W、H 可分别打开可用的五组命令。
- 顶部工具栏按本地化后的文字宽度分组显示。窗口变窄时先收起次要文字，菜单、快捷键和悬停说明保持可用。
- 当前分支、浏览中的提交和定位 HEAD 的操作放在同一行。折叠侧栏后，搜索和定位分支会自动展开侧栏。拖动分隔条设置的宽度会保留。
- [本地变更](screens/workspace/commit.png) 显示文件总数和暂存状态。可直接对照[较窄的窗口](screens/workspace/commit-narrow.png)。
- [快速启动](screens/workspace/quick-launch.png) 支持 Ctrl+P、方向键选择、回车确认和 Esc 关闭。搜索结果为空时不会执行之前选中的命令。

### AI 工作区

以下截图使用同一组示例文件和本地模拟服务。文字、控件和差异视图都来自桌面客户端。点击图片可以查看原尺寸。

| 场景 | preview.5 | preview.6 |
| --- | --- | --- |
| 代码检视 | [![原检视](screens/ai/before-review.png)](screens/ai/before-review.png) | [![完整报告与差异](screens/ai/review.png)](screens/ai/review.png) |
| 辅助开发 | [![原多轮对话](screens/ai/before-development.png)](screens/ai/before-development.png) | [![新多轮对话](screens/ai/development.png)](screens/ai/development.png) |
| 提交编排 | [![原三栏编排](screens/ai/before-commits.png)](screens/ai/before-commits.png) | [![成组提交与消息](screens/ai/commits.png)](screens/ai/commits.png) |

- [检视](screens/ai/ai-review-dark.png)默认打开全部结果。切到当前文件可以查看对应的意见和替换建议。先预览，再确认应用。仅切换文件或切换报告范围不会重新请求模型。
- [解释提交](screens/ai/ai-explain.png)与生成 PR 描述共用阅读区。模型、进度和结果复制始终位于顶部。
- [辅助开发](screens/ai/ai-conversation-dark.png)沿用直接编辑工作树的默认行为。希望只读取和讨论代码时，取消勾选「允许直接修改文件」。[起始示例](screens/ai/ai-starters.png)会切换为只读提问并填入草稿，按发送后才开始请求。只读请求仍可将读取到的仓库文件内容发给已配置的 AI 服务。
- 编排窗口中的主按钮会在当前分支创建本地提交。请先核对分组、文件和提交消息。未分配或未暂存的文件会单独提示。

在 720 × 480 的窗口中查看[检视](screens/ai/ai-review-small.png)、[对话](screens/ai/ai-conversation-small.png)与[提交编排](screens/ai/ai-commits-small.png)。

### 模型连接、分组与冲突预览

| 连接测试 | 暂存前核对 |
| --- | --- |
| [![模型与测试](screens/ai/ai-settings-test.png)](screens/ai/ai-settings-test.png) | [![冲突合并前后的差异](screens/ai/ai-conflict-preview.png)](screens/ai/ai-conflict-preview.png) |

- [深色连接页](screens/ai/ai-settings-dark.png)支持手填模型。更换服务地址后，客户端不会自动将已保存的密钥发给新服务。请核对地址，再重新输入密钥或点「测试连接」。
- [任务分组](screens/ai/ai-tasks.png)支持 Ctrl+F 或 ⌘F 聚焦搜索，Esc 先清空查询。查看[没有匹配项时的小窗口](screens/ai/ai-tasks-small.png)和[分组中的停止操作](screens/ai/ai-grouping.png)。
- 冲突解决会向所选服务发送磁盘上的整个冲突文件。先看差异，确认后才写入并暂存。切换文件或关闭窗口会取消请求。预览期间原文或冲突索引有变化时会放弃写入。

### 首次启动与新手引导

[欢迎窗口](../../docs/manual/screenshots/01-welcome/02-welcome-filled.png)把 Git 身份和项目目录放在同一页。默认值从后台读取，填写期间仍可编辑。只有点「完成」才会提交变更。

| 单仓库 | Git MM |
| --- | --- |
| ![选择示例仓库](../../docs/manual/screenshots/01-welcome/08-onboarding-tour-welcome.png) | ![勾选子仓并查看命令](../../docs/manual/screenshots/01-welcome/10-tour-mm-start.png) |
| 查看两条提交的文件差异，练习暂存与取消暂存 | 勾选子仓，预览 Start 命令，比较 Sync 和 Upload |

两条路线各四步。在同一步切换路线会保留选择。全部练习都在内存中进行。按左右方向键翻页，按 Esc 跳过，随时可在「帮助」中重看。[操作说明](../../docs/manual/ch-01-welcome.html)

### 文件历史与追溯

| [文件历史](screens/tools/file-history.png) | [追溯](screens/tools/blame.png) | [独立修订详情](screens/tools/revision-details.png) |
| --- | --- | --- |
| ![历史的时间线与差异](screens/tools/file-history.png) | ![追溯的版本选择框与行作者](screens/tools/blame.png) | ![单独打开提交](screens/tools/revision-details.png) |

文件路径、版本选择和时间线分层排列。追溯的版本选择框随窗口伸缩。使用重命名文件检查历史导航，切换版本后仍可定位原路径的行作者。

### 仓库管理器

在[顶部](screens/manager/new-tab-top.png)、[左侧](screens/manager/new-tab-left.png)或[右侧](screens/manager/new-tab-right.png)点击「＋」，都进入同一个仓库管理器。搜索框下的三个按钮可以打开、克隆或创建仓库。

| 最近打开与同名项目 | 按路径筛选 |
| --- | --- |
| ![同名仓库对应不同目录](../../docs/manual/screenshots/01-welcome/03-repomanager-with-repos.png) | ![定位 services 下的 atlas](../../docs/manual/screenshots/01-welcome/04-repomanager-selected.png) |

按 Ctrl+F 或 ⌘F 输入名称、别名或路径。上下键移动，回车打开，Esc 返回筛选前选中的项目。列表刷新和切回标签会保留搜索内容。[窄窗口和深色主题](screens/manager/manager-compact.png)下统计数字分成两行。

[项目暂时不可用](screens/manager/manager-offline.png)时先核对完整路径。可以接回磁盘后重试，也能只移除列表中的条目。[空列表](../../docs/manual/screenshots/01-welcome/05-repomanager-empty-fallback.png)提供打开、克隆和初始化入口。

### Git MM 工作区

宽窗口把「开始」「同步」「上传」、子仓标签、状态筛选和工作区工具排在一行。窗口缩窄时，标签移到下一行，可以用滚轮或右端的左右箭头切换。仓库名与「提交历史」标题对齐，保留操作图标和正文大小。

筛选数字按子仓计数。例如「领先 2」表示两个子仓领先各自的上游。冲突用红色提示，正在使用的条件用主题色高亮。点击同一条件可以取消筛选。「已隐藏」和「显示全部」出现在筛选组左边，方便重复点击原来的条件。点击「已展示」可以按名称或路径查找子仓。

| [浅色 · 子仓历史](screens/workspace/gitmm-light.png) | [深色 · 切换主题后](screens/workspace/gitmm-dark.png) |
| --- | --- |
| [![浅色 Git MM 工作区](screens/workspace/gitmm-light.png)](screens/workspace/gitmm-light.png) | [![深色 Git MM 工作区](screens/workspace/gitmm-dark.png)](screens/workspace/gitmm-dark.png) |
| [长名称 · 横向滚动](screens/workspace/gitmm-long.png) | [筛选 · 按需加载列表](screens/workspace/gitmm-picker.png) |
| [![长子仓名称与左右箭头](screens/workspace/gitmm-long.png)](screens/workspace/gitmm-long.png) | [![选择要展示的仓库](screens/workspace/gitmm-picker.png)](screens/workspace/gitmm-picker.png) |

普通子仓显示别名或相对路径，主仓和子模块保留标记。标签选中时有底色、加粗文字和下划线。主标签栏放在左侧或右侧时，子仓标签仍横排。[使用方法](../../docs/manual/ch-18-gitmm.html#workspace)

### Git MM 手册与同步报告

| 窄窗口的离线手册 | 保留中文界面，切换为英文手册 |
| --- | --- |
| ![两行语言栏](../../docs/manual/screenshots/18-gitmm/reference.png) | ![深色英文手册](screens/manager/gitmm-manual.png) |

八份 Markdown 在 GitHub 上沿用原链接。客户端直接读取安装目录中的手册，原生浏览器和备用渲染器共用窗口顶部的语言栏。

| 按时间选择同步记录 | 对比选中子仓的两个版本 |
| --- | --- |
| [![命令相同的三次同步分别显示时间、变化数和结果](screens/manager/sync-history-picker.png)](screens/manager/sync-history-picker.png) | [![展开一个子仓的提交和文件变化](../../docs/manual/screenshots/current/report.png)](../../docs/manual/screenshots/current/report.png) |

「同步记录」显示当前工作区最近 20 次由客户端发起的同步，按完成时间倒序排列。选中后，左侧默认列出有变化的子仓，右侧用当时的两个提交号加载详情。点击文件名可以[直接查看该文件的逐行差异](../../docs/manual/screenshots/18-gitmm/sync-diff.png)。[窄窗口](screens/manager/sync-report-compact.png)保留筛选和比较操作。

历史记录仅供查阅。在本次会话最新的报告中，「仅同步此仓库…」仍会打开新的单仓预检，清除强制同步等高风险选项。[使用方法](../../docs/manual/ch-18-gitmm.html#report)

### 仓库工具

[Reflog 时间线](screens/tools/reflog-wide.png)可以查找操作、刷新记录和[预览恢复](screens/tools/reflog-preview.png)。窗口变窄时预览移到[当前记录下方](screens/tools/reflog-small.png)。确认前可以用 Esc 退出预览。

### 消息与单仓设置

[消息与确认弹窗](message-dialogs.md)按操作后果显示按钮，长列表与错误输出可单独滚动和复制。[单仓设置](validation.md#preview24--单仓设置)在同一窗口内切换通用、提交、问题跟踪和自定义命令。

| 更新远端前确认 | 自定义命令 | 单仓设置 |
| --- | --- | --- |
| [![撤销确认](screens/dialogs/force-light.png)](screens/dialogs/force-light.png) | [![自定义命令](screens/dialogs/custom-light.png)](screens/dialogs/custom-light.png) | [![单仓通用设置](screens/settings/general-light.png)](screens/settings/general-light.png) |

### 多语言与缩放

| 日语，浅色，150% | 德语，深色，125% |
| --- | --- |
| [![八种手册语言在最小窗口中换行](screens/dpi/dpi-manual.png)](screens/dpi/dpi-manual.png) | [![德语同步报告保留搜索与操作按钮](screens/dpi/dpi-report.png)](screens/dpi/dpi-report.png) |

两个窗口都使用自定义青色强调色。切换显示比例后，语言栏保留选中项，搜索框保留输入和焦点。点击图片可查看原始分辨率。[测试方法](validation.md#8--多语言与缩放)

## 图标

主工具栏、侧栏、Git MM、活动管理器和命令历史使用原版图标。[图标与按钮规范](icons/README.md)列出了每个入口的资源和尺寸。

## v7.0.0 里程碑

开发分支为 `feature/7.0-ui`，对照版本为 `v6.6.4`。每个阶段都要检查深浅色、已有个性化设置、键盘操作与缩放。跨平台验收单独记录。

| 阶段 | 交付范围 | 关键验收 |
| --- | --- | --- |
| 1 · 工具栏 | 设计目录、14 个主工具栏与 3 个 Git MM 图标 | 沿用原图标，切换深浅主题时资源同步更新。多仓操作配合文字和提示区分。 |
| 2 · 偏好设置 | 分类与搜索、统一页面背景与表单，先迁移通用、外观、凭据和插件 | 搜索后切回原页仍保留编辑和滚动位置。记录首次打开及切页耗时。 |
| 3 · 操作弹窗 | Git MM 同步与上传、拉取与推送，再迁移贮藏、分支和工作树 | 预览脱敏，风险提示始终可见。验证默认值、取消、冲突与失败重试。 |
| 4 · 仓库工作区 | 导航、历史轨道、差异、暂存和提交 | 切仓保留草稿与选择。使用同一大仓库对比滚动性能，检查工作树下的滚动条拖动。 |
| 5 · 辅助窗口与发布验收 | Reflog、统计、健康、AI、插件、引导和手册 | 三个桌面系统、八种语言、高 DPI 与性能回归。Windows 增测原生贴靠、标题栏和任务栏。 |
| 6 · AI 工作区 | 模型测试、解释、检视、对话和成组提交 | 统一任务状态，能停止和重试，明确改动与写入范围。 |
| 7 · 高频操作减负 | 从打开仓库到读差异、提交和同步 | 窄窗口与长路径下仍能定位当前操作，保留选择、草稿和焦点。 |
| 8 · 视觉精修 | 多主题、多语言和缩放对照 | 对齐与对比度检查，关键路径截图，补齐桌面验证记录。 |

[精修范围与验收场景](roadmap.md#精修阶段)

## 早期布局草案

以下为布局提案，实际效果以上方客户端截图为准。

| [历史与轨道](screens/History.png) | [差异与提交](screens/Commit.png) |
| --- | --- |
| [![历史与轨道](screens/History.png)](screens/History.png) | [![差异与提交](screens/Commit.png)](screens/Commit.png) |
| [偏好设置](screens/Preferences.png) | [Git MM 同步](screens/Sync.png) |
| [![偏好设置](screens/Preferences.png)](screens/Preferences.png) | [![Git MM 同步](screens/Sync.png)](screens/Sync.png) |
| [新手引导](screens/Guide.png) | [迁移思路](screens/Rollout.png) |
| [![新手引导](screens/Guide.png)](screens/Guide.png) | [![迁移思路](screens/Rollout.png)](screens/Rollout.png) |
