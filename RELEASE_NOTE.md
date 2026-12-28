# Release Notes

本文件记录 ForkPlus 各版本的变更。从 v1.3.0 开始，每次发布都会在此更新。

## v7.0.0-preview.6

### AI 检视、解释与辅助开发

- 统一任务标题、模型选择、进度、停止、重试和复制操作。代码检视默认显示完整报告，可切到当前文件。窄窗口自动把报告放在差异下方。应用修改建议前先检查差异。
- 辅助开发可关闭「允许直接修改文件」进行只读提问。每条请求保留发送时的权限。示例问题只填入草稿。每条回答可单独复制，向上翻阅时保留阅读位置。
- 提交编排把分组与本组文件放在一起，保留编辑区宽度，明确会创建的提交数。修复空输入按回车报错、组合键误发和备用渲染器吞掉行内代码前后空格的问题。

### 仓库工具

- Reflog 调整表头与时间线，支持 F5 刷新、Ctrl+F 查找。调整预览位置时保留选中行。
- 仓库统计、健康、内置图片和十六进制查看器改用自适应布局。

## v7.0.0-preview.5

### 历史与本地变更

- 宽窗口将历史和提交详情并排显示。打开变更或文件树时，自动为差异视图让出空间。窄窗口上下排列。可从「外观」固定方向，双击分隔条恢复自动宽度。
- 切换单行和双行历史时保留顶部提交。刷新工作树时保持滚动条位置。双行历史保留分支、工作树标记和作者。
- 提交摘要支持按文件路径筛选，包括重命名前的路径和前 100 个文件之外的结果。
- 在宽窗口中，暂存列表、提交消息和提交按钮集中在同一列，右侧差异使用全部高度。文件筛选常驻，支持 Ctrl+F 和 Esc。
- 修复快速筛选后误暂存其他文件、任务分组下快捷键可能取消全部暂存的问题。窗口失焦后释放按键状态，避免误触「全部暂存」和「提交并推送」。
- 同步 v6.6.5 的 Windows 控制台修复。使用内置 Git 时，优先启动完整 Git Bash，只有精简 Git 时使用系统终端。

## v7.0.0-preview.4

### 主窗口和菜单

- 恢复原版工具栏、侧栏、Git MM 和活动入口图标。活动管理器、命令历史按钮保持等高居中。
- 左侧导航改为按需开启，关闭时释放全部宽度。前三版预览用户如需保留导航，可在「外观」重新开启。
- Windows 和 Linux 的五组主菜单默认收进「菜单」，macOS 默认展开。通过「外观 → 紧凑菜单栏」切换。支持 F10、Alt+M 及各组菜单的快捷键。

## v7.0.0-preview.3

### 活动管理和输入体验

- 活动管理器和 Git MM 命令历史并排显示，按钮等高。窄窗口也可以查看任务结果，选中命令仍需确认后执行。
- 单行输入框、搜索框、密码框、下拉框及占位文字垂直居中。多行输入保留顶部起笔。
- 调整差异编辑器前景和背景的对比度，修复深色模式复选框勾选与半选标记不清晰的问题。
- 图片滑动和叠加对比按实际可用高度布局，修复窄窗口下图片过度缩小、分割线不可拖动的问题。

## v7.0.0-preview.2

### 提交历史与本地变更

- 点击当前分支切换分支，点击放大镜查找提交。浏览旧提交时可以随时定位 HEAD。
- 轨道线与分支标签使用相同的配色。提交标题、作者和改动文件放在前面，右侧可复制完整 SHA、查看引用、跳转父提交。窄窗口会自动上下排列。
- 顶部显示工作区状态。已暂存和未暂存列表分别计数，和侧栏一起跟随字号缩放。切换语言保留文件数、分支名和提交内容。
- 区分打开仓库和快速启动图标，统一文件列表和提交历史的选中态，调整深色主题下的滚动背景。

## v7.0.0-preview.1

### 界面预览

- 左侧导航可打开仓库管理、工作区总览、打开与克隆、使用引导和偏好设置。可在「外观」里关闭导航栏。
- 工具栏按窗口宽度和语言收起次要标签。按 Ctrl+P 搜索命令和仓库，方向键选择，回车执行。
- 通过分支栏区分当前检出与正在浏览的提交。「显示 HEAD」只定位提交，侧栏可以折叠。
- 统一常用 Git 和 Git MM 操作预览、偏好设置检索、仓库健康与统计、图片和十六进制对比视图。

这是 7.0 特性分支的测试构建。后续界面仍在调整。

## v6.6.5

### Windows 控制台

- 修复使用内置 Git 时，打开控制台偶尔只出现 `sh-5.3$` 提示符的问题。默认控制台优先使用当前 Git 或系统安装的完整 Git Bash，并在仓库目录启动。
- 只有内置 Git 时，优先使用 Windows PowerShell，缺少 PowerShell 时使用命令提示符。新窗口可以直接运行所选的 Git，不修改系统环境变量。
- 保留用户自行选择的终端和启动参数。后台 Git 命令、脚本以及 macOS 和 Linux 的终端启动方式保持不变。

## v6.6.4

### Windows 窗口与弹窗

- Windows 10 和 11 主窗口改用系统原生贴靠。启用系统贴靠后，拖动标题栏到屏幕顶部可预览最大化。最大化边界由系统管理，避免切换焦点时窗口阴影压到任务栏。
- 修复 Windows 主窗口右上角出现两套窗口按钮的问题。已安装早期 v6.6.4 的用户请重新下载安装同版本更新包。
- 统一新建分支、新建工作树的表单、命令预览和按钮布局，保留原有图标。
- 自定义颜色按用途分组，增加实时差异预览，方便对照修改前后的代码配色。

### 偏好设置、语言与新手引导

- 通用页的滚动区域跟随偏好设置背景，切换主题时不再单独显示白底。
- 补齐侧栏搜索、拉取与推送、恢复快照、签名、插件管理和配置导入导出等翻译。切换语言时保留绑定内容，补上 Git MM 和 AI 归属的输入提示。
- 新手引导新增进度条，固定翻页按钮位置。更新目录扫描、工作区总览、稀疏检出、Reflog 恢复分支和自定义颜色的说明。

## v6.6.3

### Git MM 与常用 Git 操作弹窗

- 保留 ForkPlus 原图标，统一 Git MM、获取、拉取、推送、贮藏和 Git LFS 等操作窗口的标题、表单间距、命令预览和底部按钮。
- Git MM 高级选项采用双栏布局，强制操作提示放在折叠区外。长表单和命令预览可以分别滚动。

## v6.6.2

### 大仓库稀疏检出

- 从「仓库 → 稀疏检出」搜索并勾选目录，查看 Git 预计保留和隐藏的文件数、路径样例。搜索时保留已选目录。
- 预览确认后在当前工作树按目录应用锥形规则，支持恢复完整检出。使用内置 Git 2.56 或更高版本。
- 应用前复核仓库、分支、提交、当前规则和本地改动。发现可能被清理的忽略文件时停止并提示路径。暂不改写非锥形规则或含子模块的工作树。

## v6.6.1

### 合并冲突回顾、变基补丁对比与批量操作报告

- 双亲合并提交的修订详情新增「合并冲突回顾」，按需查看 Git 重新合并与实际提交之间的差异。
- 从 Reflog 选择变基前的提交，打开「补丁对比」。默认与当前 HEAD 对照，可调整两组范围，检查补丁重排、修改和未匹配项。
- 工作区总览新增可筛选的批量操作报告，保留最近一次获取或快进拉取的逐仓结果、跳过原因及快进前后的提交号。
- 修复同时删除本地和远端分支时远端符号引用导致独有提交少算的问题。修复批量拉取把本地领先误报为跳过的问题。
- Git MM 同步报告能识别数量未变的路径和暂存记录变化。修复外部目录对比在临时路径含空格时导出失败及非 Windows 系统的目录层级问题。

## v6.6.0

### 轨道图与工作树

- 在关联工作树的 HEAD 行显示未提交改动数。点击标记可直接打开对应目录，同一提交关联多个工作树时可以选择路径。扫描在后台按路径去重，滚动不触发扫描。
- 在工作区总览切到「工作树」，可以锁定、填写锁定原因或解锁。移动工作树目录后，选择新位置，核对原登记和命令再修复。

### 多仓库更新与 Git MM

- 工作区总览新增「仅快进拉取」。先列出所选仓库和跳过原因，确认后只更新能快进的干净分支。遇到分叉、本地改动、冲突、分离 HEAD 或无上游时跳过。不会自动变基、创建合并提交或执行 Git MM 同步。
- 修复 Git MM 同步报告遗漏同一提交上分支切换、本地改动清空等变化的问题。可按同步前后的分支筛选，对照两个时间点的提交、暂存、未暂存、未跟踪和冲突数量。

### 分支删除预览

- 修复同时删除多个分支时，逐支统计遗漏共享提交的问题。勾选同时删除远端分支会重新计算。
- 打开批量预览时在后台合并查询，完成前禁用删除，展开后再读取提交明细。关闭窗口会取消查询。

## v6.5.3

### 偏好设置

- 凭据页分开显示新增表单与已保存的账号，窄窗口自动换行。密码框只提示是否已保存，支持逐项修改或恢复询问。
- 插件页集中显示版本、兼容要求、启用状态和优先级。搜索时复用已加载的插件列表，显示匹配数量，批量卸载只处理当前勾选项。

### 工作树和分支

- 删除工作树及随分支移除关联工作树时取消强制删除。请先提交或贮藏改动，并单独备份需要保留的忽略文件，Git 仍可能删除这些文件。
- 修复同名标签干扰仓库健康中已合并分支判断的问题。删除前复核分支位置和工作树占用，状态变化时提示重新检查选择。

### 代码行数统计

- 仅工作区模式扫描当前文件。指定 HEAD、分支、标签或提交时统计对应的 Git 归档，避免计入未提交改动。
- 在后台读取分支与标签列表，同名项显示完整引用，减少大量标签时的等待。

## v6.5.2

### 仓库健康与统计

- 仓库健康按分支和存储占用分区，窄窗口自动改为单列。标明 90 天未更新的分支数量，禁止勾选当前分支和其他工作树已检出的分支。
- 减少重复的目录扫描，关联工作树按共享 Git 目录统计。最大文件列表显示对象短 ID，便于区分同一路径的多个历史版本。
- 仓库统计分为提交、代码行数、AI 作者归属三页，首次切换时再计算。修复深色主题图表、单次提交不出图、日期范围遗漏和历史提交误统计工作区的问题。

### AI 作者归属

- 修复删除行被误记为新代码、同一工具分段生成的行数少计，以及旧版记录、单行标注和部分文件归属遗漏的问题。
- 统计图标出人工、AI 和未知行数。全部新增行都缺少归属记录时明确提示，避免误读为 AI 占比为零。区分功能未启用与找不到 git-ai，并在刷新失败时清除旧结果。

### 文件历史与追溯

- 修复快速切换提交时旧结果覆盖当前内容、清空历史选择时访问空列表，以及文件仅改名后追溯丢失原作者的问题。
- 移除追溯列表末尾多出的 dummy 占位记录，同一提交的连续行只显示一次提交信息。
- 时间线按全部提交的作者日期确定范围，支持单次提交和变基后日期乱序的历史。
- 修复基准测试失败后无法重试和系统延迟颜色阈值单位错误的问题。

## v6.5.1

### 提交消息正则

- 改用随客户端提供的 Go 标准库校验提交消息，无需另装 Go。修复命名捕获、字符类、中文、表情和换行匹配与 Go 不一致的问题。
- 全局和仓库设置会显示 Go 语法错误。提交框区分规则无效与消息不匹配，仍允许手动提交。
- 手动提交、AI 生成与 AI 拆分提交统一使用仓库优先、全局兜底的规则。勾选“无需提交消息”时跳过校验，AI 不再按无效规则反复生成。

## v6.5.0

### 撤销与重做

- 修复一次撤销多步后，重做菜单里的操作名称与实际恢复状态错位的问题。悬停菜单项可核对目标分支、提交和时间。
- 恢复前重新检查当前仓库、分支、HEAD 和操作历史。如果在终端提交或切换了分支，ForkPlus 会停止过期的恢复请求。等待确认时释放仓库操作队列。

### Reflog 轨道与恢复工具

- 默认显示可关闭的 HEAD 移动轨道，弯道表示检出切换。时间线显示操作发生时间，修复重复访问同一提交时操作名标错的问题。
- 支持按操作、提交说明、SHA 或 HEAD@{n} 搜索已加载的记录，也可只看 ForkPlus 记录的操作。每次加载 200 条，翻页时检查历史是否发生变化。
- 选中记录后可复制 SHA、预览与当前 HEAD 的提交和文件差异，或从该提交创建恢复分支。新建分支不会切换当前分支或改动工作区文件。
- 跳转前核对目标和工作区状态。若有未提交的修改、未跟踪的文件或进行中的合并、变基等操作，跳转会停止。跳转仅影响本地，成功后自动刷新历史。

## v6.4.5

### 仓库标签和背景图片

- 顶部标签按仓库名调整宽度。标签较多时，可以使用滚轮或右侧箭头浏览。切换仓库会自动显示当前标签，选中或悬停时显示关闭按钮。
- 在「外观 → 背景图片」选择 PNG、JPEG 或 WebP 图片，预览并调节不透明度。ForkPlus 会在本地保存副本，移除背景不会影响原图。

### 主题与可读性

- 根据底色调整标签、菜单、链接、辅助文字和行号的显示颜色，保留自定义配色的原始色值。切换主题时减少重复加载和界面刷新。
- 修复自动化测试在轨道图逐步加载时过早查找目标提交的问题。

## v6.4.4

### Windows 安装与更新

- Scoop 清单支持检测 GitHub 最新正式版，分别读取 x64 和 ARM64 安装包的 SHA-256。安装后退出 ForkPlus，运行 `scoop update forkplus` 即可升级。
- 通过 Scoop 安装时，ForkPlus 不再尝试自行覆盖安装目录。帮助菜单中的更新入口会显示 Scoop 升级命令，避免重置版本时破坏包管理信息。
- 使用内置更新器时，在退出主程序前检查更新包的启动文件和运行配置。自动清理会保留替换失败后未恢复的备份。

### 改动分组

- 打开分组窗口时直接复制任务和草稿，省去路径排序和 JSON 转换。一次扫描即可识别暂存和未暂存状态，部分暂存的文件仍只显示一行。

## v6.4.3

### 构建和安装

- macOS ARM64 和 Intel 版现在都在 Ubuntu 上交叉编译。发布前按目标架构检查主程序、辅助程序、运行时、原生库和内置 Git。Apple 芯片上的代码行数统计工具 tokei 仍需 Rosetta 2。
- 修复同一工作目录连续构建不同架构时，内置图片和 Hex 对比插件可能沿用上一次架构的问题。发布检查同时覆盖插件和共享组件。
- 修复 Linux、macOS 正式版 ZIP 在打包过程中丢失执行权限的问题。自动更新解压时也会为 AskPass、交互式变基助手和 tokei 恢复执行权限。
- Windows 支持使用 [Scoop](https://scoop.sh/) 直接安装。运行 `scoop install https://github.com/hebin123456/ForkPlus/releases/latest/download/forkplus.json`。清单随正式版发布，分别校验 x64 和 ARM64 的安装包。

### 改动分组和自动更新

- 批量选择文件后打开改动分组、移动到任务或搜索时，按区间更新选中状态，减少万文件场景的等待。
- 修复下载响应中断后长时间无进度的问题。下载失败或取消时清理临时文件，保留原有下载。重试用尽后立即报告错误。

## v6.4.2

### Git MM 与改动分组

- 扫描大工作区时逐个读取目录项，减少内存分配，避免循环链接导致的重复扫描。切换仓库预览会取消旧扫描。大型工作区的子仓状态分批显示，不必等最慢的仓库返回。
- 改动分组搜索复用文件列表，继续输入时只筛选已有结果。修复连续改名或多个文件指向同一路径时，分组归属可能随 Git 输出顺序改变的问题。

### 删除本地仓库

- 在“偏好设置 → 通用 → 危险操作”中开启“在标签页右键菜单中显示‘删除仓库’”。默认关闭。操作前会显示完整路径，须输入目录名确认。
- 单仓标签移动当前本地目录。Git MM 标签及其内部子仓标签移动整个工作区，包括目录内所有子仓和未提交文件。远端不受影响。
- 操作前停止后台读取并等待相关 Git 进程退出。目录仍被占用导致系统拒绝移动或回收站不可用时提示失败，保留标签和仓库记录，不会改为永久删除。

## v6.4.1

### 提交备注与菜单

- 编辑提交描述时，行首、行尾和连续空格会显示淡色圆点。普通单词间的单个空格保持原样。标记只在编辑时显示，不会复制到剪贴板或写入 Git 提交。
- 修复界面放大后下拉菜单、子菜单和右键菜单文字偏小的问题。菜单项和快捷键随字号调整，行高可随文字撑开。在“偏好设置 → 通用 → 界面字号 → 菜单”中可选择 11–18 号字。

### Intel Mac 构建

- Intel Mac 版改由 Ubuntu 交叉编译，减少 macOS 构建机排队。发布前检查主程序和辅助程序的目标架构、签名数据、运行时目标及原生依赖。Apple Silicon 版继续在 macOS 上构建。

## v6.4.0

### 从目录查找仓库

- 打开普通目录时，可以选择“扫描目录”来查找其中的 Git 仓库和关联工作树，也可以直接在当前目录初始化 Git 仓库。扫描在后台运行，支持取消。
- 遇到 Git MM 工作区时只列出工作区根目录，跳过它的子仓库。扫描完成后，可多选或全选要打开的仓库，每个仓库在独立的标签页中打开。
- 菜单、拖放和命令行打开目录共用同一套提示。恢复上次会话时不会触发扫描询问。

### 仓库管理与手册

- 修复自动重扫时忽略一个目录会误排除同名前缀目录的问题，补上对关联工作树的识别。减少打开失败后的重复 Git 探测和重扫时不必要的文件列表读取。
- [用户手册](https://hebin123456.github.io/ForkPlus/) 新增全文搜索、按主题浏览、页内导航和深色模式。可按 Ctrl+K（macOS 上为 ⌘K）查找操作。

## v6.3.0

### 提交图排序与刷新

- 修复分支和标签没有变化时，切换“按日期”与“拓扑排序”后，局部刷新可能继续显示旧顺序的问题。开关 reflog 后也会重新读取提交，设置和引用都未变化时继续复用缓存。
- 集成 [Biturbo v1.1.8](https://github.com/hebin123456/Biturbo/releases/tag/v1.1.8)。日期排序按提交者时间交错显示分支，并保持子提交在父提交之前。修复合并历史中时间倒置导致区间查询漏掉提交的问题。保留首次加载 HEAD 时的分页优化。

### 原生库打包

- 六个平台的应用、测试和发布流程共用固定版本的 Biturbo，按平台和架构分别缓存。构建和发布时校验 SHA-256，避免误用旧库或其他架构的文件。

## v6.2.0

### 按任务整理本地更改

- 在“本地更改”中打开“任务”，或右键选中的文件进入“改动分组”。每个文件只能归入一个任务。任务、文件路径和提交草稿保存在当前工作树，切换分支或提交后仍保留。可以手动移出已不在本次改动中的路径。
- 选择任务或“未分组”后，只筛选未暂存列表。已暂存的文件始终可见，提交仍包含暂存区中的所有文件。若有组外文件已暂存，界面会提示数量。提交信息为空时可用“用草稿”填入当前任务的草稿。
- 点击“AI 分组”可让已配置的 AI 服务建议任务和提交草稿。每次最多发送 100 个未分组文件的相对路径和改动类型，不发送文件内容。核对、调整后再保存，取消可放弃本次编辑。分组和保存都不会自动暂存或提交。
- 修复异步读取 Git 提交模板时，较晚返回的模板可能覆盖或清空新输入的提交信息和任务草稿的问题。

### 快速切换工作树

- 有关联工作树时，打开工具栏的“分支”下拉菜单，在“切换工作树”中查看分支、路径、锁定状态、改动和冲突。点击目标可切换到已打开的标签页或打开该工作树，不会在当前目录检出其他分支。
- 菜单打开时才读取状态，关闭后停止扫描。锁定的工作树仍可打开，裸仓库和可清理条目不可选。

## v6.1.0

### Git MM 同步预检与变化报告

- 同步前并行检查本地发现的仓库，包括已隐藏的子仓库和关联工作树。遇到本地修改、冲突、未完成的变基或无法读取的仓库时，可筛选、搜索并打开对应仓库。也可以在同步窗口勾选“同步预检”主动查看。清单中的其他项目可能未被本地扫描覆盖。
- 同步成功、失败或取消后，从工作区上方打开“同步报告”，查看本次操作前后各仓库的 HEAD、新发现和未再次发现的路径。选中变化项可查看变更文件及快进时的新增提交，或打开两端差异。报告只保留本次会话最近一次同步的观测结果，HEAD 未变不代表命令成功。
- 修复强制同步、强制检出、强制获取和删除含修改项目等选项被带入下一次操作的问题。忽略旧设置中的危险勾选，强制操作需逐次确认。历史同步命令会在当前工作区重新预检。“仅本地”和“仅网络”互斥。

### 合并预检

- 使用 Git 的现代 merge-tree 在后台检查两个提交并列出冲突路径，修复二进制文件、修改与删除、双向重命名、文件与目录同名等冲突可能误报可合并的问题。
- 合并前重新核对分支。Git 不支持现代预检或无法判断时给出明确提示。合并预检不预测 Git MM 变基的结果。

## v6.0.3

### Git MM 和凭据

- 修复 Git MM 加载清单、初始化和同步时，子 Git 可能调用系统凭据助手的问题。统一 ForkPlus.AskPass 的启动方式，在 ForkPlus 启动的进程中关闭 Git Credential Manager 的交互弹窗。
- HTTP(S) 凭据匹配保留显式端口，按指定用户名核对。Git MM 无主机提示的会话密码只用于同类提示，不再自动保存到其他主机。
- 清除失效凭据时核对 Git 返回的账号和密码，避免较晚返回的失败请求误删其他账号或已更新的密码。
- 取消用户名输入时停止认证，避免继续询问密码或提交空凭据。
- 修复关闭“不再询问”后再次保存可能恢复旧密码、编辑主机后删除了其他记录的问题。修改主机时需重新输入已保存的密码。

### 偏好设置

- 打开窗口时只加载常规页。其他页签首次选中时加载，切换时保留编辑内容。Git 版本、全局用户名和邮箱、默认提交签名改为异步读取。

## v6.0.2

### 撤销与文件恢复

- 修复丢弃未跟踪文件后无法撤销的问题。快照保留未被忽略的新文件、暂存区和工作区内容。恢复前需要贮藏当前改动时，会明确提示包含未跟踪文件。
- 修复删除本地分支后撤销未能找回分支的问题。可恢复分支名和原提交，遇到已重建的同名分支会停止，避免覆盖。此操作不恢复远端、工作树或分支设置。
- 修复恢复分离 HEAD 时可能误改当前分支、取消或失败后历史记录丢失、多步撤销后重做顺序不正确的问题。仅修改标签或远端的操作不再生成无效的工作区撤销记录。

### 分支、标签与补丁

- 提前提示不合法的分支名和标签名，保留 Git Flow 前缀规则。修复附注标签详情中创建者、邮箱和日期可能缺失的问题。
- 补丁预览与导出使用相同的提交范围，支持从根提交开始和反向选择。修复特殊标题丢失、单选合并提交误导出其他提交的问题。无法导出时保留已有文件。

## v6.0.1

### 轨道图与搜索

- 减少大仓库翻页时的内存分配，保留当前选中行的同时释放旧的提交历史。修复异常分页数据可能导致的加载问题。
- 修复侧栏搜索在翻页、筛选或刷新后漏标、错标提交的问题。切换搜索条件时，旧查询的结果不会再混入新列表。
- 加快连续跳转时的匹配序号计算，修复列表缩短后查找上一个匹配项可能越界的问题。

### 工作区与 Git MM

- 修复多个工作树使用相对远端地址或 Git 地址重写时，批量获取可能把失败显示为成功的问题。每个工作树按自身配置获取并显示结果。
- Git MM 复用工作区总览刚读取的同一工作树状态，减少重复扫描。批量获取或同步重扫后重新检查默认分支，避免显示过期的分支状态。

## v6.0.0

### 轨道图加载与恢复

- 大仓库翻页和拖动滚动条时按需创建提交行，跳回已浏览区域时复用轨道布局。修复首行标题可能不显示、追加提交后重试越界，以及切仓或搜索后旧请求覆盖新结果的问题。
- 读取提交标题失败时自动重试一次。若仍未成功，可在原位置手动重试。

### Git 2.56.1 图形操作

- 在提交面板右键选中的冲突文件，可预览并仅暂存已解决的冲突。残留冲突标记会中止整批操作，请手动核对二进制文件和删除操作。
- 在「仓库」菜单中预览可清理的已合并分支、查看工作树专属目录与共享目录。分支预览不会删除分支。
- 二分查找可选择手动结束、找到后返回起点或停在首个错误提交。自选旧版 Git 时保留原有操作。

### AI 归属

- 修复统计范围在合并历史中偏移、归属记录更新后仍显示旧结果的问题。Blame 中的 AI 查询失败后可以单独重试。
- 在「偏好设置 → Git」中开启 AI 归属并勾选报告检查点后，ForkPlus 会为 AI 开发和代码审查实际应用的改动记录 git-ai 检查点，不附带对话正文。升级后需手动开启检查点报告。

### 工作区与 Git MM

- 「窗口 → 工作区总览」改为可复用的标签页。旧会话中的仓库首次导入工作区成员，此后可单独加入或移出成员，关闭编辑标签仍保留成员。
- 批量获取前可核对目标，切换标签后继续执行，支持从活动管理器取消。共享 Git 目录的工作树按顺序获取，减少引用锁冲突。
- Git MM 和工作区总览复用并发状态查询，统一嵌套仓库计数，减少重复扫描。

## v5.10.0

### 工作区总览支持批量获取

- 打开「窗口 → 工作区总览」，勾选仓库后点击「获取所选」。可按名称、路径或分支筛选，再用表头复选框全选可见仓库。筛选隐藏的项目会取消勾选。
- 「刷新」仍只读本地状态。「获取所选」对选中的仓库执行 Fetch，遵循 Git 的远端配置，不合并代码、不清理失效引用，也不递归获取子模块。
- 每行显示获取结果，支持中途停止。选择失败行可以查看原因提示，「重试失败项」只处理当前可见的失败仓库。无远端的仓库单独标记。需要登录时，请在对应仓库单独获取并完成认证。
- 最多并行处理三个独立仓库。共享引用、远端配置一致的关联工作树只获取一次。操作结束后，更新相关工作树的本地状态和上游差异。

## v5.9.0

### 工作区总览

- 在「窗口 → 工作区总览」或快速启动中打开。可切换查看已打开的仓库、当前仓库的关联工作树和当前 Git MM 工作区的全部子仓库。工作树分组右键菜单和 Git MM 标题栏也提供入口。
- 优先列出冲突与不可用的仓库。点击顶部数字筛选有改动、有冲突、与上游不同步或不可用的仓库，也可按仓库名、路径、分支或提交号搜索。
- 每行显示分支、短提交号、工作区状态和上游差异。选中后可查看已暂存、未暂存、未跟踪与冲突文件数，或复制路径。双击或按回车打开仓库。Git MM 模式下直接切换到目标子仓，隐藏的子仓会重新显示。
- 检查按需运行，最多并行查询四个仓库。支持停止和刷新，不会自动获取远端更新。领先、落后数量以本地记录的上游引用为准。

## v5.8.1

### 界面字号

- 在「偏好设置 → 通用」中单独调整菜单、侧边栏和提交列表的字号，范围为 11–18。修改即时生效，可一键恢复默认值，不影响代码编辑器字号和整体缩放。
- 提交列表的单行、双行布局会随字号增加行高，轨道图同步调整。代码字号输入框失去焦点时显示实际生效的数值。

### Git 环境检查

- 在「偏好设置 → Git」点击「检查 Git 环境」，查看当前 Git 的来源、路径和版本，以及 Git LFS、git-mm、git-ai 的可用情况和版本。检查按需执行，支持复制报告。对外分享前请检查报告中的本机路径。
- 修复 git-mm、git-ai 返回超长版本号时可能导致偏好设置加载失败的问题。

## v5.8.0

### 内置 Git

- Windows、macOS、Linux 的 x64 和 ARM64 发布包均包含 Git 2.56.1。首次使用时离线校验解压，之后复用本地实例。
- 保留显式环境变量和自定义路径。可在偏好设置中选择 ForkPlus Git 或系统 Git。Git MM 和 Git AI 仍单独安装。

### AI 界面与交互

- 代码审查、提交拆分、提交解释、PR 描述和辅助开发共用任务栏。模型、任务状态、停止和重试位置统一，长标题可以悬停查看。
- 各窗口按当前选中的模型发起请求，遵守自动获取模型列表的偏好。停止后忽略旧回复，复制使用最终结果，减少长回复预览的重复分配。
- 贮藏命名、冲突解决、改动块标签和分组使用统一的 AI 按钮。生成贮藏信息时保留手动输入的草稿，标签和分组可以中途停止。
- 提交拆分按窗口宽度调整三栏比例，写入 Git 时锁定编辑。对话生成期间仍可排队发送，停止时清空等待队列。
- 辅助开发按需读取实际修改的文件，修复代码块内的 DELETE 被当成删除指令、旧按钮撤销新一轮修改，以及 Linux 和 macOS 下文件路径判断错误的问题。撤销前检查文件是否已被再次编辑。

### 修复与性能

- 修复中文提交备注中的空格不可见问题，保留行末换行处的光标和删除行为。
- 修复部分刷新漏掉预添加文件和工作区重命名、外部暂存后重复显示同一路径的问题。带方括号等字符的文件按原名查询、暂存和取消暂存。
- 局部刷新按路径合并两份有序列表，避免逐个文件扫描待刷新路径和打印整份文件列表。过期的异步结果不再覆盖较新的状态。
- 批量恢复到某次提交时只启动一次 Git。恢复、部分贮藏、停止跟踪和解决冲突按原始文件名操作，避免误改与通配符匹配的其他文件。
- 修复取消暂存复制文件时一并取消源文件暂存、忽略中文文件可能失败却显示成功的问题。
- Git MM 在缺少 origin/HEAD 时根据唯一的 main 或 master 推断默认分支，减少反复查询。分支名称区分大小写。
- 内置 Git 的主程序或必要辅助程序缺失时可从随包归档离线修复。保留旧目录以便找回文件。

## v5.7.5

### 修复

- 修复 Git MM 筛选后拖动标签会丢失隐藏子仓的问题，保留隐藏子仓的位置和已加载的内容。
- 修复“全部隐藏”重启后失效，以及“显示全部”仍可能隐藏新同步子仓的问题。
- 工作区上传链接保留大小写和末尾斜杠，兼容旧版 Windows 保存的反斜杠链接。
- 仓库管理器预览正确统计重命名和复制文件，避免把源路径重复计数。
- 为缺少 Consolas 的环境补充等宽字体选择，让差异视图和行号栏共用字体，减少中英文混排时左右行高不一致的问题。

### 性能与稳定性

- 复用 Git MM 子仓的规范化路径，减少筛选和状态汇总时的重复计算。
- 取消或替换延迟刷新时同步作废已排队的回调，避免快速切换文件、输入搜索词或关闭控件后触发过期刷新。

## v5.7.4

### 性能

- Git MM 刷新子仓时一次解析文件状态，没有暂存改动时跳过暂存行数查询。扫描工作区时减少重复文件检查，批量登记新仓库并恢复标签顺序。
- Git MM 活动日志保留最近 4000 行，写入时清理终端控制字符，内容不变时复用已有文本。
- 文件树全量重建时按父目录查找子目录，减少大目录的重复扫描。提交面板和 Git MM 共用暂存行数解析逻辑。

### 修复

- 修复 Git MM 把重命名或复制的源路径误计为额外改动或冲突的问题。同步结束后立即刷新子仓状态，运行命令时切换子仓也会更新内容。
- 修复并行刷新子仓时多个查询共用同一取消回调的问题。
- 修复旧的文件树后台任务可能覆盖最新文件列表的问题。
- 修复轨道图在页边界预取空页、重复预取尾页，以及旧加载任务干扰新请求的问题。

## v5.7.3

### 修复

- 修复窗口未最大化时，拖动轨道图滚动条靠右的一侧会误触窗口缩放的问题。
- 修复其他工作树切换分支、后台刷新提交列表时，视图可能跳回选中提交的问题。搜索和主动跳转仍会定位到目标提交。
- 修复大仓库刷新时将像素偏移误作行号的问题，确保重新加载的历史覆盖当前视口。

### 性能

- 仅工作树占用状态变化时，直接更新相关分支图标，保留已有提交行和选中项。
- 引用未变化时跳过分支和标签的重复构建与排序，并及时释放 Git 引用查询占用的原生内存。

## v5.7.2

> 「初始化 git mm 仓库」弹窗的「清单分组」从单选升级为多选：可勾选多个分组，最终以英文逗号无空格连接传给 git mm。

### 功能

- **清单分组多选**：初始化 git mm 仓库弹窗的「清单分组」下拉框改为多选。展开后每个分组带勾选框，可连续勾选多个（点击不会关闭下拉）；也可直接在输入框手动输入逗号分隔的组名。
- **逗号连接无空格**：勾选多个分组后，分组值与命令预览的 `-g` 参数都用英文逗号连接、中间不留空格（如 `-g default,team-a,team-c`），与 git mm 的 `-g` 多分组语法一致。
- **兼容默认与持久化**：未选任何分组时仍回退 `default`；切换清单分支/文件会保留仍有效的已选分组；偏好设置继续记忆上次的分组值。

## v5.7.1

> 偏好设置「通用」页底部新增「最新版本获取地址」与「禁用更新」开关：更新检查地址可自定义，禁用后地址框置灰、帮助菜单「检查更新」置灰。

### 功能

- **最新版本获取地址**：偏好设置 → 通用 → 最下方新增地址输入框，默认是 GitHub Releases 地址，可改为自建更新服务地址。检查更新（自动检测 + 帮助菜单手动入口）会改为从该地址获取新版本信息。
- **禁用更新**：地址框右侧新增「禁用更新」勾选框。勾选后地址输入框置灰不可编辑，帮助菜单里的「检查更新」也置灰，自动检测同时停止；一切更新检查都不再发起网络请求。
- **地址校验**：地址输入框实时校验合法性（必须是 http/https 绝对 URL 且带有效主机名），非法时显示红色提示且不写入设置，保留上一次可用地址。

### 本地化

- 新增 3 个 i18n key，覆盖 8 语言。

## v5.7.0

> 新增「改动归属」（hunk 级归属轻量版）：把同一文件里不同意图的改动块分别打标签、按标签导出成多个独立补丁；支持 AI 建议标签与智能分组。

### 功能

- **改动归属（Hunk Attribution）**：在提交 diff / 工作区 diff 里选中一段改动行，右键「改动归属…」（`Ctrl+Shift+A`）打上逻辑意图标签（如 `fix/bug`、`feat/coupon`、`refactor`）。管理器按标签分组展示，可一键「按标签全部导出」生成多个 `.patch` 文件，每个只含对应意图的改动，可用 `git apply --check` 独立验证。只做 patch 快照打标签分组，**不接管工作区、不做虚拟分支、不碰 git index**，不影响现有行级暂存链路。
- **AI 建议标签**：在 diff 里选中改动后点「AI 建议标签」，AI 读取该改动的 patch 自动给出建议标签并附一句理由，确认后即可加入分组。复用偏好设置里的 AI 服务配置（与 AI 提交消息共用）。
- **AI 智能分组**：加了多条归属记录后点「AI 智能分组」，AI 通读所有记录的 patch 按逻辑意图重新分配标签并批量应用，同意图自动归到同一组。未配置 AI 时统一弹「打开偏好设置」提示。

### 本地化

- 界面文案去掉 Hunk 英文术语：中文「改动归属」、繁中「變更歸屬」，日/韩/法/德/西同步用本地词；英文保持 "Hunk Attribution"。新增 14 个 AI 建议相关 i18n key，覆盖 8 语言。

### 说明

- 归属记录为进程内单例，重启后清空；本版不做持久化。
- 仅宿主侧改动，插件仓库与 SDK 契约不变。

## v5.6.5

> 音视频解码防护：修复个别视频/音频文件解码时卡住、甚至拖垮整个 ForkPlus 的问题。

### 修复

- **去掉 UI 线程的大文件全量哈希**：对比视图下发前的内容指纹对超过 8MB 的流改为「长度 + 头/中/尾 64KB 采样」计算，不再在 UI 线程对动辄 100MB 的视频/音频字节做全量 SHA-256，消除大文件打开时的界面卡顿。
- **插件解码异常隔离**：插件视图 `SetContent` 抛出的任何异常都被宿主截获并降级为占位提示，不再冒泡到 UI 线程导致整个应用挂掉；同时记录错误日志。
- **慢下发耗时告警**：单次 `SetContent` 超过 2 秒写 Warn 日志，便于定位是哪个插件拖慢了界面。
- **超大媒体门禁**：音视频插件单侧声明大小超过 300MB 时直接在宿主侧跳过解码并给出占位提示，避免畸形/超大媒体进入解码链路。

> 以上均为宿主侧改动，插件仓库与 SDK 契约不变，无需更换已安装的插件。

## v5.6.4

> 插件可自定义匹配后缀、手动调整优先级，改动前二次确认并可一键重置。

### 功能

- **自定义后缀绑定**：偏好设置 → 插件页新增「自定义后缀」区域，选择插件后输入后缀（如 `.foo`，自动补前导点、转小写）即可绑定到该插件，覆盖插件清单声明的扩展名。每个插件行显示已绑定的后缀，可单独移除。
- **手动调整优先级**：每个插件行提供「提高 / 降低」按钮与「恢复默认」按钮，覆盖插件清单声明的 `Priority`，直接影响同一后缀的插件匹配顺序。列表按有效优先级实时重排。
- **二次确认与重置**：添加 / 移除自定义后缀、调整 / 恢复优先级、以及「重置为默认」全部先弹窗二次确认，避免误操作；「重置为默认」一次性清空全部自定义后缀与优先级覆盖。
- **配置持久化**：自定义后缀与优先级覆盖写入设置文件，启动与「重新加载插件」时自动套用；仅宿主侧改动，插件仓与 SDK 契约不变。

## v5.6.3

> 插件认领文件的「文本 / 结构化」切换按钮移到左上角，文字完整可读。

### 修复

- **视图切换按钮更醒目**：v5.6.0 起，被结构化数据插件认领的文件可在右上角点「Text view / Structured view」切回文本编辑器。原按钮复用了 16×16 的图标按钮样式，固定 12×12 的 `ContentPresenter` 把文字裁得看不清，而且位置在右上角不显眼。
  现在该按钮放到 Diff 顶部工具栏**左上角**，改用独立的文本按钮样式（自动宽度、20px 高、带边框和悬停/选中态），按钮文字按当前目标视图显示，点击即可在结构化视图与文本视图之间切换；文本视图仍保留部分暂存能力。

## v5.6.2

> git mm 同步弹窗新增「根 MR id」输入框，对应 `git mm sync -s <id>`。

### 功能

- **同步弹窗支持根 MR id**：`git mm` 同步（Sync）弹窗在「检出任务数」下方新增「根 MR id」输入框。填写一个正整数后，命令追加 `-s <id>`（即 `git mm sync -s <id>`），留空则不追加该参数；命令预览实时联动。
  输入框仅接受正整数——非数字字符、负数、小数点会被自动剔除，前导 `0` 会被去掉（如 `007` 归一为 `7`），纯 `0` 视为留空。已同步本地化至全部界面语言，并更新用户手册（第 18 章）与插图。

## v5.6.1

> `.log` 文件强制按文本对比，找回部分暂存能力。

### 修复

- **`.log` 强制文本 diff**：`.log` 本质是文本日志，但程序写入时偶尔夹带 NUL 字节，git 会据此把它判为二进制并输出 `Binary files ... differ`，ForkPlus 随之走 Hex 视图、失去「部分暂存 / Stage 选中行」能力。
  现在对语义文本扩展名（目前为 `.log`）在 `git diff` / `git diff-index` 命令追加 `--text`，强制按文本输出；文件浏览的内容解码也同步跳过 NUL 检测，直接按文本展示。
  非语义文本扩展名的真实二进制文件（如 `.bin`）行为不变，仍走 Hex 视图。仅宿主侧改动，插件仓与 SDK 契约不变。

## v5.6.0

> 被插件认领的文本文件可切回内置文本视图，找回部分暂存能力。

### 功能

- **结构化 / 文本双视图切换**：被对比视图插件认领的文本文件（如 `.json`，装了结构化数据插件后默认走插件的「键路径 / 结构树」视图）会失去「部分暂存 / Stage 选中行」能力。
  现在 diff 头部新增「Text view / Structured view」切换按钮：切到文本视图即走内置文本编辑器，恢复选区暂存、Unstage、Discard 与快捷键；切回结构化视图继续用插件的语义对比。
  偏好项 `PreferTextDiffForClaimedFiles`（默认关闭，保持原行为）持久化保存。此改动仅在宿主侧完成，插件仓与 SDK 契约不变。

## v5.5.0

> git mm 初始化弹窗增强：清单仓库可加载分支与清单文件，版本号升至 5.5.0。

### 功能

- **清单仓库加载按钮**：`git mm` 初始化弹窗的「Manifest Repository Url」输入框后新增「Load」按钮。
  点击后把该 URL 克隆到系统临时目录，从克隆结果读取分支。
- **分支与清单文件改为可搜索下拉**：「Manifest Branch」上移到「Manifest File」上方，两者均为可编辑、支持搜索的下拉框。
  加载完成后分支下拉自动填充克隆仓库的远端分支；选中分支后自动读取该分支 git 树中的 `.xml` 文件填充清单文件下拉。
- **子目录开关**：「Name」输入框后新增「Create subdirectory」勾选框，默认不勾选。勾选后 Name 输入框才可用，
  并在父目录下创建同名子目录后在其中执行 `git mm init`；不勾选则直接在父目录执行。
- **清单分组改为可搜索下拉**：「Manifest Group」从输入框改为可编辑、支持搜索的下拉框。
  选中清单文件后，从 xml 中的 `groups="a,b,c"` 节点提取分组，按逗号拆分、去重、按字母序排列；
  `default` 固定排最前，若 xml 中没有则自动补一项。

## v5.4.3

> 无功能变更，修复行号 blame 浮窗「展开变更历史后鼠标一动就消失」。

### 修复

- **行号 blame 浮窗稳定性**：点击卡片上的「变更历史 ▸」后，卡片会从加载态长成历史列表
  （尺寸/位置重算），此前很容易在鼠标移动时被关掉。三处根因与修复：
  - 卡片上的按钮会在类处理器里把 `PointerPressed` 标记为 handled，内容级订阅收不到，
    `_popupPinned` 没置位 → 改为 `handledEventsToo` 订阅，且内容区 `PointerMoved`
    也一律视为用户接管。
  - 展开历史后指针容易蹭回行号区，行号 `PointerMoved` 命中变化时旧逻辑无条件关窗 →
    钉住状态下不再立即关窗，改由 400ms 悬停定时器判断是否真的切换到另一行
    （同一行重复 tick 不重开浮窗）。
  - 顶层 `PointerExited` 无条件启动关闭定时器 → 钉住时不再启动，关闭定时器到点也会
    再次校验钉住状态与指针位置。
  - 展开历史这一动作本身即钉住浮窗，后续列表刷新不影响。

## v5.4.2

> 无功能变更，新增 **Windows ARM64（windows-arm64）发布平台**。应用版本号升至 5.4.2。

### 平台

- **Windows ARM64**：CI 新增 `windows-11-arm` 原生 ARM64 runner 腿，`dotnet publish -r win-arm64`
  自包含发布（自带 .NET 10 运行时），产物 `ForkPlus-5.4.2-windows-arm64.zip`。
  - 原生库按 RID 取件：Biturbo `biturbo-arm64.dll`、tokei `tokei-aarch64-pc-windows-msvc.exe`；
    SkiaSharp / HarfBuzzSharp / Avalonia ANGLE 的 NuGet 包自带 win-arm64 native。
  - 更新检查按运行时平台标识 `windows-arm64` 精确匹配 Release 资产，无需额外配置。
  - `ForkPlus.csproj` 的 `RestoreBiturbo` / `RestoreTokei` 兜底也按 RID / 宿主架构选择 ARM64 资产，
    本地无 `-r` 构建在 ARM64 机器上同样正确。

## v5.4.1

> 修复 SideBySide 左右 diff 的横向滚动条“按住可无限往右拉、thumb 越来越小”。应用版本号升至 5.4.1。

### 修复

- **横向滚动条范围无限增长**（[SideBySideExtentSynchronizer.cs](src/ForkPlus/UI/Controls/Editor/Diff/SideBySideExtentSynchronizer.cs)）：
  - 场景：SideBySide 两侧视口宽不同（左侧竖滚动条 Hidden、右侧可见，差约 13px）时，按住横向滚动条 thumb 一直往右拖，滚动范围持续变大、滑块越来越小，可以无限拖动。
  - 根因：宽视口侧的 extent 会额外补上视口差（13px，用于让两侧 `ScrollBarMaximum` 恒等）。旧实现下一次 `Handle` 把“已补宽的 extent”当作内容自然宽度再次参与共享宽增长；拖动滚动条/视口变化产生的 offset-only `ScrollInvalidated` 不经过 measure 重置，每触发一次共享宽就 +13px，范围无限增大、thumb 随之缩小。
  - 修复：每侧记录上次写入的补宽值 `LastPatchedWidth` 与真实内容宽 `NaturalWidth`；`Handle` 读到的仍是补宽值时还原为 `NaturalWidth`，只有 measure 写入的新自然宽度才参与共享宽增长。换文件 `Reset()` 一并清零两侧状态。
  - 回归防线：`SideBySide_RepeatedHorizontalOffsetChanges_DoNotGrowExtent` 连续触发 offset-only `ScrollInvalidated` 30 次，断言两侧 extent 不增长（修复前实测 initial=2066.1 → final=2456.1）。

## v5.4.0

> FileDiff 行号新增**悬停 blame 浮窗**：悬停行号即可查看本行作者、提交时间与 sha，点击 sha 直达提交轨道图；未提交行、同一行的更早版本与变更历史也一并可视。应用版本号升至 5.4.0。

### 新功能

- **行号 blame 悬停浮窗**（[LineBlame](src/ForkPlus/UI/Controls/Editor/Diff/LineBlame/LineBlameHoverController.cs)）：
  - 悬停行号 margin 约 400ms 后弹出浮窗，展示该行最后一次提交的**作者头像/姓名、相对时间、提交 sha（7 位缩写）与提交说明**；Split 视图按行号区水平中线区分旧/新一侧，新增/删除行自动回退到有行号的一侧。
  - **点击 sha** 自动激活该仓库标签页、切换到提交轨道图并选中对应提交（`RepositoryUserControl.SelectRevision`），同时定位到当前文件；sha 以**蓝色下划线超链接**样式展示（`CodeEditorLinkForeground` + 手型光标），引导点击。
  - 浮窗打开后**鼠标可自由移入浮窗阅读/点击**：进入浮窗后点击与滚轮事件由浮窗接管（滚轮不会滚动底层 diff、也不会触发关窗），面板固定显示；点击浮窗外、滚动底层、按 Esc 或切换行号时才关闭。
  - **未提交行**显示占位卡片并按来源区分文案：工作区未暂存（Uncommitted line）、已暂存但未提交（Staged, not committed yet）、未跟踪新文件（Untracked new file）。
  - **旧版本卡片**：当悬停行在另一侧（HEAD/父提交）存在且提交 sha 不同时，额外展示“Older version”卡片，同样支持点击 sha 跳转。
  - **变更历史**：浮窗底部的“Change history”可展开，按需执行 `git log -L` 列出最近 5 条该行历史（sha/说明/时间，均可点击跳转）；“View full history...”直接打开完整的历史窗口（Hunk 模式）。
  - 覆盖全部 FileDiff 场景：工作区未暂存/已暂存、提交详情、历史版本对比（Revision/Range/WorkingDirectory）、文件历史窗口（含 Hunk 历史）、独立 diff 弹窗与合并冲突已解决视图；多重提交合并对比无单一行号映射时不提供浮窗。
  - 浮窗不抢焦点（不中断编辑器选区/光标），点击浮窗外、滚动、按 Esc、切换文件/布局时关闭。
- **本地化**：新增 14 个浮窗文案键，覆盖全部 8 个语言包（zh-Hans / zh-Hant / en / ja-JP / ko-KR / fr-FR / de-DE / es-ES）。
- **浮窗修正**：历史列表行此前误用 `TextButtonStyle`（模板把 `Content` 当作字符串塞给 `TextBlock`），展开后显示 `Avalonia.Controls.Grid`；改用带 `ContentPresenter` 的 `TransparentButtonStyle`，正常渲染 sha/说明/时间三列。
- **修复**（顺带）：[GetFileHistoryGitCommand.cs](src/ForkPlus/Git/Commands/GetFileHistoryGitCommand.cs) 的 `-L` 参数此前把文件路径包在引号里；`GitRequest` 以参数数组传给子进程（不经 shell），引号会被 git 当作路径的一部分，导致 Linux 下“选中行的历史”报 `There is no path "a.txt" in the commit`。改为直接传原始路径。

### 测试

- 新增 `LineBlameTests`：版本信息映射、blame 块二分查找、工作区/HEAD blame（未提交行 sha 为零）、`git log -L` 行历史。
- 新增 `LineBlamePopupTests`（headless）：加载/未提交/已提交/历史空态渲染、历史行 Grid 内容实际渲染（防回退成字符串）、Split 行号命中、真实仓库悬停打开浮窗。

## v5.3.3

> 修复 FileDiff / 文件内容右键菜单中「选中行的历史」上方多出的分隔符。应用版本号升至 5.3.3。

### 修复

- **右键菜单多余分隔符**（[MenuExtensions.cs](src/ForkPlus/UI/MenuExtensions.cs)）：
  - 场景：FileDiff 区域选中几行 → 右键 →「History for Selected Lines」上方在没有其他菜单项时仍显示一条分隔符。
  - 根因：菜单构建先调用 `OpenFileInExternalEditor.AddMenuItems`，再无条件 `Items.Add(new Separator())`；未配置外部编辑器（或鼠标位置取不到行号）时前者一项都不加，分隔符成了菜单首项。
  - 修复：新增 `AddSeparatorIfNeeded()`（仅当菜单已有内容且末尾不是分隔符时才插入），替换 FileDiffControl、CommitFileDiffControl、FileContentControl 四处同模式构建。
- **CI 回归修复**：
  - 滚动条箭头 Path 增加显式整数尺寸（竖直 9×8 / 水平 8×9）：紧几何宽度 9.0001px 在 `UseLayoutRounding` 下被向上取整到 10px，ContentPresenter 居中偏移被像素取整吞掉，箭头仍偏 1px；整数尺寸锁定布局宽度后箭头与 Thumb 严格对齐。
  - `ScrollBarArrows_AlignWithThumbCrossAxis` 改为用 Thumb Border 的局部中心采样（`Bounds.Center` 是相对父容器坐标，会把 Border 自身的 2px Margin 重复计入）。
  - `ImageAnimationTests.PlaybackBar_ButtonsDrivePlayer` 在手动逐帧断言前暂停并归零，消除 40ms 帧定时器在点击序列间真实推进帧、导致 Next 回绕到 0 的偶发红灯。

## v5.3.2

> 修复滚动条箭头与滑块的 1 像素错位：竖直滚动条上下箭头、水平滚动条左右箭头现在与 Thumb 严格居中对齐。应用版本号升至 5.3.2。

### 修复

- **滚动条箭头与滑块错位**（[Scrollviewer.axaml](src/ForkPlus/Theme/Styles/Scrollviewer.axaml)）：
  - **竖直滚动条**：上下箭头整体比滑块左偏约 1px（视觉上像滑块右偏）。
  - **水平滚动条**：左右箭头整体比滑块上偏约 1px（视觉上像滑块下偏）。
  - 根因：`ScrollBarButton` 模板的 `ContentPresenter` 只绑定了 Presenter 自身对齐（Stretch），未设置内容的 `Horizontal/VerticalContentAlignment`；Avalonia 默认内容对齐 Stretch，箭头 Path 被排列到整个 11px 内容区、自身 Center 对齐不生效，约 9px 的几何按原点绘制落在左上角而非居中。改为内容对齐 `Center`，并把四个箭头几何的原点归一化（竖直箭头 y 减 0.5 / 水平箭头 x 减 0.5），去掉 `Shape` 在 `Stretch=None` 时按几何 Right/Bottom 计算 DesiredSize 造成的 0.5px 偏移后，箭头视觉中心与 Thumb 交叉轴中心严格重合。
  - 回归防线：`ScrollBarArrows_AlignWithThumbCrossAxis`（headless 实测几何中心，偏差 ≥0.51px 即红）。

## v5.3.1

> 偏好设置 → 插件页新增 **「全部启用/禁用」总开关**——一键打开所有插件 / 一键关闭。应用版本号升至 5.3.1。

### 新功能

- **插件总开关**（[PluginsUserControl.axaml.cs](src/ForkPlus/UI/UserControls/Preferences/PluginsUserControl.axaml.cs)）：
  - 插件列表**右上角**（与「全选」同一行）新增 ToggleSwitch：**开 = 一键启用全部可切换插件，关 = 一键禁用**；写立即生效并持久化（与单行开关同链路，禁用仅退出路由、条目保留）。
  - 状态回显：全部启用 → 勾选，全部禁用 → 不勾，**部分启用时开关显示「部分启用」（Avalonia ToggleSwitch 无半选视觉），点击一键全部启用**；单个插件的启禁用变化也会实时回同步总开关状态。没有可切换插件（如仅有加载失败的坏条目）时总开关整体禁用。
  - 作用范围为**全部可切换插件**（不受搜索过滤影响）；已处于目标状态的插件自动跳过，避免多余的设置写入。

## v5.3.0

> 轨道图搜索体验升级（本地化 + 匹配进度），文件树 tab 新增顶部过滤框。应用版本号升至 5.3.0。

### 新功能

- **轨道图搜索框显示匹配进度**（[RevisionSearchPanelUserControl](src/ForkPlus/UI/UserControls/RevisionSearchPanelUserControl.axaml.cs)、[RevisionsDataSource](src/ForkPlus/UI/RevisionsDataSource.cs)）：
  - Ctrl+F 搜索后，跳转到下一个/上一个匹配（F3 / Shift+F3 / Enter / 初始定位）时，搜索框实时显示 **"匹配 当前/总数"**（如 `匹配 7/45`），一眼掌握导航进度。用户手动点击非匹配行时回退显示总数。
- **提交详情 → 文件树 tab 顶部工具条**（[RevisionFileTreeUserControl](src/ForkPlus/UI/UserControls/RevisionFileTreeUserControl.axaml.cs)）：
  - **过滤框**：与变更（Changes）页同款的 FilterTextBox——Filter 按钮或 **Ctrl+F** 呼出、**Esc** 收起、输入防抖即时过滤。按**文件/目录路径子串**过滤树节点：命中文件保留、父目录连带可见并自动展开（不藏于折叠目录下）、不相关子树隐藏；大小写不敏感；清空恢复全树。懒加载树只含已展开目录，**首次过滤时后台一次性递归拉取整树**（`git ls-tree -r -t` 单进程）后重应用，无需手动展开全部目录；`OnExpanding` 加已加载守卫，展开不再重复拉取（同时修正原实现每次展开都重拉的开销）。
  - **视图模式下拉（View Mode）**：与变更页共享 `FileListMode` 设置与通知——View as Tree（层级树）/ View as List（将全部文件平铺为单层列表）；列表模式同样需要整树数据，首次切换自动后台补全。变更页的"View as Combined List"选项对文件树无意义，不在此菜单提供（变更页选了该项时文件树按平铺列表渲染）。

### 修复

- **轨道图搜索框 "N matches" 文案本地化**：此前硬编码英文，现走本地化词条（en/zh-Hans/zh-Hant/ja/ko/de/fr/es 八语言，如 "3 matches" → "3 个匹配"）。

## v5.2.5

> 修复 **Blame/Timeline 弹窗**（右键文件 → Blame/Timeline...）**左侧版本列表的滚动条无法拖动**的问题。应用版本号升至 5.2.5。

### 修复

- **左侧版本列表（时间轴）滚动条拖不动**（[BlameWindow.axaml.cs](src/ForkPlus/UI/Dialogs/BlameWindow.axaml.cs)）：
  - **根因**：左列表与右侧 diff 的双向滚动同步存在**回环**——拖动列表 thumb 触发列表 `ScrollChanged` → 同步 diff 滚动 → diff 的 `ScrollOffsetChanged` → `ScrollTo` 回写列表 `Offset` → 又触发列表 `ScrollChanged`……更糟的是原实现把 `e.OffsetDelta.Y`（**本次变化增量**）当绝对位置传给 diff，回写值在 0 附近震荡，用户拖 thumb 被立即拉回，表现为"鼠标按住也没法往下拉"。
  - **修复**：①列表 → diff 同步改传**绝对 `Offset.Y`**（增量语义错误）；②`ScrollTo` 程序回写列表时记录目标值 `_lastListOffsetWrittenByProgram`，列表 `ScrollChanged` 命中回写值（±0.5 容差）即视为程序回显，不再外传——打断循环。用户手动滚动时 Offset 不会恰好等于上次回写值，双向同步（拖列表跟 diff / 滚 diff 跟列表）均正常工作。

## v5.2.4

> 暂存文件遇 git **换行符安全检查** fatal（`fatal: LF would be replaced by CRLF` 等）时，不再直接弹原始 git error——改为**人话解释 + 一键"允许转换并暂存"**。应用版本号升至 5.2.4。

### 新增

- **换行符安全检查拒绝暂存的友好处理**（[GitCommandError.cs](src/ForkPlus/Git/Commands/GitCommandError.cs) / [StageFileGitCommand.cs](src/ForkPlus/Git/Commands/StageFileGitCommand.cs) / [ErrorWindow.axaml.cs](src/ForkPlus/UI/Dialogs/ErrorWindow.axaml.cs)）：
  - **背景**：用户全局配置 `core.safecrlf=true` 时，暂存行尾会被规范化转换的文件，git 直接 fatal 拒绝。原实现整段 git error 弹窗，用户不知道发生了什么、更不知道该怎么办。注意触发钥匙是 `safecrlf` 而非 `autocrlf`（autocrlf 只影响转换方向，改它解不掉 fatal）。
  - **识别**：暂存失败时按 stderr 文案归类为新错误类型 `LineEndingSafetyRejected`——兼容英文（`LF would be replaced by CRLF` / `CRLF would be replaced by LF`）与中文 git 输出（`LF 将被 CRLF 替换`）；普通错误、`safecrlf=warn` 的 warning 均不误报。
  - **弹窗**：标题"换行符检查未通过"，正文解释——git 安全检查担心行尾将来变化而拒绝；**暂存只会统一提交内容中的换行符，不会修改工作区文件**；永久关闭可自行执行 `git config core.safecrlf false`。
  - **一键动作**："允许转换并暂存"——以 `-c core.safecrlf=false` **进程级一次性放行**重跑本次 `git add`（"暂存全部"/stash 相关命令走同一链路自动覆盖），完成用户本来的操作，**不写任何 git 配置文件**（仓库/全局都不动）；失败时另弹错误窗。
  - **回归**：新增 7 个用例（[LineEndingSafetyTests.cs](src/ForkPlus.Tests/LineEndingSafetyTests.cs)）锁定识别规则与误报边界。

## v5.2.3

> 修复轨道图**合并节点悬浮小窗**的两处交互缺陷——小窗内点击展开/收拢后小窗立即消失、滚轮在小窗上滚动时穿透到外面的轨道图列表。应用版本号升至 5.2.3。

### 修复

- **浮窗内点击展开/收拢后浮窗消失**（[GraphCellView.cs](src/ForkPlus/UI/Controls/GraphCellView.cs)）：
  - **根因**：点击展开/收拢会触发浮窗内列表 `Reload`（虚拟化容器回收对静止鼠标重算命中），产生假 `PointerExited` 置起待关闭状态。而 Windows 上 Popup 默认是**独立 HWND 窗口**（未启用 OverlayPopups）——鼠标在浮窗内的真实移动只会进入浮窗自己的输入流，**主窗口的顶层 `PointerMoved` 永远收不到**，"等真实移动再判定关闭"的判定逻辑在 Windows 上无法复位待关闭状态；用户鼠标一动到主窗口区域（浮窗盖住的不是轨道图单元格）就被立即关窗。
  - **修复**：关闭语义改为「**200ms 缓冲定时器 + 实况二次判定**」——任何疑似离开（内容/弹窗/顶层 Exited、顶层 moved 未命中浮窗与单元格）只重启 200ms 关闭定时器，不再立即关；浮窗内容上自行监听 `PointerEntered`/`PointerMoved`（不依赖主窗口转发），移回浮窗立即停表复位；定时器 tick 时 `ClosePopup` 内部按 `IsPointerOver` 实况判定，鼠标仍在浮窗/单元格上则保持打开。关闭只有一个出口且以实况为准，Windows（独立 HWND）与 Linux（overlay 合成）两种呈现模式行为一致。
- **浮窗上滚动滚轮穿透到轨道图**（[GraphCellView.cs](src/ForkPlus/UI/Controls/GraphCellView.cs)）：
  - **根因**：Windows 上浮窗是**独立 HWND 且不激活**（不抢键盘焦点），Win32 把 `WM_MOUSEWHEEL` 发给**键盘焦点窗口**——即主窗口；滚轮事件根本不进入浮窗，挂在浮窗内容上的滚轮处理器永远收不到事件（首版只在 overlay 合成模式下有效，Windows 上"完全没修好"的原因），滚轮继续沿主窗口树驱动轨道图/提交列表滚动。
  - **修复**：浮窗打开期间在**主窗口顶层以 Tunnel 挂滚轮拦截**——隧道阶段先于主窗口树内任何元素（包括主列表 `ScrollViewer`）；鼠标物理位置在浮窗上（`_popupContent.IsPointerOver`，浮窗 HWND 自行维护悬停状态）时，把滚轮增量转给浮窗内部 `ScrollViewer`（步长约两行 46px，带边界钳制）并 **`e.Handled = true` 吞掉事件**；内容不足一屏时仅吞掉不滚动。overlay 合成模式下浮窗内容上的滚轮处理器继续兜底——两条路径覆盖全部呈现模式。
- **按住浮窗内滚动条拖动时浮窗消失**（[GraphCellView.cs](src/ForkPlus/UI/Controls/GraphCellView.cs)）：
  - **根因**：Avalonia 拖动滚动条 thumb 会**捕获指针**——拖出浮窗边界后（Win32 `SetCapture` 使鼠标消息仍进浮窗 HWND，但指针悬停状态重算），`_popupContent.IsPointerOver` 变为 false，200ms 关闭定时器 tick 时实况判定不通过 → 浮窗在用户还按着鼠标拖动时被关掉。
  - **修复**：跟踪浮窗内的**按下状态**——内容 `PointerPressed` 置位、`PointerReleased` / `PointerCaptureLost` 复位；`ClosePopup` 的实况判定附加「按下未释放期间绝不关闭」（`hardClose`——点击轨道图合并节点——不受影响）。`PointerCaptureLost` 由 Avalonia 在捕获释放时保证发出（含拖动被外部打断），状态不会卡死。

## v5.2.2

> 偏好设置 → 插件页新增 **搜索框**——按插件名称、插件描述或匹配扩展名过滤插件列表。应用版本号升至 5.2.2。

### 新功能

- **插件页搜索**（[PluginsUserControl.axaml.cs](src/ForkPlus/UI/UserControls/Preferences/PluginsUserControl.axaml.cs)、[PluginsSearchFilterTests.cs](src/ForkPlus.Tests/PluginsSearchFilterTests.cs)）：
  - 插件列表上方新增搜索框（占位文本「搜索插件：名称 / 描述 / 匹配扩展名」），按**插件名称 / 插件描述 / 匹配扩展名**做**不区分大小写的子串匹配**；扩展名逐项匹配且**带不带点均可**（`.png` / `png` 命中同一条）。
  - 搜索词跨操作保留：启用/禁用、卸载、重新加载插件后，列表仍按当前搜索词过滤；过滤后无匹配显示空态提示「没有插件匹配搜索词：…」，与「未发现插件」的零插件空态区分。
  - 与勾选/卸载联动语义：「全选」只作用于**过滤后可见行**；已勾选项**跨过滤保留**——先勾选 A 再搜索后勾选 B，点「卸载选中」仍会卸载 A 与 B（计数为真实卸载数）。
  - 匹配逻辑提取为 `internal static MatchesPluginFilter`（经 `InternalsVisibleTo` 直测），配 **8 个回归用例**（空白词全匹配、名称/描述/扩展名命中与不命中、大小写、多扩展名、无扩展名条目、Trim），不依赖 Headless 与真实 `plugins/` 目录。

## v5.2.1

> 新增 **macOS x64（Intel Mac）发布平台**——自 v5.2.1 起 CI 产出五平台 zip（windows-x64 / linux-x64 / linux-arm64 / macos-arm64 / **macos-x64**）。应用版本号升至 5.2.1。

### 新功能

- **macOS x64 构建**（[ForkPlus.csproj](src/ForkPlus/ForkPlus.csproj)、[build.yml](.github/workflows/build.yml)）：
  - CI 构建矩阵新增 `macos-x64`（RID `osx-x64`）腿，与 macos-arm64 同跑 `macos-latest`（Apple Silicon）runner，**交叉 publish**——.NET runtime pack 走 NuGet，自包含发布与宿主架构无关，无需 Intel runner。
  - 原生依赖盘点（v5.2.1 前置调研）：[biturbo](https://github.com/hebin123456/Biturbo) 自 v1.1.4 起新增 `libbiturbo-x64.dylib` 资产（`RestoreBiturbo` 按 `$(RuntimeIdentifier)=osx-x64` 分流拉取，落地为 `libbiturbo.dylib`，运行时 `DllImport` 库名不变，本地无 RID 构建回退宿主 `uname -m`）；SkiaSharp 3.119.4 / HarfBuzzSharp 8.3.1.3 / Avalonia.Native 12.1.1 的 macOS dylib 均为 **universal fat**（x86_64 + arm64 双切片），无需处理；tokei 直接使用现成 `tokei-x86_64-apple-darwin` 资产（osx-arm64 本就经 Rosetta 2 运行它，osx-x64 反而是原生执行）。
  - 自动更新零代码改动：`GetCurrentPlatformId()` 在 Intel Mac 上返回 `macos-x64`，自动匹配 `ForkPlus-<版本>-macos-x64.zip`；签名待遇与 osx-arm64 一致（macOS 主机上 SDK 对 apphost 自动 ad-hoc 签名，x64 macOS 对签名要求更宽松）。
- **文档**：README / README.zh-Hant 平台描述更新为五平台（CI 矩阵表新增 macos-x64 行）。

### 修复

- **CI 测试与守卫误报**（v5.2.0 发布后两连修，随本版固定）：
  - [StartupGitSpawnPerfTests.cs](src/ForkPlus.Tests/StartupGitSpawnPerfTests.cs)：`GitExecutableResolver_ResolvesBinAndCmdShims` 按 OS 分支——实现有 `OperatingSystem.IsWindows()` 守卫（bin/cmd 薄壳解析仅 Windows Git 发行版布局生效），CI 的 ubuntu 分片上原样返回；非 Windows 断言 OS 守卫生效（即使 mingw64 姊妹文件齐备也不改写），Windows 保留原断言。
  - [build.yml](.github/workflows/build.yml) 分片完整性守卫第三变体：core-a 纯否定式 filter 枚举（CI 上已知不稳定）偶发把 vstest 错误行 `No test matches the given testcase filter` 无分隔符拼进用例名行尾（行内无空格，既有 2+ 空格拆分归一化拆不开），虚报缺失+多余各 1；归一化追加按短语切断合并行 + 删空行（与前两变体 v5.1.4 集合口径、v5.1.5 重发布 2+ 空格拆分同类）。

## v5.2.0

> 新增 **提交签名（GPG/SSH）与空提交支持**，收口 **AI 窗口弹窗行为**；修复 **链接 worktree 分支显示错误**、**打开仓库慢（轨道图刷出来慢）**、**loading 动画台阶感**、**历史列表作者颜色框中间断开** 四项。应用版本号升至 5.2.0。

### 新功能

- **提交签名**（[CommitUserControl.axaml.cs](src/ForkPlus/UI/UserControls/CommitUserControl.axaml.cs)、[GetCommitSigningGitCommand.cs](src/ForkPlus/Git/Commands/GetCommitSigningGitCommand.cs)、[SetCommitSigningGitCommand.cs](src/ForkPlus/Git/Commands/SetCommitSigningGitCommand.cs)、[GetSigningKeyGitCommand.cs](src/ForkPlus/Git/Commands/GetSigningKeyGitCommand.cs)）：提交面板 ⋯ 菜单新增 **「Sign Commit」**——读写本仓库 `git config commit.gpgsign`（`--local`，显式写 `false` 而非 `--unset`，保证「全局默认开启 + 本仓库关闭」语义可预期），squash / AI WIP 拆分 / amend 等所有 `git commit` 路径由 git 自身读配置天然继承；**「Signing Key」** 子菜单列出可选签名密钥（`gpg.program`/SSH key 等），无 SSH 密钥时提示 "No SSH keys found"。
- **签名徽标**（[CommitSignatureStatus.cs](src/ForkPlus/Git/CommitSignatureStatus.cs)、[RevisionDetails.cs](src/ForkPlus/Git/RevisionDetails.cs)、[RevisionSummaryUserControl.axaml.cs](src/ForkPlus/UI/UserControls/RevisionSummaryUserControl.axaml.cs)）：提交详情面板按 git pretty format `%G?` / `%GS` 解析签名状态与签名者，显示 **Verified / Unverified / Bad Signature / Expired / ExpiredKey / RevokedKey** 徽标与 "Signed by {0}"；未签名（`N`）不显示徽标。状态枚举与 `%G?` 单字符一一映射，未知字符归为 Error（UI 灰显）。
- **签名标签**（[CreateTagWindow.axaml.cs](src/ForkPlus/UI/Dialogs/CreateTagWindow.axaml.cs)、[CreateTagGitCommand.cs](src/ForkPlus/Git/Commands/CreateTagGitCommand.cs)、[ForkPlusSettings.cs](src/ForkPlus/Settings/ForkPlusSettings.cs)）：创建标签弹窗新增 **「Sign」** 勾选项（`git tag -s`），命令预览同步展示 `-s`；勾选状态经 `CreateTag_Sign` 持久化（与 `CreateTag_Push` 同一模式）。
- **空提交**（[CommitUserControl.axaml](src/ForkPlus/UI/UserControls/CommitUserControl.axaml)、[CommitGitCommand.cs](src/ForkPlus/Git/Commands/CommitGitCommand.cs)）：提交面板新增 **「Allow Empty Commit」**（`--allow-empty`）与 **「Skip Commit Hooks」**（`--no-verify`）复选框；勾选空提交后无暂存文件也放行提交按钮并刷新警告文案。
- **AI 窗口行为收口**（[AiWindowService.cs](src/ForkPlus/UI/Dialogs/AiWindowService.cs)、[AiModelComboBoxHelper.cs](src/ForkPlus/UI/Dialogs/AiModelComboBoxHelper.cs)）：AI 解释 commit / AI PR 描述 / AI 检视 / AI 辅助开发 / AI 提交编排此前各自 new 窗口、各自设 owner/尺寸/未配置提示，行为漂移。现统一为：**非模态、owner=主窗口、统一尺寸 1080×720（最小 720×480）、居中主窗口所在屏幕（多显示器不乱跳）、主窗口最大化时跟随最大化、显示在任务栏**（被主窗口遮住时可从任务栏找回）；**未配置 AI 统一拦截**——模态提示框带「打开偏好设置」按钮，直达 AI Enhancement 标签；右上角**模型下拉框统一**——先以当前选中模型占位，后台拉 `/v1/models` 完整列表后替换填充，切换模型即保存设置。

### 修复

- **链接 worktree 分支显示错误**（[GitModule.cs](src/ForkPlus/Git/GitModule.cs)、[BtReferencesExtensions.cs](src/ForkPlus/Git/Commands/BtReferencesExtensions.cs)、[GetReferencesGitCommand.cs](src/ForkPlus/Git/Commands/GetReferencesGitCommand.cs)）：链接 worktree 的 gitdir 里没有 `refs/`（全部在 common dir），native `bt_get_references` 手工扫 `<gitdir>/refs + packed-refs` 又不解析 commondir，只能扫出 ORIG_HEAD 等伪 ref——分支列表为空、ActiveBranchIndex 恒 null（UI 误显示 "detached HEAD"），或把**主 worktree 的 HEAD 分支显示成本 worktree 的当前分支**。现 refs 枚举改用 `GitModule.ReferencesGitDir()`（worktree 场景返回 common dir），HEAD symref 由 `ResolveRepositoryHead` 按**本 worktree 自身的 `<worktreeGitDir>/HEAD`** 修正/补齐；本 worktree 处于 detached HEAD 时移除 HEAD 条目，UI 与 git 一致显示 detached 状态。其余 native 调用走 libgit2 语义、正确解析 commondir，不受影响。
- **打开仓库慢（轨道图刷出来慢）**（[GitModule.cs](src/ForkPlus/Git/GitModule.cs)）：HEAD unborn 检测由 `git rev-parse --verify HEAD`（RefreshRepositoryReferences / GetRepositoryState 各 spawn 一次；在进程创建被终端安全软件拦截的机器上一次 spawn 实测 1~2.4s，占打开仓库 3.3s 数据管线的 2.4s）改为**纯文件检查** `IsHeadUnborn()`——读 `<gitdir>/HEAD` 判 symref，再查 loose ref + packed-refs 确认目标分支不存在即 unborn；detached HEAD / 读失败保守走原流程，orphan 分支行为与旧版一致，不引入回归。
- **loading 动画台阶感**（[SpinnerBehavior.cs](src/ForkPlus/UI/CircularProgressBar/SpinnerBehavior.cs)、[Progressbar.axaml](src/ForkPlus/Theme/Styles/Progressbar.axaml)）：30ms 采样下 0.05s 的爬升/衰减段只剩 1~2 个可见档位，追逐呈台阶感——「突然闪白再淡出」。采样间隔 30ms→16ms（对齐 WPF Storyboard 的 60fps 节奏）；并补**峰前爬升段**（峰前 0.05s 由 0.3 线性爬升至 1，首矩形例外与原 Storyboard 首帧一致）——缺失此段时各矩形在波峰处由 0.3 瞬间跳 1。
- **历史列表作者颜色框中间断开**（[RevisionListViewUserControl.axaml](src/ForkPlus/UI/UserControls/RevisionListViewUserControl.axaml)）：头像半框无右边框且右 Margin 4、作者半框无左边框——两半之间 4px 空档导致边框不闭合。对齐 WPF 原版闭合结构：头像右 Margin 归零，作者半框补左边框，两半相邻拼接闭合。
- **作者邮箱选色弹窗过期数据**（[RevisionSummaryUserControl.axaml.cs](src/ForkPlus/UI/UserControls/RevisionSummaryUserControl.axaml.cs)）：详情刷新落地后对账选色弹窗——仍开着的弹窗若来自上一行（邮箱已变）立即关闭，避免对旧邮箱选色；延迟开窗（详情过期期间用户已点箭头）在数据就绪后自动补开。

### 构建

- 新增 7 个回归测试：[BtReferencesHeadResolutionTests.cs](src/ForkPlus.Tests/BtReferencesHeadResolutionTests.cs)（worktree HEAD symref 修正）、[CommitSigningTests.cs](src/ForkPlus.Tests/CommitSigningTests.cs)（签名配置读写与徽标解析）、[CircularProgressBarSpinnerGeometryTests.cs](src/ForkPlus.Tests/CircularProgressBarSpinnerGeometryTests.cs)（spinner 时序几何）、[StartupGitSpawnPerfTests.cs](src/ForkPlus.Tests/StartupGitSpawnPerfTests.cs)（打开仓库不再 spawn rev-parse）、[UserColorsE2eTests.cs](src/ForkPlus.Tests/UserColorsE2eTests.cs)、[UserColorsPopupTests.cs](src/ForkPlus.Tests/UserColorsPopupTests.cs)（选色弹窗对账）、[WorktreeRefreshShortCircuitTests.cs](src/ForkPlus.Tests/WorktreeRefreshShortCircuitTests.cs)（worktree 刷新短路）；覆盖率清单同步登记（[ClassCoverageManifest.cs](src/ForkPlus.Tests/ClassCoverageManifest.cs)、[SourceFileCoverageManifest.cs](src/ForkPlus.Tests/SourceFileCoverageManifest.cs)）。
- 八语言文件补签名 / 空提交 / AI 未配置提示等新文案（[Languages/](src/ForkPlus/Languages)）。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.2.0-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.2.0-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.2.0-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.2.0-macos-arm64.zip` |

## v5.1.6

> 修复 **FileDiff（对比）视图里选中 2 行时，外面的暂存/丢弃浮窗范围却有约 4 行**——选区边框块纵向虚高 1.5~2.5 倍，浮窗按钮定位也随之偏移。应用版本号升至 5.1.6。

### 修复

- **选区浮窗范围虚高**（[ChunkSelectionLayer.cs](src/ForkPlus/UI/Controls/Editor/ChunkSelectionLayer.cs)）：`DrawSelectionBorder` 用 `BackgroundGeometryBuilder.GetRectsForSegment(..., extendToFullWidthAtLineEnd: true)` 取选区矩形，但把返回的**全部矩形高度累加**（`num2 += item.Height`）。AvaloniaEdit 12 在 `extendToFullWidthAtLineEnd=true` 时对选区内每一可视行返回**多个矩形**——文本段矩形 + 行尾全宽扩展矩形（同一 Top、各自整行高），选区末行之后还会多出一个零宽矩形；探针实测 2 行选区在不同拖拽形状下返回 3~5 个矩形，高度累加把浮窗高放大到 3~5 倍行高（观感"选 2 行浮窗罩 4 行"）。改为取全部矩形的**纵向并集跨度**（min Top → max Bottom）——同一行内的重复矩形共享 Top/Bottom，并集即为选区真实范围。另加空矩形列表提前返回：选区整体滚出视口时不再画 0 高块、不再把浮窗钉在编辑器顶部。

### 构建

- 新增探针回归测试（[FileDiffSelectionBoundsProbeTests.cs](src/ForkPlus.Tests/FileDiffSelectionBoundsProbeTests.cs)）：在真实 FileDiff 视图（split 模式 CommitCodeEditor + VisualPatch）里对 3 种拖拽形状的 2 行选区打印 `GetRectsForSegment` 返回的矩形明细（top/height/width 与累加结果），直接暴露"一行多矩形 + 高度累加"的根因数据，可随时重跑复核。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.1.6-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.1.6-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.1.6-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.1.6-macos-arm64.zip` |

## v5.1.5

> 修复 **此仓库设置页里「差异视图」标题与「制表符宽度」叠在一起**（General 分区最后两项挤在同一行）、**变更文件树/列表里删除文件显示黄色 Modify（铅笔）图标而非删除图标**，以及 **插件卸载确认弹窗点确认后偏好设置窗口被主窗口压到下面**（点确认看似"没有用"）。应用版本号升至 5.1.5。

### 修复

- **设置页布局重叠**（[GeneralUserControl.axaml](src/ForkPlus/UI/UserControls/RepositorySettings/GeneralUserControl.axaml)）：General 分区的 Grid 只定义到 Row 14，而「Tab Width」标签与输入框写在越界的 `Grid.Row="15"` 上——Avalonia 会把越界行号钳制到最后一行，于是「Diff View」标题与制表符宽度输入框被排进同一行、直接叠在一起。补足第 16 行的 `RowDefinition` 后，标题与输入行各占一行。
- **删除文件显示黄色 Modify 图标**（[BridgeExtensions.cs](src/ForkPlus/UI/Extensions/BridgeExtensions.cs)）：`ChangeTypeExtensions.GetIconKey` 对 Deleted 返回 `IconKeys.StatusRemove`（"Status.Remove"），而图标桥接的 switch 只认 `StatusDelete`（"Status.Delete"）——两个键虽都是删除语义却是不同常量，"Status.Remove" 落入默认分支返回铅笔图标。补上 `StatusRemove => DeletedIcon`（[Status_Remove.png](src/ForkPlus/Assets/Status_Remove.png)）分支后，`ChangeType.Deleted` 与 `StatusType.Deleted` 在变更文件树/列表中恢复显示红色删除图标。
- **嵌套模态弹窗关闭后父窗口被主窗口压到下面**（[WpfCompat.Controls.cs](src/ForkPlus/UI/WpfCompat/WpfCompat.Controls.cs)、[ForkPlusDialogWindow.cs](src/ForkPlus/UI/Dialogs/ForkPlusDialogWindow.cs)、[WpfCompat.Batch2.cs](src/ForkPlus/UI/WpfCompat/WpfCompat.Batch2.cs)）：偏好设置窗口里点「卸载选中」弹出的确认框，点「卸载」后设置窗口瞬间掉到主窗口下面（观感"点确认没用"）。根因是 `ForkPlusDialogWindow` 构造把每个对话框的模态 owner 硬登记为主窗口（显式通道），WPF 风格 `ShowDialog()` shim 的 owner 解析里显式登记永远优先于"当前活动窗口"——嵌套模态（设置窗口里弹确认框）时确认框 owner 错挂主窗口：①设置窗口未被禁用（模态失真）；②确认框不相对设置窗口居中；③确认框关闭时 Avalonia 激活 owner，主窗口冲到 Z 序最前把设置窗口压到下面。同款问题此前已在 Reflog 窗口跳转弹窗、SSH 密钥管理、Issue 跟踪器/外部工具设置页等处逐点显式改挂 owner 补救，本次在兼容层根治：构造期登记降级为弱兜底通道（`SetDefaultOwnerCompat`），shim owner 解析改为四级——显式登记（WPF `Owner=..`）> **模态栈顶**（shim 打开且仍可见的最内层父对话框，新增；嵌套模态的父窗口由模态嵌套关系决定、不依赖窗口焦点——headless 测试环境与生产偶发焦点缺失场景均正确）> 当前活动窗口 > 弱兜底（主窗口）。单窗口场景（活动窗口即主窗口）解析结果不变，嵌套模态 owner 正确落到父对话框——真模态禁用、相对居中、关闭后焦点回归父窗口，历史逐点补救与既有显式登记不受影响。另修复 `CustomWindow` 打开期自动居中与 shim 定位的双重定位竞争（shim 模态路径跳过二次定位，嵌套弹窗不再被拉回主窗口中心）。

### 构建

- 新增布局回归断言（[E2e22RepositorySettingsTests.cs](src/ForkPlus.Tests/E2e22RepositorySettingsTests.cs)）：断言 TabWidth 行的 `Grid.Row` 索引在 `RowDefinitions` 范围内、恰为「Diff View」标题行的下一行，且两控件布局后 bounds 纵向不相交——Row 再越界时红灯并打印行号与 bounds 明细。
- 新增图标映射回归测试（[ChangeTypeHelperTests.cs](src/ForkPlus.Tests/ChangeTypeHelperTests.cs)）：断言 Deleted 的图标实例与 Modified/Added/Renamed/Copied/Untracked 互不相同（旧代码与 Modified 同为铅笔图标静态实例，引用相等即红灯）。
- 新增嵌套模态 owner 回归测试（[NestedModalDialogOwnerTests.cs](src/ForkPlus.Tests/NestedModalDialogOwnerTests.cs)）：①轻量断言 owner 解析语义——显式登记赢弱兜底、不可见 owner 不被采用、弱兜底不进显式通道；②按生产时序集成复现——真主窗口 + 父对话框经 shim 模态打开 + 嵌套 `MessageBoxWindow`（构造自动弱登记主窗口），断言 owner 解析落到父对话框而非主窗口（修复前红灯）、点「卸载」后确认框关闭且 shim 返回 true、嵌套 frame 链完整退栈不卡死。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.1.5-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.1.5-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.1.5-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.1.5-macos-arm64.zip` |

## v5.1.4

> 修复 **对比视图（FileDiff）暂存浮窗飘来飘去**：暂存/丢弃悬浮按钮在跨 hunk 悬停时先闪到编辑器顶部再跳回、滚轮经过浮窗转发滚动时反复消失又重现、滚动时浮窗跟随滞后一帧。应用版本号升至 5.1.4。

### 修复

- **浮窗闪到编辑器顶部再跳回**（[ChunkSelectionLayer.cs](src/ForkPlus/UI/Controls/Editor/ChunkSelectionLayer.cs)）：`InvalidateAdornerVisibility` 保留分支调用 `ShowChunkAdorner(0.0)`，用伪造位置先把浮窗定位到编辑器顶部（Y≈15），下一帧渲染才以真实块顶纠正——跨块悬停 / 选区变化时浮窗视觉上闪跳。现移除伪造定位，位置一律由渲染阶段（`DrawChunk`/`DrawSelectionBorder`）以真实锚点给出；选区存在但鼠标不在 hunk 上时浮窗照常保留。
- **滚轮经浮窗转发滚动时反复消失重现**：指针落在浮窗上时，编辑器 `MouseLeave` 清空指针位置，`RefreshActiveChunk` 取不到块 → 浮窗被从指针下删掉 → 编辑器 `PointerEntered` 又立即重建，反复闪烁。浮窗保留条件追加 `_isPointerOverAdorner`，三个浮窗层子类——split 模式（[DiffSelectionLayer.cs](src/ForkPlus/UI/Controls/Editor/Diff/DiffSelectionLayer.cs)）、side-by-side 模式（[SideBySideCommitDiffSelectionLayer.cs](src/ForkPlus/UI/Controls/Editor/Diff/SideBySideCommitDiffSelectionLayer.cs)）、冲突合并视图（[MergeChunkSelectionLayer.cs](src/ForkPlus/UI/Controls/Editor/Merge/MergeChunkSelectionLayer.cs)）——在指针位于浮窗上时保持锚定块不变。
- **滚动跟随滞后一帧**：浮窗层 `Update` 调度优先级从 `Background` 提升到 `Render`，滚动时浮窗即时跟随块位置。另在 `TextEditor_TextChanged`（切换文件重设文档）时无条件移除浮窗，避免锚定块失效后残留错位。

### 构建

- 新增回归测试（[FileDiffFloatingWindowDriftTests.cs](src/ForkPlus.Tests/FileDiffFloatingWindowDriftTests.cs)）：监听浮窗定位写入捕获伪造位置（双 hunk 跨块悬停时所有定位都落在真实块顶）、side-by-side 同场景、复现生产态指针在浮窗上滚动（断言浮窗不消失且跟随块移动）。
- **CI 分片守卫重写**（[build.yml](.github/workflows/build.yml)）：测试分片完整性校验从「`--list-tests` 行数求和」改为「唯一测试集合比较」——vstest 对超长理论用例名（覆盖率清单类）的截断伪影与无 filter 全量枚举的单次输出抖动叠加，曾导致 v5.1.4 构建误红灯（`sum=5074 != total=5094`，实际分区完整）。新口径对两类抖动免疫，缺失/反向差集/分片重叠红灯时均打印具体测试名。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.1.4-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.1.4-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.1.4-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.1.4-macos-arm64.zip` |

## v5.1.3

> 修复 **提交信息 emoji（gitmoji）自动补全的两处小问题**：① 标题框输入 `:` 弹出的 emoji 选择器**鼠标点击无效**（只有键盘 ↑↓ + 回车/Tab 能选中）；② **描述框输入 `:` 不会弹出** emoji 选择器。应用版本号升至 5.1.3。

### 修复

- **emoji 浮层鼠标点选无效**（[AutoCompleteTextBox.cs](src/ForkPlus/UI/Controls/AutoCompleteTextBox.cs)）：真实点击序里，按下鼠标会让键盘焦点离开文本框，`OnIsKeyboardFocusWithinChanged` 立即触发 `ClosePopup()`，在 `PointerReleased` 到达之前就把浮层拆掉（列表置空、`Popup.Child` 摘除），释放事件再也回不到列表，点击落空。现改在 **`PointerPressed` 阶段**命中即应用建议（并置 `Handled`），同时修 `FocusChanged`——焦点落到浮层列表上时不再误关浮层，只有真正离开浮层才关闭。
- **描述框 `:` 不触发 emoji 选择器**（[CommitUserControl.axaml.cs](src/ForkPlus/UI/UserControls/CommitUserControl.axaml.cs)）：描述框此前只注册了 `Co-authored-by` 补全。现 [AutoCompleteTextBox](src/ForkPlus/UI/Controls/AutoCompleteTextBox.cs) 支持**多个补全提供器**（按注册顺序求值，取第一个非空结果），描述框在 `Co-authored-by` 之后**追加注册 gitmoji 提供器**——输入 `:` 同样弹出 emoji 选择器，二者互不干扰（同一段文本都命中时仍是 `Co-authored-by` 优先）。

### 构建

- 新增回归测试（[E2e05ChangesAndCommitTests.cs](src/ForkPlus.Tests/E2e05ChangesAndCommitTests.cs)）：`CommitView_GitmojiAutocomplete_MouseClickAppliesSuggestion`（模拟真实左键按下，断言文本被替换为 emoji + 空格、浮层关闭）与 `CommitView_GitmojiAutocomplete_TriggersInDescription`（描述框输入 `:zap` 验证浮层弹出并选中生效）。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.1.3-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.1.3-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.1.3-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.1.3-macos-arm64.zip` |

## v5.1.2

> 修复 **对比视图在窗口重新获得焦点时被无条件刷新、重内容文件反复重新渲染**：切到别的窗口再切回来，对比视图会重新走一遍刷新（重拉变更列表 → 重新选中当前文件 → 重新下发内容），此前插件视图的 `SetContent` 无条件执行，于是 Hex / 图片 / 视频等视图被**全量重建**——重新解码、丢失「加载更多」进度、视图模式被重置回并排，既耗性能又打断操作手感。本版做**两层内容去重**（保守策略：只有当能证明两份内容对视图渲染等价时才跳过，任何一项不同都照常重新下发，避免漏刷新）。应用版本号升至 5.1.2。

### 修复

- **宿主侧内容指纹去重（方案 A）**：新增 [DiffViewContentFingerprint.cs](src/ForkPlus/UI/Plugins/DiffViewContentFingerprint.cs)，把一次对比可被视图观察到的全部输入折成指纹——插件 Id、文件路径、是否显示标题、两侧角色、标题画刷颜色、两侧声明大小 / 跟踪态 / LFS 指针，以及字节内容（SHA-256 内容哈希，同流按引用去重避免重复哈希）。[PluginDiffViewControl.cs](src/ForkPlus/UI/UserControls/BinaryDiff/PluginDiffViewControl.cs) 的 `UpdateDiff` 在下发前先算指纹，与上一次相同即直接返回，不再调用 `SetContent`。标题画刷按**颜色值**而非实例比较，避免主题重建产生的等价画刷被误判为变更；不可回退（`CanSeek == false`）的流用唯一值代表「无法证明相等」，绝不误判为相同。
- **插件侧幂等守卫（方案 B）**：内置的 **Hex 对比**（[HexDiffView.axaml.cs](src/ForkPlus.Plugins.Hex/BuiltIn/HexDiff/HexDiffView.axaml.cs)）与 **图片对比**（[BinaryDiffView.axaml.cs](src/ForkPlus.Plugins.Image/BuiltIn/ImageDiff/BinaryDiffView.axaml.cs)）视图，其 `SetContent` 开头先按同一口径计算内容签名，与上次相同即早退——不再重置 `_hexContentLoaded` 标记、不再重新装配内容。视图卸载（`ControlWillBeRemoved`）时同步清空签名，避免实例复用时误跳过。签名算法与宿主侧指纹保持一致（路径 / 角色 / 声明大小 / LFS 指针 / 标题画色 / 字节 SHA-256）。
- **视频对比插件同款守卫**：视频对比视图在独立仓 [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins)，本版一并加入幂等守卫，随 **1.2.4** 发布（见其 Release Notes）。

### 构建

- 新增的生产源文件 [DiffViewContentFingerprint.cs](src/ForkPlus/UI/Plugins/DiffViewContentFingerprint.cs) 已登记进覆盖率清单 [SourceFileCoverageManifest.cs](src/ForkPlus.Tests/SourceFileCoverageManifest.cs)（仓库的覆盖率清单守卫要求每个生产源文件都有登记项，漏登记会在 CI 直接红灯）。
- 新增回归测试 [DiffViewContentDedupTests.cs](src/ForkPlus.Tests/DiffViewContentDedupTests.cs)：既覆盖指纹等价性语义（等价内容判相等、字节 / 路径 / 插件 Id / 画刷颜色 / Hex 字节任一不同判不等），也走生产路径 `PluginDiffViewControl.UpdateDiff` 验证「同内容重复下发复用视图且保留 Hex 模式」与「内容变化时照常重建（不误跳过）」。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.1.2-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.1.2-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.1.2-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.1.2-macos-arm64.zip` |

## v5.1.1

> 对比视图插件新增 **HTML 预览**能力：共享视图组件（`ForkPlus.Plugins.Ui`）内置**并排双 WebView 预览控件**，走官方 `Avalonia.Controls.WebView`（NativeWebView，Windows=WebView2 / macOS=WKWebView / Linux=WPE WebKit 或 WebKitGTK）。CHM 与 EPUB 对比视图插件借此新增**「预览」模式**，**左右并排渲染容器内的 HTML 页面**（页面引用的图片等资源内联为 data URI）；WebView 不可用时只显示提示文案。应用版本号升至 5.1.1。

### 新增

- **HTML 预览共享组件（`ForkPlus.Plugins.Ui/HtmlPreview/`）**：[SideBySideHtmlPreview.cs](src/ForkPlus.Plugins.Ui/HtmlPreview/SideBySideHtmlPreview.cs) 提供并排双 WebView 预览控件（左=旧 / 右=新，某侧不存在时显示占位）；[HtmlWebViewSupport.cs](src/ForkPlus.Plugins.Ui/HtmlPreview/HtmlWebViewSupport.cs) 探测宿主进程内是否有可用的原生 WebView 引擎（与宿主 `WebView2Stub` 同口径：`WebViewAdapterInfo.GetAdapterInfo(...).IsSupported/IsInstalled`）；[HtmlResourceInliner.cs](src/ForkPlus.Plugins.Ui/HtmlPreview/HtmlResourceInliner.cs) 把 HTML 引用的容器内资源替换为 data URI，使文档自包含、WebView 无需自定义协议即可渲染。

### 变更

- **共享视图组件新增 `Avalonia.Controls.WebView` 依赖**：与主工程同版本（12.1.0），运行期由宿主提供（宿主共享程序集，插件不随包分发）。

### 兼容性

- 使用「预览」模式的插件（ForkPlus-Plugins 的 CHM / EPUB 1.0.1）要求宿主 ≥ **5.1.1**（其 `plugin.json` 已声明 `minHostVersion: 5.1.1`）。

## v5.1.0

> 对比视图插件架构升级：**每个插件独占一个目录**（`plugins/<程序集名>/`，目录根带 `plugin.json` 清单），宿主只加载 / 安装具备清单且声明的最低支持主软件版本（`minHostVersion`）兼容的插件。每个插件用**独立可回收的加载上下文**加载，私有依赖互不打架，卸载即**整目录删除**、不留残留。偏好设置 → 插件页新增「插件版本」「最低支持主软件版本」列；内置插件（图片 / Hex）自本版起**也可卸载**，可从插件仓 ForkPlus-Plugins 1.2.0 重装。老版本平铺在 `plugins/` 根目录的插件不再兼容，首次启动会被清空并弹窗告知。应用版本号升至 5.1.0。

### 新增

- **插件目录清单 `plugin.json`（`plugins/<程序集名>/plugin.json`）**：固定 5 个字段——`schemaVersion` / `id` / `version` / `minHostVersion` / `assembly`。宿主在**安装前**（读 zip 内清单）与**加载前**（读磁盘清单）都以它为准判定兼容性：缺少清单、缺少 `minHostVersion`、或宿主版本低于该值，一律不安装 / 不加载。[PluginManifest.cs](src/ForkPlus/UI/Plugins/PluginManifest.cs) 负责清单解析与版本比较（容错解析 `x` / `x.y` / `x.y.z`）。
- **每插件独立可回收加载上下文**：[PluginLoadContext.cs](src/ForkPlus/UI/Plugins/PluginLoadContext.cs) 为每个插件目录创建自己的 `AssemblyLoadContext`（`isCollectible: true`）——两个插件各带一份不同版本的同一依赖时同名程序集各加载各的、互不打架；契约（`ForkPlus.Plugins.Abstractions`）、共享视图组件（`ForkPlus.Plugins.Ui`）与 Avalonia / SkiaSharp 等则显式复用宿主默认上下文实例，保证类型身份统一。
- **偏好设置 → 插件页新增两列**：「插件版本」与「最低支持主软件版本」（取自清单，缺失显示 `—`）；加载失败 / 不兼容条目单独展示原因。[PluginsUserControl.axaml.cs](src/ForkPlus/UI/UserControls/Preferences/PluginsUserControl.axaml.cs)
- **内置插件可卸载**：图片对比（`forkplus.image`）与 Hex 对比（`forkplus.hex`）自本版起与第三方插件一视同仁，可勾选卸载，卸载后从插件仓下载对应单插件包即可重装。
- **安装器同时支持合集包与单插件包**：[PluginPackageInstaller.cs](src/ForkPlus/UI/Plugins/PluginPackageInstaller.cs) 统一按「含 `plugin.json` 的插件目录」识别（顶层 `plugins/` 下的各子目录，或已剥离到插件目录根），逐个做兼容校验后整目录复制到 `plugins/<程序集名>/`；宿主共享程序集跳过不覆盖。

### 变更

- **卸载改为整目录递归删除**：[PluginUninstaller.cs](src/ForkPlus/UI/Plugins/PluginUninstaller.cs) 不再逐个删除 DLL 及同名附属文件，而是删除插件整个目录——私有依赖、原生库、清单一次性清理干净。文件被占用（Windows 上已加载的 DLL）时登记整目录待删，本次重载跳过、下次启动清理。
- **旧版平铺插件布局一次性迁移**：[PluginLayoutMigration.cs](src/ForkPlus/UI/Plugins/PluginLayoutMigration.cs) 检测到 `plugins/` 根目录存在 `*.dll`（旧版布局）即清空整个目录，并在主窗口显示后弹窗告知用户需从插件仓 1.2.0 重新安装。新布局下 DLL 都在子目录内，故该检测天然幂等、无需落库标记。
- **内置 Image / Hex 按新目录规范分发**：构建期拷贝目标由「DLL 平铺到 `plugins/`」改为「DLL + `plugin.json` 落到 `plugins/<程序集名>/`」（[ForkPlus.csproj](src/ForkPlus/ForkPlus.csproj) 的 `CopyDiffViewPlugins` / `PublishDiffViewPlugins`，测试工程同口径）。

### 兼容性

- 升级到 5.1.0 后，旧版（≤ 5.0.7）插件**不再兼容**：首次启动会被清理，请前往 [ForkPlus-Plugins Releases](https://github.com/hebin123456/ForkPlus-Plugins/releases) 下载 **1.2.0** 的插件包（合集包 `ForkPlus-Plugins-1.2.0-<平台>.zip` 或单插件包 `ForkPlus-Plugins-<名称>-1.0.0-<平台>.zip`），在「偏好设置 → 插件」页安装。

## v5.0.7

> 贮藏（Stash）右键菜单新增**「另存为补丁」**：此前贮藏只能应用 / 重命名 / 删除，想把某个贮藏留存或分享给别人时无处下手；本版可将其直接导出为 `.patch` 文件，交互与工作区「另存为补丁」一致。同时修掉一处漏网文案——删除远端分支时状态栏的 `Deleting 'xxx'...` 一直是硬编码英文，未走多语言。应用版本号升至 5.0.7。

### 新增

- **贮藏另存为补丁（侧边栏 + 修订列表两处右键菜单）**：对单个贮藏执行「Save as Patch…」，选保存路径后生成补丁文件。
  - 导出命令 [ExportStashPatchGitCommand.cs](src/ForkPlus/Git/Commands/ExportStashPatchGitCommand.cs) 用 `git stash show -p --binary` 生成差异。带 `--binary` 是为了让二进制改动完整写入补丁，否则会退化成 `Binary files differ`、补丁无法应用。
  - 贮藏若在保存时勾选了「包含未跟踪文件」（stash 会有第三个父提交），会自动加 `--include-untracked`（git 2.32+）一并导出；**老版本 git 不认该选项时自动降级**为仅导出已跟踪改动，不会因此失败。
  - 交互命令 [SaveStashAsPatchCommand.cs](src/ForkPlus/UI/Commands/SaveStashAsPatchCommand.cs) 复用工作区「另存为补丁」的既有链路：系统保存对话框选路径 → 模态进度弹窗 → 后台线程生成并写盘 → 出错弹 `ErrorWindow`，并记录 `RecentPatchDirectory` 供下次默认目录。生成过程放在后台线程，避免大贮藏冻结界面。
  - 菜单项文案 `Save as Patch '{0}'...` 已补齐 7 个语言包（英文走内置回退）。

### 修复

- **删除远端分支状态栏文案未国际化**：[RemoveRemoteBranchWindow.axaml.cs](src/ForkPlus/UI/Dialogs/RemoveRemoteBranchWindow.axaml.cs) 里进度状态直接硬编码英文 `"Deleting '" + name + "'..."`，切到中文等语言时仍显示英文。改为经 `PreferencesLocalization.FormatCurrent("Deleting '{0}'...", ...)` 取值（该键在各语言包中本就存在），界面语言一致。

### 构建

- 新增的两个生产类型已登记进 [SourceFileCoverageManifest.cs](src/ForkPlus.Tests/SourceFileCoverageManifest.cs) 与 [ClassCoverageManifest.cs](src/ForkPlus.Tests/ClassCoverageManifest.cs)——仓库的覆盖率清单守卫要求每个生产源文件 / 类型都有登记项，漏登记会在 CI 直接红灯（本次即由该守卫在首次构建中拦下）。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.0.7-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.0.7-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.0.7-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.0.7-macos-arm64.zip` |

## v5.0.6

> 修复 **Windows 上自动更新「Download 按钮点了没反应」**：点下去界面闪一下（进度面板出现又消失）就回到原样，既没有进度也没有报错。根因是拼给 updater 子进程的命令行里，`--install-dir` 的值以反斜杠结尾（Windows 的 `AppContext.BaseDirectory` 必然如此），按 Windows 命令行规则把结束引号转义掉了，连带吞掉后面的 `--restart-command` 整段——updater 参数解析失败，在连进度管道之前就以退出码 1 退出、一条消息都不发；主窗口又把这种"无消息早退"当成用户取消静静复位。本版修掉这条链路。应用版本号升至 5.0.6。

### 修复

- **Windows 自动更新点击无反应（Download 按钮"闪一下、原地踏步"）**：
  - 根因一（命令行引号）：[AutoUpdateRunner.cs](src/ForkPlus/AutoUpdateRunner.cs) 拼 `--install-dir "…\"` 时未处理**结尾反斜杠**。Windows 命令行解析规则（`CommandLineToArgvW`）下，引号内**紧邻结束引号的 `\` 会转义该引号**，于是 `"C:\Users\…\ForkPlus\"` 的结束引号被吃掉，` --restart-command "…\ForkPlus.exe"` 整段被吞进 `--install-dir` 的值里；updater 侧 `UpdateOptions.Parse` 随后读到无法识别的参数（`ForkPlus.exe` 路径）→ 返回 `null` → 打用法页并以**退出码 1** 退出。而参数解析失败发生在**连接进度管道之前**，所以主程序连一条 `error:` 消息都收不到。
    - 修正：拼命令行时把**结尾连续的 `\` 翻倍**（值本身不变，只让结束引号能被正确识别）。无结尾反斜杠的值（Linux/macOS 路径、`ForkPlus.exe` 自身路径）输出与修复前逐字节一致。
  - 根因二（静默复位）：[UpdateAvailableWindow.axaml.cs](src/ForkPlus/UI/Dialogs/UpdateAvailableWindow.axaml.cs) 在 updater 进程退出时，只要没收到过 `error:` 消息就按"用户取消"处理，静默恢复结果区——于是"更新失败"在用户眼里就是"没反应"。
    - 修正：读 updater **退出码**区分（0 成功 / 130 取消 / 1 失败），非用户主动取消且非 0 时在 Footer 状态区展示「更新失败：updater exited unexpectedly (code 1)」，与手动「检查更新」窗口里"重置此版本"流的处理口径一致。
- **影响范围**：仅 Windows。Linux/macOS 的 `AppContext.BaseDirectory` 以 `/` 结尾，`/` 不参与引号转义，故此前一直正常（CI 测试也跑在 Linux，所以此前未暴露）。手动「检查更新 → 重置此版本」走同一套命令行拼装，在 Windows 上同样受损（它早已会报 `code 1`），本版一并修好。

### 构建

- **回归测试**：[UpdateAvailableWindowTests](src/ForkPlus.Tests/UpdateAvailableWindowTests.cs) 新增三组用例，锁定这条链路且不依赖 Windows：
  - 用 `CommandLineToArgvW` 规则自行切分 `BuildArguments` 产出的命令行，断言 `--install-dir` / `--restart-command` 等键值在 **Windows 语义**下原样还原、且不产生多余 token（Linux 上 `ProcessStartInfo.Arguments` 走另一套更宽松的切分，不写这套断言就测不出 Windows 才会中招的参数被吞）；
  - 断言无结尾反斜杠的取值输出不变（修复不误伤 Linux/macOS 路径）；
  - 用"起进程即退出码 1、从不连管道"的桩 updater 复现静默早退，断言窗口必须报错而非静默复位。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.0.6-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.0.6-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.0.6-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.0.6-macos-arm64.zip` |

## v5.0.5

> 让「文本文件」也能命中对比视图插件：此前宿主只对**二进制**差异查询插件路由，`.json` / `.dbc` / `.cer` 这类纯文本文件固定走内置文本编辑器，插件即使声明了扩展名也不会被调用。本版在文本分支接入插件路由（仅「用户绑定」或「精确扩展名声明」命中时接管，通配兜底不参与），并把非图片二进制的字节供给阈值由 50MB 提到 100MB。应用版本号升至 5.0.5。

### 改进

- **文本差异接入对比视图插件**：宿主此前按 git 给出的文件类型分流，`Diff.FileType.Text` 直接交给内置文本编辑器，从不查询插件——结构化数据（`.json` / `.yaml` / `.toml`）、字幕（`.srt` / `.vtt` / `.ass`）、SVG、DBC 等文本类插件即使声明了扩展名也不会被使用（`DiffViewPluginRegistry.Resolve` 只在二进制分支被调用，用户扩展名绑定同样不生效）。
  - 修正：新增 `DiffViewPluginRegistry.ResolveClaimed`（路由顺序「用户绑定 > 精确扩展名」，**不走 `*` 通配兜底**）；文本分支在无人显式认领时仍用内置文本编辑器，一旦被认领则由 `FileDiffControl` / `CommitFileDiffControl` 经 `TryShowClaimedPluginDiffView` 后台加载两侧字节（staged 取目标 blob、否则读工作区；纯新增 / 纯删除的一侧留空），再转交 `PluginDiffViewControl` 渲染。
  - 之所以排除通配兜底：内置 Hex 插件以 `*` 兜底所有未知类型，若允许通配参与文本路由，会把所有未被专属插件认领的文本文件从文本视图抢走。
- **非图片二进制字节供给阈值 50MB → 100MB**：`MaxHexDiffSize` 同时是非图片二进制（压缩包 / Office / PDF 等）插件视图的字节供给开关，提升到 100MB 后，常见压缩包不再因超限而整侧「内容不可用」。
- **本地化**：7 种界面语言新增 `Loading content for '{0}'`（文本差异转交插件时的加载提示）。

### 文档

- **用户手册更新至 v5.0.5**：全部章节版本号更新；第 26 章「对比视图插件机制」补充「文本差异的插件接管」规则（用户绑定 / 精确扩展名命中，通配兜底不参与）。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.0.5-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.0.5-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.0.5-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.0.5-macos-arm64.zip` |

## v5.0.4

> 修复对比视图插件加载的热修复：v5.0.3 四平台发布包均未包含 `plugins/` 目录，导致宿主启动后一个插件都加载不到（偏好设置 → 插件页为空）；同时修复从 ForkPlus-Plugins 安装的第三方插件因契约程序集版本漂移而无法被识别的问题。应用版本号升至 5.0.4。

### 修复

- **内置插件漏发**：v5.0.3 的发布包里没有 `plugins/` 目录，内置的图片对比（`ForkPlus.Plugins.Image`）与 Hex 对比（`ForkPlus.Plugins.Hex`）两个插件 DLL 均未被分发。宿主启动时从可执行文件旁的 `plugins/` 动态加载插件，目录不存在即注册 0 个插件——表现为「一个插件都显示不出来」。
  - 根因：[ForkPlus.csproj](src/ForkPlus/ForkPlus.csproj) 的插件拷贝目标只按 RID 子目录（如 `bin/Release/net10.0/win-x64/`）查找插件 DLL，而插件是类库工程、产物实际落在无 RID 的 `bin/Release/net10.0/` 根目录，导致 `Exists` 守卫恒为 false、`Copy` 空转，`publish/` 里既无 `plugins/` 目录也无插件 DLL，且构建全程不报错、静默漏发。
  - 修正：拷贝目标改为「先查 RID 路径，不存在则回退到根目录」，两类构建布局都能正确收集；该问题与平台无关，四平台一并修复。
- **插件仓插件识别不出来**：从 ForkPlus-Plugins Releases 安装的插件（v1.0.7 及更早）在偏好设置 → 插件页里一个都不显示，且不报错——内置的图片/Hex 插件却正常。
  - 根因：插件仓 CI 用发布版本号做 `VERSION` 环境变量，而 MSBuild 会把它读作 `Version` 属性，连带把插件编译时引用的契约程序集 `ForkPlus.Plugins.Abstractions` 的 AssemblyVersion 抬到 `1.0.7.0`；宿主进程内加载的是 `1.0.0.0`。.NET 默认绑定要求「已加载版本 ≥ 请求版本」，请求版本更高时绑定直接失败，插件的 `IDiffViewPlugin` 类型因而加载不了（类型加载失败不进入「加载失败」列表，所以既看不见插件、也没有任何错误提示）。
  - 修正（两处配合）：宿主 [DiffViewPluginLoader.cs](src/ForkPlus/UI/Plugins/DiffViewPluginLoader.cs) 的程序集解析钩子在默认绑定失败时，回退到进程内已加载的同名程序集，复用宿主同一份类型身份——**已发布的 v1.0.7 旧插件包无需重装即可被识别**；插件仓 v1.0.8 起把契约的 AssemblyVersion 钉死为 `1.0.0.0`，并给 CI 版本变量改名以从源头消除版本漂移。

### 构建

- **发布门禁**：CI 的 `Verify critical outputs` 步骤新增断言，`plugins/ForkPlus.Plugins.Image.dll` 与 `plugins/ForkPlus.Plugins.Hex.dll` 必须存在于发布目录，缺失即红灯——同类漏发回归不再静默通过构建。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.0.4-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.0.4-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.0.4-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.0.4-macos-arm64.zip` |

## v5.0.3

> 插件体系三项增强：插件支持多语言（宿主把当前界面语言下发给插件，缺省英文）；偏好设置 → 插件页新增「安装插件...」，可直接安装插件压缩包（zip）；新增「卸载选中」支持批量卸载第三方插件，内置的图片/Hex 两个插件受保护不可卸载。应用版本号升至 5.0.3。

### 新增

- **插件多语言**：宿主把当前界面语言 code 下发给插件（`PluginEnvironment.CurrentLanguage`，缺省英文），插件可实现 `IPluginMetadata.GetDisplayName(language)` / `GetDescription(language)` 提供本地化名称与描述；语言切换时宿主广播 `PluginEnvironment.LanguageChanged`，插件可订阅刷新资源。内置的图片对比、Hex 对比插件已提供 8 种界面语言的名称与描述。
- **插件压缩包安装**：偏好设置 → 插件页新增「安装插件...」按钮，选择从 ForkPlus-Plugins Releases 下载的插件 zip 后，自动解压、剥离顶层 `plugins/` 目录并平铺安装到程序旁的 `plugins/`，随后重新加载——无需手工解压、无需重启。安装时跳过包内宿主共享程序集（契约、共享视图组件、Avalonia 等），避免旧版本覆盖宿主。
- **批量卸载插件**：偏好设置 → 插件页新增勾选框、「全选」与「卸载选中」按钮，可一次卸载多个第三方插件（删除其 DLL 与同名附属文件），卸载前弹出确认。**内置的图片对比、Hex 对比插件受保护，不可卸载**；卸载时若文件被占用（Windows 下已加载的 DLL），自动延迟到下次启动完成删除。

### 改进

- **插件加载容错**：插件目录中的非托管依赖 DLL（如官方插件包内的原生 `pdfium.dll`）不再被记入「加载失败」列表，避免安装官方插件包后插件页出现噪声条目。

### 文档

- **用户手册更新至 v5.0.3**：全部章节版本号更新为 v5.0.3，总览新增 v5.0.3 更新条目；第 21 章「偏好设置」与第 26 章「对比视图插件机制」补充压缩包安装与批量卸载说明；偏好设置各标签页插图按最新界面重新生成（插件页展示「安装插件...」「卸载选中」等新控件）；并修复内置插件表格在窄屏（手机版）下被长内容撑开页面的布局问题（固定列宽 + 长词换行）。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.0.3-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.0.3-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.0.3-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.0.3-macos-arm64.zip` |

## v5.0.2

> 补齐对比视图插件的「发现」入口：新手引导向导新增「对比视图插件」步骤（步骤总数 12 → 13），介绍插件化架构与偏好设置 → 插件页；偏好设置 → 插件页新增超链接，直达 ForkPlus-Plugins 的 Releases 页面下载最新插件。应用版本号升至 5.0.2。

### 新增

- **新手引导新增「对比视图插件」步骤**：向导在「随心定制」与「结束」之间插入一步，介绍对比视图插件化（图片/Hex 对比为独立插件 DLL，启动时从 `plugins/` 动态加载）、偏好设置 → 插件页的查看/启禁用/重新加载，以及到插件发布页下载更多插件；配示意卡片（插件 ID + 版本 + 启用开关）。步骤总数 12 → 13，全部文案随 8 种界面语言发布。
- **偏好设置 → 插件页新增插件下载超链接**：在「重新加载插件」「打开插件目录」旁新增超链接按钮，直达 `ForkPlus-Plugins` 的 Releases 页面（`https://github.com/hebin123456/ForkPlus-Plugins/releases`），一键获取最新插件。

### 文档

- **用户手册更新至 v5.0.2**：总览新增 v5.0.2 更新条目；第 1 章「新手引导」更新为 13 步并补充插件步骤；第 21 章「偏好设置」与第 26 章「对比视图插件机制」补充插件下载入口说明。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.0.2-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.0.2-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.0.2-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.0.2-macos-arm64.zip` |

## v5.0.1

> 新增「插件管理器」：偏好设置新增「插件」页，集中展示每个对比视图插件的名称、版本号、描述、匹配扩展名与优先级，可即时启用/禁用并「重新加载插件」——放入或删除插件 DLL 后无需重启 ForkPlus 即可生效。内置的图片对比与 Hex 对比插件版本号定为 1.0.0，并补充中文名称与描述（插件元数据国际化留待后续版本）。应用版本号升至 5.0.1。

### 新增

- **插件管理器（偏好设置 → 插件）**：新增「插件」标签页，列出全部已注册的对比视图插件（按优先级）与加载失败的 DLL；每项展示**名称、版本号、描述、匹配扩展名、优先级**，并提供启用/禁用开关与「重新加载插件」「打开插件目录」按钮。
- **启用/禁用即时生效并持久化**：禁用只把插件排除出对比路由，插件条目与元数据仍保留、可随时恢复；禁用列表持久化到设置（`DisabledDiffViewPlugins`），跨会话保持。
- **重新加载插件（无需重启）**：`DiffViewPluginLoader.Reload()` 重建注册表并重新扫描 `plugins/` 目录，新增/删除插件立即生效；用户绑定与禁用状态跨重载保持。
- **插件元数据契约 `IPluginMetadata`**：插件可实现该接口提供 `Version` / `DisplayName` / `Description`；未实现的插件由宿主回退到显示名翻译 + 程序集版本 + 空描述，不强制第三方改造。
- **内置插件补元数据**：图片对比插件（`forkplus.image`）与 Hex 对比插件（`forkplus.hex`）版本号均为 **1.0.0**，并附中文名称与描述。

### 改进

- **插件加载失败不再连坐**：单个 DLL 加载/实例化失败时在插件页单独标记（含失败原因），不影响其他插件与启动流程。
- **「插件」标签页国际化**：补全各语言包中「Plugins」译文（English 为源语言无需额外条目；简体中文「插件」、繁體中文「外掛」、日本語「プラグイン」、한국어「플러그인」、Français「Extensions」、Deutsch「Erweiterungen」、Español「Complementos」），切换界面语言后标签页标题即时本地化。

### 文档

- **用户手册第 21 章补齐设置页逐页截图**：新增「各标签页一览」，为通用以外的 8 个设置标签页（提交 / AI 增强 / Git / 凭据 / 集成 / 自定义命令 / 导入导出 / 插件）各配一张简体中文界面截图，并统一标签页清单（补上「凭据」页、修正「AI 增强」命名）。

### 测试

- `ClassCoverageManifest` / `SourceFileCoverageManifest` 登记新增类型与源文件；偏好设置端到端用例更新为 9 个标签页并断言「插件」页标题。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.0.1-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.0.1-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.0.1-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.0.1-macos-arm64.zip` |

## v5.0.0

> 对比视图重构为插件化架构：图片对比与 Hex 对比拆分为独立的插件 DLL，由主程序在启动时从 `plugins/` 目录动态加载——不重新编译主程序即可增删对比视图插件。内置两个插件（图片对比 + Hex 对比兜底），对比行为与 v4.3.2 保持一致。应用版本号升至 5.0.0。

### 新增

- **对比视图插件化（独立 DLL + 动态加载）**：新增契约工程 `ForkPlus.Plugins.Abstractions`（`IDiffViewPlugin` / `IDiffView` / `IDiffViewHost` / `DiffViewContext` 等类型）——插件不感知 Git 领域类型与主工程，一切宿主能力（本地化、设置、剪贴板、LFS smudge、保存对话框、文件图标）经 `PluginEnvironment` / `IDiffViewHost` 桥接注入。主程序启动时经 `DiffViewPluginLoader` 扫描 `plugins/` 目录，一个 DLL 一个插件，无需重新编译主程序即可放入第三方插件随读随用。
- **内置图片对比插件（`forkplus.image`）**：图片 / GIF / 动图对比视图（并排 / 滑动 / 洋葱皮 / Hex 四模式，含动图播放、像素差异高亮、缩放平移与 LFS smudge），声明 `.bmp/.gif/.png/.jpg/.jpeg/.ico/.tga/.webp` 扩展名，优先级 100。
- **内置 Hex 对比插件（`forkplus.hex`）**：二进制文件的通配兜底——任何未被专属插件认领的文件类型都由它接管：默认 side-by-side 文件卡片（图标 + 扩展名 + 大小 + LFS 徽章），宿主预载字节（≤50MB）时可切换 Hex 对比；不加载该 DLL 时同样显示文件卡片视图。
- **插件路由与用户绑定**：`DiffViewPluginRegistry` 按「用户绑定 > 精确扩展名 > 通配兜底」路由文件到插件；用户可把任意扩展名绑定到指定插件（`BindExtension`），第三方插件以更高优先级或用户绑定即可覆盖内置插件。
- **共享组件层（`ForkPlus.Plugins.Ui`）**：文件卡片面板（`BinaryContentPanel`）、回退面板（`DiffFallbackPanel`）、Hex 编辑内核（`HexDiffUserControl` / `HexEditor`）、动图播放组件等由图片插件与 Hex 插件共用，不再复制两份代码。

### 内部重构

- 宿主侧二进制对比分发改挂 `PluginDiffViewControl`，内部经注册表路由挂载插件视图；原 `BinaryDiffUserControl` 领域装配逻辑压平为 `DiffSideContent`（路径 + 懒加载字节 + LFS 引用）下发给插件。行为与 v4.3.2 一致：图片走图片对比器，其余二进制走 Hex 对比器（文件卡片 + Hex 切换）。

### 测试

- 新增 `ForkPlus.Plugins.Tests`：插件契约测试（扩展名表 / 优先级 / 通配兜底声明）、查看器注册表路由测试（动图优先于静态图、无字节走文件卡片兜底）、Hex 格式化与尺寸格式化测试；E2E 二进制对比用例（`E2e09` / `BinaryDiffLargeFileEndToEndTests` 等）更新为按插件路由断言（`HexDiffView` 兜底 + 插件 DLL 拷贝到测试输出 `plugins/` 目录经 `HeadlessAppBootstrap` 动态加载）。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-5.0.0-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-5.0.0-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-5.0.0-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-5.0.0-macos-arm64.zip` |

## v4.3.2

> 图片对比视图支持直接播放动图：GIF / 动态 WebP / APNG 在并排视图中按帧自动播放，不再只显示首帧；每列图片区域底部居中悬浮播放控制条，提供播放/暂停、上一帧/下一帧、播放速度（0.5×/1×/2×）与帧序号；动图关闭像素差异高亮，切视图/换文件自动暂停并释放帧内存。应用版本号升至 4.3.2。

### 新增

- **动图直接播放（GIF / 动态 WebP / APNG）**：新增 `AnimatedImage` 用 SkiaSharp 的 `SKCodec` 统一解码三种容器的帧序列（Avalonia 自身的 `Bitmap` 只能解首帧）——按顺序把各帧解码进同一块像素缓冲（GIF 增量帧依赖前一帧）再转成逐帧位图，帧时长做下限归一并保留循环次数；帧数（>120）或总像素（宽 × 高 × 帧数 > 1600 万）超阈值时整体放弃、回退为静态首帧，避免内存爆掉。新增 `AnimatedImagePlayer` 承载每张动图独立的播放状态与当前帧，用 `DispatcherTimer` 按当前帧时长（除以播放速度）驱动帧切换并支持有限循环（播完停在末帧），速度夹取在 0.25×–4×；`ZoomPanImageControl` 接入播放器后按当前帧渲染，并排视图的原静态图路径保持不变。
- **动图播放控制条**：新增 `AnimatedImagePlaybackBar`（代码构建），悬浮在并排视图各列图片区域底部居中，仅该侧为动图时显示：播放/暂停、上一帧/下一帧、速度下拉（0.5×/1×/2×）与帧序号（如 1/2）。`BinaryContentUserControl` 在装载内容时优先探测动图——是动图则装配播放器与控制条并自动播放，否则走静态图路径；切到滑动/洋葱皮/Hex 视图或换文件时暂停播放并释放帧内存，返回并排视图再恢复。控制条提示文案随 8 种界面语言发布。
- **动图关闭像素差异高亮**：`ImageData.IsAnimated` 标记动图，`BinaryDiffUserControl` 据此在任一侧为动图时不生成差异掩码（`GetDiffImage` 返回 null），`ZoomPanImageControl` 侧也不再叠加掩码——GIF 逐帧差异无意义。

### 测试

- 新增 `ImageAnimationTests`：`AnimatedImage.TryDecode` 解内联 2 帧 GIF 得帧数/时长/循环（loop=0 无限）与静态 PNG 返回 null；构造器帧时长下限归一与负数循环归零；`AnimatedImagePlayer` 播放/暂停、逐帧步进（含环绕）、有限循环播完停止、速度上下限夹取；`AnimatedImagePlaybackBar` 按钮驱动播放器与帧序号刷新；`BinaryContentUserControl` 装载 GIF 显示控制条并自动播放、换静态图隐藏并摘除播放器；`ImageData.IsAnimated` 供关闭差异高亮。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.3.2-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.3.2-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.3.2-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.3.2-macos-arm64.zip` |

## v4.3.1

> 图片对比视图支持放大查看：并排 / 滑动 / 洋葱皮三种模式可在图片区域滚轮缩放、放大超出可视区域后按住拖动平移；并排左右两栏与各模式共享同一缩放与位置，两张图尺寸不一致时按中心点对齐同步平移；只要缩放不为 100%，对比视图中间偏下就会悬浮出现「还原大小 (N%)」按钮，一键回到贴合视图的初始状态。应用版本号升至 4.3.1。

### 新增

- **图片对比放大查看（滚轮缩放 + 拖动平移 + 还原大小）**：新增 `ImageZoomState` 承载共享缩放状态与布局数学——`FitScale` 复刻原 Viewbox「不放大超过原始像素」的首屏贴合行为，目标矩形按归一化中心点计算（尺寸不同的两张图也能对齐同一图像位置），`ZoomAt` 保证指针下的图像位置缩放前后不动，`PanTo` 按指针位移换算并钳制在图像边界内（不拖出留白）。并排视图的原 `Viewbox` 替换为可缩放/平移的 `ZoomPanImageControl`，滑动 / 洋葱皮的 `OverlayImageControl` 同步支持；四个视图共用同一个 `ImageZoomState` 实例，故左右两栏、各模式之间天然同步，切换模式也保持同一缩放与位置。缩放比例非 100% 时，对比视图中间偏下悬浮出现「还原大小 (N%)」半透明胶囊按钮（对齐冲突页合并按钮的居中悬浮位置，而非塞进底部视图模式工具条；文案含动态百分比，随 8 种界面语言发布），点击即回到 100% 初始状态（一处还原、各视图同步还原）；Hex 视图不参与图片缩放，选中 Hex 时该按钮隐藏。切换对比文件时也自动回到初始缩放，避免沿用上一个文件的缩放。
- **滚轮归属修正（缩放优先于滚动页面）**：`ScrollViewerWheelFix` / `TouchpadAwareScrollViewer` 均在 Tunnel 阶段先于图片控件收到滚轮，原先会拦截为滚动页面。现按命中元素向上查找最近的 `IZoomableImage`，命中可缩放图片时不拦截，滚轮归图片控件做缩放；图片未装配时（不可缩放）仍回落为滚动页面。

### 测试

- 新增 `ImageZoomStateTests`：`FitScale` 贴合/不上采样与退化输入、`ComputeDstRect` 居中与归一化中心点、`ZoomAt` 指针锚点保持与缩放上下限钳制、`ClampCenter` 边界夹取、`PanTo` 位移换算与边缘钳制、`Reset`/`Set` 的通知语义（同值不通知、越界钳制）、共享状态下不同尺寸图片在视口中心对应同一归一化图像坐标（中心点对齐）。
- 新增 `ImageZoomPanUiTests`（headless）：`ZoomPanImageControl` / `OverlayImageControl` 的 `IsZoomable` 判定、装配层把同一 `ImageZoomState` 注入并排左右两栏与滑动/洋葱皮四视图、缩放后「还原大小 (N%)」按钮出现且点击后共享状态回到初始；并断言按钮悬浮在图片区域内（水平居中、位于底部工具条之上）、Hex 模式下隐藏、切回并排后重新出现。
- 手册插图截图用例新增 `09-image-zoom-reset.png`（放大后对比视图中间偏下悬浮出现「还原大小 (200%)」按钮），并入既有 ch-07 用例。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.3.1-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.3.1-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.3.1-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.3.1-macos-arm64.zip` |

## v4.3.0

> 新增新手引导（Getting Started）：首次启动自动弹出 12 步分步向导，覆盖核心区域（工具栏/分支侧栏/提交历史与 Diff/提交变更）与进阶功能（git mm 工作流/仓库树图/仓库统计/Reflog 时间轴/解决冲突/主题与语言定制），帮助菜单可随时重看，8 语言国际化；修复删除远端弹窗图标与文字挤在一起的问题。应用版本号升至 4.3.0。

### 新增

- **新手引导（Getting Started，首启自动弹出 + 帮助菜单随时重看）**：首次启动自动弹出 12 步分步向导——欢迎、工具栏、分支侧栏、提交历史与 Diff、提交变更、git mm 工作流、仓库树图、仓库统计、Reflog 时间轴、解决冲突、随心定制（主题/语言/标签布局）、结束。每步配示意图（mock 复用真实界面画刷与既有词条）：git mm 步骤展示主/子仓列表与 Sync 按钮，树图步骤展示面积块拼图，统计步骤展示语言行数图例，Reflog 步骤展示时间轨道圆点，冲突步骤展示冲突标记与 Resolve 按钮，定制步骤展示主题色板、语言与标签位置选项。完成判定：走完或跳过均算完成（`OnboardingCompleted` 持久化到 settings.json），且置位在弹窗之前——弹窗期间崩溃/断电不会陷入每次启动重弹；帮助菜单 "Getting Started"（快捷键说明之上）可随时重看，重看不重置完成标志。全部文案随 en / zh-Hans / zh-Hant / de-DE / es-ES / fr-FR / ja-JP / ko-KR 8 种语言发布（新增 28 个翻译键，"Repository Treemap"/"Repository Statistics" 等复用既有词条）。
- **测试覆盖**：新增 `OnboardingManagerTests`——首启弹窗并置位持久化（settings.json 落盘复核）、已完成幂等不弹、弹窗异常整体吞掉不影响置位（启动路径装饰性功能不影响主流程）、12 步翻页与本地化按钮（Back/Next/Finish/Skip）、headless 看门狗兜底关闭回归（CI 全新 runner 首开 MainWindow 必触发首启弹窗，模态无人关闭死锁整分片——防线与 ReleaseNotesWindow 同款，3s 宽限 + Run 收尾 immediate 兜底关闭）。

### 修复

- **删除远端弹窗（RemoveRemoteWindow）图标与文字挤在一起**：根 Grid 缺少 RowDefinitions，基类标题区（固定 Row 0/Col 1）、内容文本与命令预览（`previewRow = RowDefinitions.Count = 0`）全部叠在第 0 行互相重叠；且第 0 列宽为 `Auto` 而非 80，logo 图标（64×64，RowSpan 2）与远端名文本同列重叠。按其他弹窗通用布局规范修复（对齐 ChangeRemoteTrackingWindow 等）：80px logo 列 + 标题行/内容行分离，内容移至 Row 1/Col 1 并改为 "Remote:" 标签 + 远端名的两列布局；顺带移除从未赋值、且与基类 `DescriptionTextBlock` 属性重名（隐藏基类成员隐患）的死控件。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.3.0-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.3.0-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.3.0-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.3.0-macos-arm64.zip` |

## v4.2.1

> 新增仓库健康检查窗口（分支/提交/大文件多分区概览，删除分支带二次确认与受保护分支拦截）；提交预览区重做（折叠头与摘要行左对齐、SHA 与提交说明同行对齐、SHA 可点击打开变更详情面板）；Reflog 表头对齐与跳转确认弹窗压窗修复；丢弃更改改用专用确认窗口；新增"重开已关闭标签页"（Ctrl+Shift+T）。应用版本号升至 4.2.1。

### 新增

- **仓库健康检查窗口（Repository Health）**：菜单位于"基准测试"之上（QuickLaunch 同步顺序）。独立窗口定宽 900，内容分区（已合并分支、未推送提交、分支独有提交、仓库大文件等）以 Expander 折叠展示，横向 100% 铺满窗口（根因：Avalonia Fluent Expander 默认 ControlTheme 设 `HorizontalAlignment="Left"` 且 MinHeight=48，分区收缩成"又大又窄"——5 个分区显式 Stretch + 分区 Grid 化后铺满）。支持勾选批量清理：删除分支前弹二次确认（列所选分支名，超 15 个截断），受保护分支（RepositorySettings.ProtectedBranches，源大小写不敏感、容忍 `refs/heads/` 前缀与通配）经专用确认窗口拦截。新增 Git 命令层：`GetMergedBranchesGitCommand` / `GetBranchUnpushedCommitsGitCommand` / `GetBranchUniqueCommitsGitCommand` / `GetBiggestBlobsGitCommand`；删除分支二次确认文案随 8 语言发布。
- **丢弃更改专用确认窗口（DiscardChangesWindow）**：丢弃更改（含子模块）由原 MessageBox 确认升级为专用窗口——子模块与普通文件分组列表、路径列表带滚动、超 200 条截断显示 "and {0} more"，确认后走原执行链路；行为与原 MessageBox 一致（确认才丢弃，取消不动）。
- **重开已关闭标签页（Reopen Closed Tab，Ctrl+Shift+T）**：浏览器/IDE 习惯键位，按最近关闭顺序重开仓库标签（TabManager 维护已关闭标签路径栈）；原"新建标签"的 Ctrl+Shift+T 键位改至 Ctrl+Shift+G。

### 修复

- **提交预览区 v3（Pull 拉取预览 / Push 强推覆盖预览 / Reset 丢失提交预览三处共用）**：折叠头"Show commits"与摘要行同左缘（原套用 DiffListExpanderStyle，其头模板固定 [33px 箭头列 + 10px 边距]，相对摘要行右移 43px 显靠右——改为局部扁平折叠头，透明底无边框、内容 x=0 起步）；展开行 SHA 与提交说明同行对齐（原 SHA 用 Consolas、说明用 UI 字体，两字体行高/基线不同导致同行歪斜——改同字体同字号后垂直居中即对齐）；列表限高 220 滚动，宿主弹窗不再被长列表撑高。测试钩子（CommitsExpander / CommitsItemsControl / SummaryTextBlock）保持不变。
- **预览行 SHA 改超链接，点击打开变更详情**：显示用短 SHA（%h），样式为链接（强调色 + 下划线 + 手型）；`GetCommitsBetweenGitCommand` 同时取 `%H` 完整 SHA 随行携带，点击经 ShowRevisionInSeparateWindowCommand 打开 RevisionDetailsWindow 变更详情面板；完整 SHA 缺失（如测试自构造）或宿主未注入仓库控件时点击不动作。
- **Reflog 表头与列表行对齐**：Reflog 窗口表头列随列表行容器几何实时校准（LayoutUpdated 比对已实现行原点/宽度，差值回写表头 Margin），滚动条出现/消失不再错位。
- **Reflog"跳转到此提交"确认弹窗压窗**：从非模态 Reflog 窗口弹确认框时，确认框显式归属 Reflog 窗口（`SetOwnerCompat`）；此前 ForkPlusDialogWindow 构造默认把 owner 登记为主窗口，确认关闭后主窗口跳到最前把 Reflog 窗口压到下面。
- **健康检查删除分支二次确认的弹窗归属**：同款 owner 修复，确认框归属健康检查窗口而非主窗口。
- **健康检查删除分支后三区联动刷新**：删除成功后按分支引用从陈旧/已合并/分叉三区同步移除（陈旧区含全部本地分支、与另两区天然重叠，原先只清当前分区会"这边删了那边还在"），并同步概览关注项计数、空态文案与删除按钮可见性。不走删除后立即重算（RepositoryData 快照由仓库监听异步刷新，立即重算会读到旧引用反而把已删分支渲染回来），窗口重开时自然全量重算。

### 测试

- 新增：RepositoryHealthWindowTests（窗口定宽/分区铺满收敛断言）、RepositoryHealthDeleteConfirmTests（删除二次确认取消不删）、ReflogTimelineWindowTests（含表头对齐断言）、ReflogJumpDialogModalCloseTests（跳转确认弹窗关闭不压窗）、CommitsPreviewSectionTests（命令层 FullSha=rev-parse 断言 + Pull/Push 预览 UI）、ResetBranchLoseCommitsPreviewTests、DiscardChangesWindowTests、ProtectedBranchesTests、GetBiggestBlobsGitCommandTests、KeyboardShortcutsWindowReflectionTests 等。

### 平台构建

| 平台 | RID | 包名 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.2.1-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.2.1-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.2.1-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.2.1-macos-arm64.zip` |

## v4.2.0

> 主窗口仓库标签条布局支持顶部/左侧/右侧三种摆放（VSCode 式垂直标签，可拖拽调宽、可收拢，设置持久化）；Push / Pull / Track / Git Flow 等分支下拉框弹层新增搜索框，输入即过滤、键盘可导航；修复提交详情文本无法拖选复制、分支下拉框过滤残影与搜索框焦点被抢；主菜单弹层位置微调；应用版本号升至 4.2.0。

### 新增

- **主窗口仓库标签条布局（顶部/左侧/右侧）**：新增 `TabBarLayout` 设置（settings.json，缺省 Top = 保持旧版水平标签），菜单栏"切换主题"下方与工具栏 Appearance 下拉同步提供"标签布局"二级菜单（顶部/左侧/右侧，勾选态随切换即时重建同步）；左侧/右侧为 VSCode 式垂直标签条——标签行改整行卡片样式（圆角四角、行高随内容），"+"按钮沉底、标签列表可滚动；分隔线上悬浮收拢/展开切换按钮（箭头方向随布局与收拢态切换，收拢后仅剩展开条）；GridSplitter 拖拽调宽（钳制 120–600px），收拢态与展开宽度均持久化（`TabStripWidth` / `TabStripCollapsed`，旧 settings.json 缺失回落默认 220 / 展开）；实现与既有 `SwitchRevisionListOrientationCommand` 同模式（`SwitchTabBarLayoutCommand` + `NotificationCenter.TabBarLayoutChanged` 事件，写设置 → 广播 → 立即应用）；"Tab Layout" / "Top" / "Left" / "Right" 词条补齐 8 语言翻译。
- **分支下拉框搜索过滤（ComboBoxSearch 附加行为）**：Push / Pull / 变更远程跟踪（Track）/ 创建 Worktree / Git Flow 开始与完成（feature / hotfix / release）弹窗及工具栏引用下拉的分支 ComboBox，弹层顶部新增搜索框——打开下拉自动缓存当前列表快照并聚焦搜索框；输入按项文本（Name / ShortName / Title / FullReference 属性或字符串本体，OrdinalIgnoreCase 包含匹配）实时过滤（空文本分隔项在过滤期间一律隐藏）；↑/↓ 在当前可见项中移动选中、Enter 选中并关闭、Escape 先清空搜索词再关闭；关闭 / 清空时原样恢复列表与选中项，外部（对话框 code-behind）更换 ItemsSource 的既有流程（Push 窗口 "Custom..." 交互、Pull 窗口异步刷新）联动刷新缓存不被破坏。XAML 上 `controls:ComboBoxSearch.IsEnabled="True"` 即启用，弹层搜索框由 `.searchable` 类按需显示，未启用的 ComboBox 行为不变。

### 修复

- **提交详情（所有提交 → 提交 tab）Subject / Description 等文本无法拖选复制**：三层叠加根因缺一不可——① 全局选区画笔样式选择器写的是 `Selector="SelectableTextBlock"`，而 Avalonia 类型选择器是精确类型匹配（与 WPF"类型选择器匹配派生类"语义不同），应用内全部可选中文本是 ForkPlus 派生类 → 9/19 补的选区画笔样式从未生效（选中无高亮不可见），改 `:is(SelectableTextBlock)`（IsAssignableFrom 语义，基类 + 派生类全匹配）；② Background=null 时命中测试只认字形像素，行间留白 / 字后空白 / 控件边距全部穿透，按下落到下层 ScrollContentPresenter 被吃掉，OnPointerPressed 永不触发 → 拖选从未启动，样式补 Background=Transparent（透明填充参与命中测试，整个控件区域可起选，无视觉副作用）；③ 新增回归测试 `RevisionSummaryDragSelectionTests` 走真实输入管线（RawPointerEventArgs + 真实命中测试 + 事件路由）复现"按下点命中 ScrollContentPresenter、SelectionStart=End=0"并锁定三层修复。
- **分支下拉框过滤残影（Push 窗口等）**：显式 `VirtualizingStackPanel`（WPF 迁移残留）在搜索过滤每次击键更换 ItemsSource 时存在容器回收缺陷——被过滤掉的选中 / 聚焦容器不被正常回收，残影叠在搜索结果上；移除并回归主题默认 StackPanel（分支列表量级数百项内全量物化无性能问题），Push / Pull / Track / 创建 Worktree / 工具栏引用下拉一并清理。新增 `PushWindowSearchGhostTests` 残影回归测试。
- **下拉搜索框输入一个字符后焦点被抢、无法继续输入**：过滤刷新（ItemsSource 被替换）触发 ComboBox 内部 TryFocusSelectedItem 把焦点投回选中项容器，搜索框失焦；ComboBoxSearch 行为在过滤后把焦点归还搜索框。新增 `ComboBoxSearchFocusTests` 回归测试锁定"过滤后焦点必须在搜索框上"。
- **主菜单弹层位置微调**：菜单栏下拉弹层相对按钮再左移 8px、上移 10px，视觉对齐 WPF 原版。
- **测试覆盖：自动检查更新弹窗模态关闭**：新增 `UpdateAvailableWindowModalCloseTests`，按生产时序复现（后台线程 Dispatcher.Invoke 经模态 ShowDialog shim 打开 UpdateAvailableWindow），在模态 frame 内点 Footer Cancel（"稍后"）→ 断言窗口关闭且模态调用返回；补齐既有 UpdateAvailableWindowTests 仅覆盖非模态 `window.Show()` 路径、从未覆盖模态 shim 的盲区。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.2.0-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.2.0-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.2.0-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.2.0-macos-arm64.zip` |

## v4.1.6

> 完善远程交互与合并冲突相关的用户手册；删除远端弹窗补全 Git 命令预览；用户手册新增二分查找、快速启动、文件树导出与外部比对、Git Mm 空提交、子仓标签拖拽等此前未覆盖的功能章节；应用版本号升至 4.1.6。

### 新增

- **用户手册（docs/manual）功能全覆盖**：在既有 25 章手册基础上，补写了此前未覆盖的功能章节——二分查找（Bisect，好/坏/跳过/中止在通知条操作）、快速启动窗口（Quick Launch，Ctrl+P）、文件树导出与跨版本外部比对（右键选中两个修订 → "Compare File Trees in {工具}"）、Git Mm 上传弹窗的"允许空提交"（`--honor-no-changes`）、Git Mm 子仓库标签页拖拽重排。
- **删除远端弹窗命令预览（RemoveRemoteWindow）**：删除远端改为专用弹窗，展示将要执行的 `git remote remove <name>` 命令预览；通知条/侧边栏触发的删除远端一律经过该弹窗，含 8 语言翻译。

### 变更

- **远程弹窗命令预览排查收口**：逐一核对添加/编辑/删除远端、变更远程跟踪、跟踪远程分支等全部远程相关弹窗的 Git 命令预览可见性，缺失者补全。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.1.6-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.1.6-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.1.6-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.1.6-macos-arm64.zip` |

## v4.1.5

> Git Mm 上传 / 开始 / 同步三个弹窗的"高级选项"展开箭头迁移后固定为 ">" 不翻转，本版补回 Avalonia 的 `:checked` 样式（展开后箭头转为 "v"）并保持三处一致；上传弹窗新增"允许空提交"选项（`--honor-no-changes`，含记住上次勾选与命令预览联动，补齐 8 语言翻译）；应用版本号升至 4.1.5。

### 新增

- **上传弹窗"允许空提交"选项（`--honor-no-changes`，8 语言国际化）**：Git Mm 上传弹窗高级选项区新增"允许空提交 / Allow empty commit"复选框，勾选后 `git mm upload` 命令追加 `--honor-no-changes`；选项状态走既有 DialogOptions 持久化（`upload.honorNoChanges`），并与右侧命令预览实时联动；English / 简体中文 / 繁體中文 / Deutsch / Español / Français / 日本語 / 한국어 8 种语言均已补充翻译词条。

### 修复

- **"高级选项"展开箭头状态不变（上传 / 开始 / 同步三弹窗）**：三个 Git Mm 弹窗各自内联了一份 `GitMmAdvancedOptionsExpanderStyle`（Expander 主题），其中内层 ToggleButton 模板里的箭头 `TextBlock#ArrowText`（初始 ">"）展开时切换为 "v" 的 WPF `ControlTemplate.Triggers` 在 Avalonia 迁移时被丢弃（代码注释已声明），导致高级选项展开后左侧箭头仍显示 ">"。修复：把内层 ToggleButton 拆为独立命名主题 `GitMmAdvancedOptionsHeaderToggleStyle`，并在其内部补回 `:checked` 样式（勾选时箭头文本由 ">" 转为 "v"），三处弹窗统一应用，行为与共享 Expander 主题一致。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.1.5-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.1.5-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.1.5-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.1.5-macos-arm64.zip` |

## v4.1.4

> FileDiff 行间距收紧 + 行密度对齐 WPF 3.13.2（36 行 → 43 行）+ FileDiff 大区域拖选界面失控弹跳/首次拖选冻结 + AI 窗口 WebView2 用户数据目录重定向 + Commit 消息组件样式对齐 + 可搜索远端分组子菜单（"检查远端同步状态"/"跟踪"）系列修复：v4.1.2 修"左右视图行不对齐"时，因全局 CJK 回退字体 Noto Sans CJK SC 垂直度量偏宽（1.448em，Windows DWrite 下实测 1.619em），含中文文件的行自然高超出默认行槽，行高同步器被迫把全部行槽抬到 CJK 自然行高，行间距明显变宽。本版从根因治理（两步）：内嵌 CJK 字体度量收紧到 1.16em + CodeEditor/HexEditor 显式 LineHeightFactor=1.0，行间距恢复且行密度（同视口可见行数）与 WPF 3.13.2 完全一致；左右行对齐、行号基线对齐全部保持不变。另修复 FileDiff 大区域从下往上拖选（准备暂存）时视口逐事件"居中跳变"最终弹跳到文档顶部、以及悬浮按钮首次构建时拖选选区冻结在两行的问题，修复 Windows 上打开 AI 辅助开发 / AI 解释窗口在程序目录释放 WebView2 用户数据目录的问题，并将 Commit 消息组件样式与 WPF 3.13.2 对齐；同时修复"检查远端同步状态"/"跟踪"右键二级菜单点搜索框整个菜单直接消失、子菜单滚动条拉不动且一点列表框就消失、展示所有分支的弹框宽度偏宽、子菜单搜索框无法获得焦点无法输入的问题。

### 修复

- **"检查远端同步状态"/"跟踪"子菜单：点一下搜索框，右键菜单直接消失**：搜索框行的 MenuItem 是"叶子"（Items.Count==0）且 StaysOpenOnClick=true，但 WPF→Avalonia 兼容层（MenuExtensions）的三个叶子点击关闭入口（AttachCloseOnLeafClick 闭包、MenuItem_CloseOwningMenuOnClick、ContextMenu_PointerReleasedCloseLeafItem）此前不看 StaysOpenOnClick，一律关整个 ContextMenu——而 Avalonia 的 DefaultMenuInteractionHandler.PointerReleased 会把 MenuItem.Header 里的 TextBox 点击当叶子项点击 RaiseClick（WPF 里 TextBox 吞掉鼠标事件不会走到这）。三处关闭入口统一补上 !StaysOpenOnClick 判断（对齐 Avalonia 原生 Click(item) 语义），搜索框行/禁用状态行等"点了不该关"的叶子保持菜单打开。新增守卫测试 `SearchableSubmenuInteractionTests`（生产同构装配：SetItems 生产入口 + AttachSubmenuDragCaptureGuard 生产入口 + SubmenuOpened 聚焦钩子）：点击搜索框菜单保持打开、拖拽子菜单滚动条全程滚动生效、输入过滤匹配项可见、焦点被抢后守卫归还搜索框。
- **"检查远端同步状态"/"跟踪"子菜单：滚动条拉不动、一点列表框就消失**：Avalonia DefaultMenuInteractionHandler.PointerMoved 内部有个 HACK——按住的指针不在菜单项边界内就 Capture(null) 强制松开捕获；子菜单弹层（PopupRoot）与父菜单行跨坐标系，滚动条 Thumb 拖拽的首个 Move 必被误判"越界"，捕获被掐断 → 滚动条拉不动（headless 实测：按下 captured=Thumb，一次 Move 后 captured=空，滚动停在第一步）；此后指针带键滑出弹层，子菜单还会因 PointerExited 延时自关——用户看到"一点就消失"。修复：新增 MenuExtensions.AttachSubmenuDragCaptureGuard，挂在分组 MenuItem（bubble 路径先于 ContextMenu 层的交互处理器），拖拽进行中（指针已被本子菜单内滚动条 Thumb 或搜索框 TextBox 捕获）时标记 PointerMoved 已处理；Thumb/TextBox 自身的拖拽处理在事件源处先于守卫执行不受影响，未按下时无捕获、悬停高亮等常规菜单行为也不受影响。"检查远端同步状态"与"跟踪"两处分组菜单均走同一工厂（CreateSearchableRemoteGroupMenuItem）一并修复。
- **"检查远端同步状态"/"跟踪"子菜单：弹框宽度偏宽、搜索框与弹框宽度不和谐、行右侧大片留白**：默认叶子行模板为图标列 + 手势列 + 两个 20px 箭头/快捷键槽位预留约 90px 行铬——搜索框只按自身 MinWidth 渲染（不跟随弹层宽度，视觉上明显窄于弹框），且包着搜索框的行把整个弹层反向撑到"搜索框宽 + 90px"，分支行右侧出现大片留白。修复分两步：先收敛搜索框 MinWidth（220 → 160 → 200），再为搜索框行引入专用主题 `SearchableSubmenuSearchRowMenuItem`（实例级 Theme 覆盖隐式 MenuItem 主题，仅影响本行）：去掉全部槽位、Header 水平铺满整行——搜索框宽度跟随弹层宽度（≈弹框宽减两侧 ~16px 边距），弹层宽度回归由最宽分支行内容驱动（不再为搜索框行多付 ~90px）。焦点守卫、StaysOpenOnClick 防关闭、拖拽捕获守卫等既有机制全部不动。新增守护测试：搜索框铺满所在行、搜索行与分支行等宽、长分支名驱动弹层宽度、搜索框与弹层内容区宽度差 ≤20px。
- **"检查远端同步状态"/"跟踪"子菜单：搜索框无法获得焦点、无法输入（真实 Windows）**：真实桌面实测（SendInput 完整复刻用户流：右键 → 悬停展开 → 键入 → 点击 → 再键入）定位到两条抢焦点路径：(A) 子菜单展开时 MenuBase 自动把焦点给第一个子项——正是搜索框所在行 MenuItem——压掉了 SubmenuOpened 后投递的 searchBox.Focus()；(B) 点击搜索框时 DefaultMenuInteractionHandler.PointerPressed 又把焦点抢给被按的行。键盘输入经主窗口原生焦点路由到共享 FocusManager 的逻辑焦点元素，焦点停在行 MenuItem 上时按键全部落空。叠加陷阱：MenuItem 类处理器把 GotFocus 标记 Handled，普通事件订阅永远收不到该事件（实测行 IsFocused=True 而 GotFocus 订阅零触发）。修复：新增 MenuExtensions.AttachSearchBoxFocusGuard，在搜索框行上以 handledEventsToo 订阅 GotFocus，一旦焦点落入行（含被抢场景）即投递 Background 回调把焦点归还搜索框；"检查远端同步状态"与"跟踪"两处分组菜单均走同一工厂（CreateSearchableRemoteGroupMenuItem）一并修复。真实 Windows 桌面验证：悬停展开 → 搜索框 IsFocused=True、键入 'a' 文本落框、点击搜索框 → 守卫归还焦点、再键入 'b' → 文本='ab'。新增守卫测试（模拟抢焦点后守卫归还）。
- **FileDiff 大区域从下往上拖选（准备暂存）时界面失控弹跳上滚到顶部**：两个叠加缺陷在 `CodeEditor` 层修复。缺陷一（弹跳）：AvaloniaEdit 的 `SelectionMouseHandler` 在 PointerPressed 处理末尾把 `e.Handled` 置 true，CodeEditor 用普通事件订阅挂的"拖选期间抑制 caret 跟随滚动"处理器（订阅晚于包内处理器、且未带 handledEventsToo）从未被触发——拖选期间每次指针移动 caret 变更都触发 `ScrollTo(line, column)` 的"caret 行居中"语义（差超视口 30% 即跳到居中），从下往上拖选时视口逐事件跳升上百像素，指针越过视口上缘后一路弹跳到文档顶部。修复：按下/抬起/移动改用 `AddHandler + handledEventsToo` 挂接（按下走 Tunnel 先于包内处理器完成置位；抬起走 Bubble 晚于包内处理器执行，保证包内 ExtendSelectionOnMouseUp 的 caret 移动仍处于抑制中，抬起本身不再触发居中跳变），移动走 Tunnel 兜底重新置位（捕获中途被夺走又恢复的场景）。缺陷二（首次拖选冻结在两行）：差异视图悬浮 Stage/Discard 按钮首次构建时 `WpfCompat.AdornerLayer` 把窗口内容树整棵摘下重挂，摘除瞬间 Avalonia 将指针捕获挪到最近仍在树的祖先元素（`Pointer.OnCaptureDetached`），拖选的 move/Release 从此不再路由进 TextArea——选区冻结且 Release 收不到、抑制标志悬挂。修复：`PointerCaptureLost` 改按 Direct 路由策略挂接（该事件在 Avalonia 12 注册为 Direct，Bubble 策略处理器收不到）并记录拖选指针，编辑器重挂回可视树时（与摘除同一次同步调用内）若捕获仍空或停在祖先上立即取回，被无关元素（弹窗等）正当持有时不抢。新增守卫测试 `DragSelectAutoScrollProbeTests`：headless 真实鼠标事件两轮从下往上拖选（首轮即触发悬浮按钮/内容树重建），断言单步滚动不超行步进（≤40px，居中跳变约 ±190px）、越过顶部后只按行步进不弹到文档顶部、选区按预期扩展、抑制标志抬起后复位。
- **FileDiff 行间距过宽 + 同区域行数比 WPF 3.13.2 少约 16%（实测 36 行 vs 43 行）**：AvaloniaEdit 行槽高 = max(行自然高, 默认行高 × LineHeightFactor)，两个叠加原因分两步修复。第一步（行间距）：v4.1.2 时含中文的行自然高（Win 21.05px / Linux 18.82px@13px）超默认行槽，SideBySideLineHeightSynchronizer 为保左右对齐把两侧全部行槽统一抬到 CJK 自然高 → 含中文文件行间距过宽；根因是全局回退 Noto Sans CJK SC 垂直度量 1.448em，本版把内嵌子集（Regular + Bold）垂直度量统一收紧（hhea / OS/2 win / OS/2 typo 三处一致）——Linux（FreeType/hhea）、Windows（DirectWrite）、macOS（CoreText）无论读哪张表都收敛到同一行高。第二步（行密度，"36 行 vs 43 行"根因）：AvaloniaEdit 默认 LineHeightFactor=1.16（VS 编辑器风格）把行槽在自然行高之上再放大 16%（Consolas@13 下 15.22 → 17.66px），而 WPF AvalonEdit 行槽就是自然行高 → 同视口可见行数少 16%；CodeEditor / HexEditor 构造显式置 LineHeightFactor=1.0，行槽 = ASCII 自然高（≈15.22px@Win / 15.13px@Linux），行密度与 WPF 3.13.2 一致。第二步联动：默认行槽变矮后 CJK 度量从第一步的 1.25em 再收紧到 1.16em（CJK 自然高 15.08px@13px ≤ 新行槽；否则行高同步器会把含中文文件全部行槽抬到 16.25px，比 WPF 宽 7%）。汉字墨迹（0.88em 上 / 0.12em 下）完整落在新度量内不裁字；33739 个字形中仅 9 个竖排标点（U+3031-3035、U+FFE8）越界且横排文本不使用。行高同步器保留为异常字体度量下的对齐安全网，正常字体下不再抬高行距。新增 / 强化守卫测试：CJK 字体度量不超 factor=1.0 行槽（行间距不回弹）、DefaultLineHeight == ASCII 自然行高（行密度守卫，回归"36 行"症状时在此红）、纯 ASCII 文件 factor 保持 1.0、CJK 混排左右行像素对齐、滚轮后滚动条 thumb 跟随；另修正 DiffEditorScrollExtentProbeTests 期望值按真实渲染行数计算（50 次 AppendLine 实际渲染 51 行——末尾 \n 的幽灵空行，WPF AvalonEdit 同样渲染；此前仅靠浮点舍入误差惊险通过，行高变为二进制可精确表示后翻红）。
- **Windows 上 AI 辅助开发 / AI 解释窗口在程序目录释放 WebView2 目录**：Windows 平台 NativeWebView 的引擎就是真 WebView2（Edge 运行时），此前从未配置用户数据目录——传给 EnsureCoreWebView2Async 的"环境"在兼容层里是空壳（参数无人消费），WebView2 运行时对未打包 Win32 应用回落默认位置 = exe 同级 "<exe名>.WebView2"，每次打开 AI 窗口都在程序目录落目录。修复：WebView2Stub 在创建原生控件时订阅官方 EnvironmentRequested 事件（适配器创建前触发，时序必然覆盖）把 UserDataFolder 固定到 ForkData\WebView2（与降级前 WPF 原版环境参数同位，%LOCALAPPDATA%/ForkPlusData 之下）；非 Windows 平台事件参数类型不同（WPE/WebKitGTK/WKWebView），模式匹配不命中即无副作用。新增守卫测试：重定向契约（args 赋值后必须指向 ForkData\WebView2）+ 用户可见行为（用户数据目录不得与程序目录同树）。
- **Commit 消息组件样式与 WPF 3.13.2 对齐**：三处差异逐一核对修复。清除按钮（ClearCommitMessageButton）的 X 由两条斜线 Line 绘制（12x12 内 3→9），迁移时漏掉 WPF 原版的圆头线帽（StrokeStartLineCap/StrokeEndLineCap=Round），Avalonia 用等价单一属性 StrokeLineCap=Round 补齐（Avalonia Shape 线帽一次设置两端生效，与 WPF 两端 Round 视觉效果一致）。Commit 按钮（CommitButton）垂直 Padding 由 10,0 改回 WPF 原版 10,2（按钮文字上下留白）。其余组件已逐项比对一致无需改动：CommitPlaceholderTextBox（Medium/14px、"3,3,0,0" 圆角、占位 13px Normal）、CommitDescriptionTextBox（Consolas/13px、Padding 4,4,4,2、GuideLine 与占位 Segoe UI）、CommitButtonVisibleDropdownStyle 与 CommitDropDownButtonStyle 的角半径/边框/阴影/箭头/状态色均与 WPF 原版一致。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.1.4-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.1.4-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.1.4-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.1.4-macos-arm64.zip` |

## v4.1.2

> 凭据链路系列修复 + 另存为补丁后台进度化 + FileDiff SideBySide 严格对齐系列 + 一批 WPF→Avalonia 迁移遗留 UI 修复：credential.usehttppath=true（git mm workspace 常见配置）下明明凭据管理器里有凭据还是反复弹窗；git mm 自有询问变体解析失败；"记住密码"勾选后仍反复询问；另存为补丁内容多时界面卡住；带 "\ No newline at end of file" 的 diff 左右错位一行；CJK 行高差导致左右视图行不对齐；loading 环形动画转不起来；滑块把手钉死不动；行号与代码垂直错位；二进制差异高亮像素只显示一侧。

### 新增

- **另存为补丁进度弹窗（PatchProgressWindow）**：补丁生成（逐文件拼 `git diff --binary`）移出 UI 线程后台执行，新增进度弹窗实时显示已处理/总文件数与当前文件路径，`CreatePatchGitCommand` 增加 progress 回调（Action<已处理数, 总数>），内容多的补丁不再卡住整个界面；失败在弹窗内提示，完成后自动落盘。
- **8 语言国际化**：凭据弹窗描述改用本地化格式键（"Username for '{0}':" / "Password for '{0}':"，不再直接显示 git 英文原文）、"静默使用已记住的密码（可在偏好设置重新开启询问）"提示、凭据页新静默语义文案（"记住密码"静默复用、关开关忘掉密码恢复询问），覆盖 en / zh-Hans / zh-Hant / de-DE / es-ES / fr-FR / ja-JP / ko-KR 全部 8 种语言。

### 修复

- **credential.usehttppath=true 下反复弹凭据窗（明明凭据管理器里有凭据）**：git 在 `credential.usehttppath=true`（git mm workspace 用户全局配置，多仓库按路径区分凭据）时 get/store/erase 的 stdin 描述带 `path=仓库路径` 行，此前该行落 default 分支被丢弃——只能查 host 级键，而 GCM 在 usehttppath 下按完整路径（`git:https://host/path.git`）存储，永远查不到 → 每次操作都回落 askpass 弹窗。修复为解析并保留 path：查询候选键按 path 级 → user@host 级 → host 级从具体到宽泛命中即返回；写入同时落 path 级（GCM usehttppath 规则——终端里 GCM 也能读到 ForkPlus 存的凭据，双向互通）+ host 级（同 host 其它无 path 上下文静默复用，多仓工作区不每仓各弹一次）；erase 对全部候选键删除，防止失效密码残留在任一键上被反复静默回填（get 命中旧密码 → 永远认证失败）。
- **git mm 自有询问变体解析失败（密码弹窗落兜底分支 → 反复弹、不写记忆）**：git-mm 的 askpass 询问是"小写 + URL 不带引号 + password 变体 userinfo 为空"（`username for https://host/path` / `password for https://@host/path`，生产日志实锤），与 git 标准格式（`Password for 'https://user@host':`）全部不匹配。修复为兼容两代格式（大小写不敏感 + 裸 URL 正则 + 空 userinfo 变体）。
- **"记住密码"勾选后仍反复询问**：凭据弹窗三档记忆语义（预填用户名 / 预填密码 / 静默不弹）收敛为两档——"记住密码"即静默：密码落盘后 credential get / askpass 全链路静默回填、完全不弹窗；偏好设置凭据页开关同步改语义：关 = 忘掉该 host 密码并恢复弹窗（此前仅清标记不恢复弹窗），"对所有主机重新询问" = 忘掉全部密码、保留账号。
- **askpass 单词询问答过又弹标准格式用户名/密码 + 再分别弹一遍用户名和密码**：git mm init/sync 的裸单词询问（"Username" / "Password"）与标准格式询问之间新增会话桥接——同一 git mm 会话内单词询问得到的身份直接复用，不再连环弹窗；Username 弹窗不再显示成密码框（git-mm 经 GIT_ASKPASS 询问时提示误判）；密码框禁止输入中文等非 ASCII 字符（git HTTPS 密码/token 均为可打印 ASCII）。
- **FileDiff SideBySide 带 "\ No newline at end of file" 的块左右错位一行**：该 pragma 行只加在所属一侧（Deleted→左 / Added→右），而 Alignment 空行补偿只按 Deleted/Added 行数差计算、未计入 pragma 行，导致带单侧标记的 diff 左右行数差 1、之后所有行错位一行。修复为 change 块两侧总行数统一按 max(Deleted+pragma, Added+pragma) 对齐，短的一侧在块尾补 Alignment 空行（无 pragma 时与原行为完全等价）；同时修复末行 context 无换行的标记误查 Deleted 位（应查 Context 位）导致 SideBySide/Split 视图静默丢弃该提示。
- **SideBySide 左右视图行不对齐（CJK 行高差）**：全局字体回退 Noto Sans CJK SC 的 CJK 行行槽高比 ASCII 行高约 3.39px，两侧可见行集不同时行高不同、逐行累计后左右错位越来越明显。新增共享最大行高同步器（SideBySideLineHeightSynchronizer）：跟踪两侧可见行的最大自然行高（单调不缩）统一应用到两侧编辑器。
- **SideBySide 左右滚动不对齐系列（水平 extent / 两滚动条末端失步 / Add 场景左侧全空拖右侧不跟随）**：AvaloniaEdit TextView 的水平 extent 只由可见行决定，虚拟化下左右两侧 extent 不一致，拖一侧水平滚动条另一侧到不了/回弹；两侧水平滚动条都拖到末端时因取整差失步。新增 SideBySideExtentSynchronizer 统一对齐，滚动条双轴一次写入（拆两次赋值会触发两次滚动事件造成抖动）；TouchpadAwareScrollViewer 的 `Value = y` 本地值写法与绑定源竞争导致 SideBySide 两滚动条失步，同步修复（改 TemplateBinding 双向绑定）。
- **打开大文件 / 加载 diff 后视口停在文档末尾而非顶部**：v4.1.2 新装的 caret 跟随滚动（拖动选取回弹修复的配套）被程序化文档替换误触发——Text 替换过程 caret 先临时跳到文档末行再回行首，跟随逻辑按"末行"的陈旧请求把视口滚到了底部（500 行文档赋值后 Offset.Y 即等于 maxOffset，打开即看到文档末尾）。修复为程序化文档替换期间挂起一轮跟随（WPF 原版同语义），键盘 / 鼠标移动 caret 的正常跟随不受影响。
- **首次启动"更新内容"弹窗正文无滚动条（超框内容无法拉取）**：主 TextBox 主题模板的内层 ScrollViewer 滚动条可见性被硬编码为 Hidden（迁移自 WPF 的 PART_ContentHost），弹窗 XAML 上写的 `ScrollViewer.VerticalScrollBarVisibility="Auto"` 被彻底无视——正文超过文本框高度（360px）时既无滚动条也无法拉取。修复为模板 TemplateBinding 到 TextBox 的 ScrollViewer.* 附加属性（默认仍 Hidden，未显式设置的输入框行为不变），同款写法的"检查更新 / 有新版本"弹窗正文、Tag 详情、自定义命令输出、推送 squash 消息、提交模板/正则多行框等一并恢复超框滚动条。
- **loading 环形动画转不起来 + 刷新按钮与 loading 指示器重叠**：WPF Storyboard 迁移时被注释后 CircularProgressBar spinner 静止。新增 SpinnerBehavior 附加行为复刻追逐动画（纯 Avalonia 渲染时钟），全部 busy 指示器（Issues / PR / 通知中心刷新等）恢复旋转；Issues / PR / 通知中心的刷新按钮与 loading 指示器同 cell 初始都可见导致一直重叠，改为互斥驱动；通知中心的 OnVisualParentChanged WPF 框架回调迁移遗漏同步补齐。
- **滑块把手钉死不动**：WPF Slider 会在代码后台把 Minimum/Maximum/Value 推给 Track，Avalonia 12 不推送——迁移时模板绑定丢失导致拖动滑块时值正常变化但中间把手不动；RepeatButton 部件名同步按 Avalonia 12 命名改回（PART_DecreaseButton/PART_IncreaseButton），点击轨道跳跃定位恢复接线。
- **列表 item 高亮全宽出血**：WPF 隐式 ListBox 样式给所有列表挂 ItemContainerStyle（item 高亮左右内缩 4px + 圆角），迁移时该 Setter 被当"WPF 专有属性"删除且未补回 Avalonia 等价物 ItemContainerTheme → 活动管理器作业列表、仓库列表、外部工具列表等未显式指定 item 主题的列表回落 FluentTheme 默认模板。补回。
- **行号与代码细微垂直错位（全部编辑器视图）**：行号此前画在行槽顶而非与代码文本基线对齐，行号整体比代码行偏高。Diff / Merge / ClearType / CodeEditor 四处行号边距统一改基线对齐（GetLineTextBaselineY）。
- **展开全部代码后拖动选取区域界面回弹**：AvaloniaEdit 12.0.0 的选区渲染缺陷，CodeEditor 侧规避修复。
- **二进制差异"高亮像素"只显示一侧**：差异掩码此前只传右侧（new），左图（old）高亮不显示（含本地 LFS 缓存路径）；单边展示（对侧无图/二进制）同样把掩码传给可见侧。
- **"重置此版本"流三处边角（v4.1.1 收尾）**：用户主动取消重置（Footer Cancel → runner.Cancel）恢复窗口常态；确认弹窗泵 dispatcher 期间在途检查结果到达不再被 `_resetInProgress` 压制丢失（检查完成后正确展示）；updater 起进程即崩/早退不发 error 管道消息时也能正确报错并恢复可重试。
- **暂存操作进行中提交标题/描述输入框被禁用 + 提交区域跟着 FileDiff 刷新而刷新**：暂存（stage/unstage）与提交消息编辑无关，不再禁用输入框；列表数据签名不变时跳过提交区域整体刷新（此前点一个文件 diff 刷新一次、提交区输入跟着丢焦点）；"+N/-N" 统计重算期间不再闪空（requestId 已提供并发保护，无需先清空）。
- **仓库设置页暴露未就绪的 Lean Branching 入口**：工具栏菜单已于先前版本整块移除，设置页残留开关同步隐藏。
- **测试覆盖**：新增 7 个 SideBySide 对齐/滚动同步回归测试文件（VisualPatch pragma 对齐 / 多 chunk 对齐 / 水平同步 / HBar 末端同步 / Add 场景左侧空复现 / 滚动压力 / 综合回归），凭据侧补 usehttppath 键构造、git-mm 变体解析、静默回填、开关忘密码等单元与 E2E 断言。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.1.2-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.1.2-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.1.2-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.1.2-macos-arm64.zip` |

## v4.1.1

> 升级区域新增"重置此版本"入口：版本偶尔会坏掉（升级中断/文件缺失/损坏）又无新版本可用时，不再需要手动删包重装——在"检查更新"窗口点"重置此版本"，先确认重置当前版本（重新从 GitHub 拉当前版本安装包解压替换本地安装），再二次确认是否同时重置设置，随后走 v4.1.0 的完整替换链路（下载 → 解压 → 关闭应用 → 备份替换安装目录 → 自动重启）就地修复当前版本。

### 新增

- **"重置此版本"就地修复入口（升级区域）**：在"检查更新"弹窗（UpdateCheckWindow）底部新增"重置此版本"超链接入口。点击后两次确认：① 确认重置当前版本（弹窗提示"当前版本 {0} 将从 GitHub 重新下载并替换本地安装"，含警告图标 + Reset/Cancel）；② 二次确认是否同时重置设置（弹窗提示"重置设置将把所有偏好（仓库、外观、语言等）恢复为默认值，且无法撤销"，提供"重置设置"/"保留设置"两个选择）。确认后按当前版本号 + 当前平台构造 GitHub 规则直链（`releases/download/v{版本}/ForkPlus-{版本}-{平台}.zip`），复用 AutoUpdater 子进程完成 下载 → 解压 → 等待退出 → 备份替换 → 自动重启 全链路，交互与 v4.1.0 的自动更新流同款（进度面板 + Footer Cancel 复用为"取消下载"，失败走 Footer 状态区错误展示，waiting-exit 后应用自动关闭交由 updater 替换重启）。任一步确认取消即中止，不启动重置流。重置进行中隐藏入口防重入；取消/失败/早退时恢复窗口常态（检查已完成回结果区、被中止则重新发起检查）允许重试或关闭。
- **可选的重置设置语义（--reset-settings / --settings-file）**：仅当用户在二次确认中选择"重置设置"时，updater 附加设置重置语义——文件替换成功后删除主程序设置文件（`App.ForkDirectoryPath/settings.json`）；更新失败路径（下载/解压/回滚）设置必须原样保留，best effort 删除（主程序退出后短暂占用窗口极小，失败吞异常不阻断重启）。主程序生产路径显式传 `--settings-file`（`AutoUpdateRunner.CreateForVersionReset(resetSettings)`）；未传时 updater 按约定位置（`LocalApplicationData/ForkPlus/settings.json`）推导兜底。选"保留设置"则照常重置当前版本、设置文件不动。
- **8 语言国际化**：新增"Reset this version"、"The current version {0} will be re-downloaded from GitHub and will replace your local installation."、"Reset settings?"、"Resetting your settings will restore all preferences..."、"Reset settings"、"Keep settings"、"Reset"/"Cancel" 等翻译键（en / zh-Hans / zh-Hant / de-DE / es-ES / fr-FR / ja-JP / ko-KR 全部 8 种语言）。
- **测试覆盖（v4.1.1 重置流 E2E + 单元）**：新增 `UpdateCheckWindowResetTests`——真实拉起 updater 子进程对本地桩服务器跑重置全链路五条路径：① 确认重置 + 重置设置（两次确认 → runner 带 --reset-settings/--settings-file 启动 → 全链路成功后 settings.json 被删除、安装目录被新包替换、退出码 0）；② 确认重置 + 保留设置（runner 不带重置设置参数 → 设置文件原样保留、安装目录被替换）；③ 第一次确认取消（不启动重置流、下载面板不出现、runner 工厂不被调用）；④ 二次确认取消（等价"保留设置"）；⑤ 下载失败（Footer 状态区"更新失败：{原因}"、窗口恢复可重试、设置文件保留、退出码 1）。AutoUpdater 侧补充 `--reset-settings`/`--settings-file` 命令行解析与 `DeleteSettingsFile` 单元用例（删除成功 / 文件不存在幂等 / best effort 吞异常）。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.1.1-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.1.1-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.1.1-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.1.1-macos-arm64.zip` |

## v4.1.0

> 自动更新全链路（AutoUpdater.exe 子进程）+ 下载进度条可随时取消 + 首次启动新版本"更新内容"弹窗：此前检测到更新只能弹窗提示、点下载按钮跳浏览器手动装；现在点击下载按钮即自动下载 GitHub 最新对应平台包（进度条 + 随时取消）→ 解压 → 关闭应用 → 备份替换安装目录 → 自动重启回到新版本，升级全程不再离开应用。

### 新增

- **自动更新子进程 ForkPlus.AutoUpdater.exe（下载 → 解压 → 替换 → 重启全链路）**：新增独立工程 `ForkPlus.AutoUpdater`（纯后台进程，无 UI、无 Avalonia 依赖，随四平台包一并分发）。主程序侧新增 `AutoUpdateRunner`：把安装目录里的 updater 复制到临时目录再拉起（updater 要替换安装目录，不能锁住自身）；点击"下载"按钮后不再开浏览器，而是解析当前平台的 zip 直链（优先 GitHub API 返回的平台资产直链，资产缺失时按版本号+平台构造规则下载地址）交给 updater 自动完成：下载 → 解压（兼容单根目录/平铺两种 zip 形态）→ 等主进程退出 → 旧安装目录整体移入备份目录 → 新文件就位 → 重启主程序。替换失败自动回滚（备份目录原样移回，安装目录不留半新半旧态）；zip 直链解析不出或本地缺少 updater 时回退旧的浏览器打开路径。updater 侧含 2 次重试下载、最低字节数校验（防 0 字节/截断包）、安装目录历史残留备份清理。
- **下载进度条 + 随时取消**：下载期间展示实时进度（已收/总字节数、百分比、瞬时速度），任意时刻可点 Cancel 取消（Kill updater 进程、安装目录未动、恢复"结果区"可重试或关闭）；解压及之后的替换阶段不可安全中断，Cancel 按钮自动收起避免出现点了没反应的按钮；收到"等待退出"信号时应用自动关闭交由 updater 完成替换并重启。进度面板与 Footer 按钮完全复用现有弹窗组件框架（ForkPlusDialogWindow）——进度条与"检测更新"弹窗的进行中面板同款（3px 细条 + Accent 色 + 13 号状态文本），取消走 Footer 按钮（语义切为"取消下载"，不关窗），失败走 Footer 状态区错误展示，与全部现有弹窗风格一致。
- **首次启动新版本"更新内容"弹窗（ReleaseNotesWindow）**：首次启动某个新版本（当前版本与设置项 `LastShownReleaseNotesVersion` 记录不一致）时，自动弹出该版本的更新内容——数据来自随安装包分发的 `Docs/RELEASE_NOTE.md`（新增 `ReleaseNotesProvider` 解析 "## v{版本}" 章节）。关闭后记录版本号，同版本后续启动不再弹；章节缺失同样记录版本（不弹窗也不每次启动重试 IO）。弹窗复用 ForkPlusDialogWindow 组件框架（头部标题 + logo + 单 Close 按钮的 Footer），标题走 "What's New in {0}" 本地化，正文只读文本框与"发现更新"/"检查更新"弹窗的 Release Notes 区同款样式；主窗口 Loaded 后延迟一帧触发，不阻塞启动链路。任何异常吞掉只记日志——启动路径上的装饰性功能不影响主流程。
- **进程间进度管道**：主程序与 updater 之间新增命名管道 IPC（`Fork_Pipe{pid}_Update`）：updater 按阶段上报 `download:已收:总`、`phase:downloading/extracting/waiting-exit/replacing/restarting`、`error:原因` 三类消息；主程序解析后驱动进度条、按钮状态与失败提示。管道连不上时 updater 静默降级（更新照常完成，只是主程序侧无进度显示），不中断更新链路。双方协议格式由 54 个单元测试共同锁定。
- **8 语言国际化**：新增下载/取消/各阶段/失败/更新内容弹窗等翻译键（"Download" 按钮下载中语义、"Cancel download"、"Downloading update..."、"Extracting update..."、"Installing update..."、"Update failed: {0}"、"What's New in {0}"、"Restarting ForkPlus..." 等），覆盖 en / zh-Hans / zh-Hant / de-DE / es-ES / fr-FR / ja-JP / ko-KR 全部 8 种语言。
- **测试覆盖（54 AutoUpdater + 23 ReleaseNotes + 6 更新弹窗 E2E/单元用例）**：AutoUpdater 侧新增 `ForkPlus.AutoUpdaterTests` 工程：管道协议构造/解析（非法输入/段数/数字边界）、命令行解析（全参/乱序/缺参/非法值）、安装器（zip 两形态解压、备份替换、失败回滚完整性、等待进程退出超时、历史残留清理）、下载器（HTTP 桩服务器真实收发：成功/非 200/进度回调/最小字节数校验/取消/重试）。发布说明侧：章节提取（多版本竞争/末版本到 EOF/v 前缀与空格归一/不存在版本）、管理器行为契约（首次弹+记录、同版本幂等不读数据源、缺失不弹但记录、异常吞掉不记录可重试）、弹窗 UI 冒烟（标题本地化/正文入只读框/单 Close 按钮）。更新弹窗 E2E（`UpdateAvailableWindowTests`）：真实拉起 updater 子进程对本地桩服务器跑全链路——成功路径（进度面板切换 → 管道阶段回流 → waiting-exit 触发关闭钩子 → 安装目录被新包整体替换、旧文件移入 backup、退出码 0）、下载中取消（Footer Cancel 语义切"取消下载"不关窗 → Kill updater → 恢复结果区可重试、安装目录未被触碰）、下载失败（重试耗尽 → Footer 状态区"更新失败：{原因}"、窗口保持可重试、退出码 1）；另含 zip 直链解析纯单元（直链透传 / Release 页按版本+平台构造规则地址 / 缺参回退 null 走浏览器）。CI 五分片测试矩阵同步扩容（AutoUpdaterTests 并入 e2e-1 轻量分片，core-a 否定式 filter 同步排除，分片完整性守卫继续有效）；四平台发布包产物清单加入 updater 四件套断言（apphost/dll/runtimeconfig/deps.json），漏发即红灯。headless 看门狗扩展覆盖更新内容弹窗：CI 全新 runner 首个开主窗口的用例必触发"首次启动新版本"弹 ReleaseNotesWindow，模态 ShowDialog 在 headless 下无人点关闭会把 UI 线程死锁、整分片挂死（五分片实证）；看门狗按信息窗同款 3s 宽限语义兜底关闭并捕获正文，另补确定性回归用例（宽限不误关 + Run 收尾关闭 + 正文捕获），CI 分片守卫的预构建输出落盘、失败 tail 出真实错误（MSBuild 错误走 stdout，此前 >/dev/null 静默吞掉无任何线索）。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.1.0-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.1.0-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.1.0-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.1.0-macos-arm64.zip` |

## v4.0.12

> 代码编辑器行号边距致命崩溃修复 + 主题切换错误日志修复 + 二进制文件差异"加载更多"修复 + git mm 输出乱码/自动滚动/同步 OOM 修复 + git mm 0 子仓空状态引导 + 未暂存区上万文件滚动条滑块可拖修复 + gitignore 弹窗预览/滚动条修复 + 仓库状态加载期五弹窗竞态崩溃修复：查看/切换文件时行号边距渲染在视觉行失效期抛 VisualLinesInvalidException 直接杀死进程（AppDomain 致命），每次启动/切主题必刷 "Cannot initialize TextEditorContextMenu style" 空引用错误日志。

### 优化

- **git mm 0 子仓空状态引导 + 三命令按钮状态机**：git mm 刚 init 结束尚未 sync 出子仓时，子仓 tab 区域完全空白且无任何引导；且 Start / Sync / Upload 三按钮始终可点，误点即报错。现在 0 子仓时子仓区域居中显示引导文案"没有子仓，请先点击同步按钮，然后点击开始按钮开启 git mm 开发"（8 语言国际化），三按钮按 git mm 工作区生命周期三态管理：**0 子仓**（刚 init）Start / Upload 禁用、Sync 可用（引导文案的入口）；**有子仓但未 start**（子仓全在 detached HEAD、检测不到本地分支）Sync / Upload 禁用、Start 可用；**已 start**（检测到本地分支）三按钮全部可用；命令运行中（busy）一律全禁用防并发。分支检测依据子仓 `git status -b` 的当前分支（detached HEAD 解析为空），`git mm start` 收尾强制绕过 60s 状态缓存刷新分支，start 后按钮即时解禁。
- **git mm 有子仓但未选中任一子仓时内容区空白引导**：有子仓而当前无选中子仓（列表刚建未选中 / 子仓被筛选入口全部隐藏，SelectedSubrepo==null）时，子仓 tab 内容区完全空白。现在居中显示提示"没有选中子仓显示，请在右上角选中"（8 语言国际化），选中/取消选中时即时显隐。
- **git mm 子仓空状态在取消/重选时状态错乱（"连续两次选择才正常"）**：空状态判定用 `_workspace.SelectedSubrepo == null`，而它在 `SelectionChanged` 分支内部、判定调用之后才被赋值，读到的一直是过期值——取消选中后 `SelectedSubrepo` 未清（空状态不漏显→内容区空白）；重新点选同个子仓时 `SelectedSubrepo` 仍为 null（空状态残留不消失），必须先选另一个子仓才恢复。修复为：①空状态基准改用 `SubreposTabControl.SelectedItem == null`（事件触发时即为"当前实际选中"的 ground-truth）；②`SelectionChanged` 先落定选中/取消选中状态（取消时同步清空 `SelectedSubrepo`）再统一重算按钮与空状态。
- **AI 操作按钮动词未国际化（"🤖 AI Explain" 显示英文）**：`AiActionButton` 点按文案对 "AI {verb}" 硬编码拼接，Explain / Resolve 等动词在非英文界面显示英文。改为对 "AI {verb}" 整体走 `PreferencesLocalization.Current` 翻译（复用既有 "AI Explain" / "AI Resolve" 键），与按钮 ToolTip 口径一致，修复所有语言界面的 AI 按钮文案。
- **"将当前分支重置到修订"对话框的重置类型下拉未国际化**：基类 Loaded 的自动本地化不递归进 ComboBox 未物化的下拉项（关闭态仅物化选中项、下拉弹层按需生成），重置类型的 Soft / Mixed / Hard 与三条说明文案永远是英文。改为构造函数按当前 UI 语言显式翻译下拉项（一次设置，幂等）。
- **所有下拉框弹层相对上方矩形左偏移几个像素**：三套 ComboBox 模板（普通 / 编辑型 / InteractiveRebase）的 `Popup.HorizontalOffset="-8"` 与阴影边框 `ComboboxShadowBorderStyle` 的 `Padding="8,0,8,8"` 是一对 WPF 迁移时的"负偏移补偿"耦合——offset 向左 8px、padding 再消耗 8px，指望抵消后下拉框左缘对齐 ComboBox。但该抵消依赖平台对 Border.Padding 参与弹层内布局的差分行为，Windows 上左侧 8px 补偿未被 padding 抵消，导致下拉弹层恒比上方矩形左移。修复为去掉左/右阴影留白、只保留下侧向下阴影，offset 归零——下拉框左/右缘与 ComboBox 矩形在任意平台都精确对齐。
- **下拉框展开后失焦不自动收起**：ComboBox 弹层未开 light-dismiss，展开后点击弹层外部/窗口失活不会收起。三个弹层模板统一加 `IsLightDismissEnabled="True"`（Avalonia 轻关闭语义，已在 CustomColors 取色器 / 统计引用弹层使用），展开后点外部即关闭，ToggleButton 的 checked 态随 `IsDropDownOpen` 双向绑定同步收起。

### 修复

- **打开/切换文件时代码编辑器行号边距随机崩溃（AppDomain 致命，VisualLinesInvalidException）**：`CodeEditorLineNumberMargin.Render` 在视觉行失效期（文档变更/Redraw() 后、下一轮 Measure 重建前）直接读 `TextView.VisualLines`，AvaloniaEdit 的 getter 在该状态下抛 `VisualLinesInvalidException`；而 Avalonia 渲染管线存在同步提交路径（窗口消息 WndProc → Compositor.Commit → CompositingRenderer.UpdateCore → margin.Render），异常沿调用链上抛到消息循环即进程终止（IsTerminating=True，crash-20260912-103134/-103202 双转储实证）。修复为与 `TextView.Render` 自身及 `ChunkSelectionLayer` 同款 `VisualLinesValid` 防御：视觉行无效期跳过行号绘制（下一帧排版重建后自然恢复），背景与分隔线照常绘制；Diff / Merge 视图行号边距（`DiffLineNumberMargin` / `MergeLineNumberMargin`）存在同因未防护访问，一并加固。
- **每次启动/切主题必刷 "Cannot initialize TextEditorContextMenu style: Object reference not set to an instance of an object"**：WPF 原版 hack 反射查找 PresentationFramework 内部类型 `TextEditorContextMenu+EditorContextMenu`（TextBox 右键默认菜单）并把隐式 ContextMenu 样式补注册到该类型键下；迁移 Avalonia 后 `typeof(TextElement).Assembly` 是 Avalonia.Controls，不存在该 WPF 内部类型，`GetType()` 返回 null 后直接对 null 调 `GetNestedType` → NullReferenceException 被 catch 打 Error 日志，样式注册从未生效。修复为类型不存在时静默跳过（Avalonia 无此内部菜单机制：本工程 TextBox ControlTheme 自带全套模板未设 ContextFlyout，应用内所有 ContextMenu 均为公开类型、直接命中 `{x:Type ContextMenu}` ControlTheme，无需等价注册）；类型存在（假想 WPF 兼容路径）时幂等注册（原版重复 Add 抛 ArgumentException 也会刷日志）。
- **FileDiff 二进制文件"加载更多"点击无效果 + 加载后 offset 列从 00000000 重新计数 + 文案未国际化**：追加段渲染进度变量在异步批处理完成时才推进，重复点击期间旧任务与新 SetContent 竞争使追加被跳过；追加段 hex 格式化总是从 offset 0 起编号，与已渲染前段形成"每段都从 00000000 重新计数"的断号视觉（且选中反推字节区间错位）；按钮与"部分显示"等文案为硬编码中文。修复为渲染进度紧跟 Append 立即推进 + 复用加载取消令牌机制防竞争，`HexFormatter.Format` 增加 startOffset 接续编号（追加段 offset 从前段末尾连续编号），点击后滚动到新段首行给即时视觉反馈；新增 "Load more (+{0} / {1} remaining)" / "Partially shown" 翻译键补齐 8 种语言。
- **活动管理器 git mm 标签页命令输出显示乱码（不可见字符被当乱码输出，ESC 等）**：输出清洗正则只匹配 CSI 转义序列（`ESC[` 开头），git mm 经管道输出的其他 ANSI 序列全部漏网——OSC 标题/超链接序列（`ESC]0;... BEL`）、字符集指定（`ESC(B`）、两字符转义（`ESC7` / `ESC=`）、行内 CR（git 进度条 "45%\r78%\r100%" 重绘）、BEL 响铃等 C0 控制字符与 DEL 均以乱码/豆腐块渲染。修复为完整四类转义序列匹配 + 残余控制字符清洗（保留制表符），git mm 主视图渲染路径与活动管理器视图共用。
- **git mm sync 过程中 OutOfMemoryException 崩溃（伴随 UI freeze）**：`GitRequest.ExecuteLong` 逐行读管道并把 stdout / stderr 全量累积进无上限 StringBuilder、结尾一次性 `ToString()` 物化；git mm sync 遇凭据失败时 AskPass 按子仓库×认证项循环输出（freeze-20260912 转储实证：`System.OutOfMemoryException at StringBuilder.ToString() at GitRequest.ExecuteLong`，日志数小时 GB 级输出）。修复为有界捕获：每管道 4M 字符上限的滚动窗口（超限丢头部保尾部——错误诊断信息集中在尾部，加截断标记），实时 UI 输出回调不受影响；同时给 git mm 输出渲染的 pending 队列加 8000 行上限（洪峰时一次 Flush 渲染数万行导致 UI freeze 6s 无心跳，内存随输出量线性涨）。
- **git mm 命令输出不自动滚动到最新内容**：活动管理器 git-mm 视图的输出编辑器每次刷新整体替换 Text 会重置视口，命令运行中新输出到来用户却停留在旧位置。修复为终端式 stick-to-bottom：更新前视口已在底部附近（或初次显示/从其他视图切回）→ 更新后自动滚到底跟随最新输出；用户上翻查看历史时不打断，滚回底部后恢复跟随。
- **CI 稳定性：二分查找端到端用例在 CI 慢机必然超时未收敛（test only）**：用例以磁盘信号（HEAD/BISECT_LOG 变化）判定时机后立即点击下一轮 Good/Bad 决策，但上一轮 bisect git 命令的收尾管线（post-back → 状态刷新 → 同一 JobQueue 再排 git status 任务）仍在途——JobQueue 无串行约束（任务直接并发跑在线程池），新一轮 git bisect 与在途 git 任务并发操作同一仓库撞 `.git/index.lock`，git 不重试直接失败，HEAD 永不推进，用例 30s 超时断言"二分应收敛"失败（CI 慢机竞态窗口稳定命中，本地快机 git 收尾快于轮询延迟从不复现）。修复为每次驱动 git 的交互前等待 `JobQueue.IsIdle`（含二次 RunJobs 确认，堵 post-back 入队与检查间的微秒间隙），上一轮命令及其触发的全部刷新任务落定后再决策，消除并发窗口；bisect start / Bad / Good / 每轮决策 / reset 五处交互全加固。
- **git ≥2.55 上二分查找收敛后不弹"找到首个坏提交"信息窗 + 端到端用例在 CI 必失败**：git 2.55.0（CI ubuntu-latest 已预装，本地沙箱仍 2.34.1）把 bisect 收敛输出的术语加了单引号——stdout 变为 `<sha> is the first 'bad' commit`、BISECT_LOG 变为 `# first 'bad' commit: [<sha>]`（≤2.54 无引号，git 源码 builtin/bisect.c 实证），而收敛检测、收敛信息窗分流、活动日志着色、E2E 断言四处硬编码旧格式：新版 git 上收敛被当普通成功（信息窗不弹、不着色），CI 用例收敛轮询永远等不到旧格式结论行 30s 超时（连续 3 轮 CI 仅此用例失败、本地 2.34.1 从不复现的根因）。修复为两代格式判定集中到 `BisectGitCommand`（stdout 结论 / BISECT_LOG 结论行 / 结论行指向指定 SHA 三个判定），生产三处（收敛检测、MessageBoxWindow 信息窗分流、GitOutputColorizer 着色）与 E2E 测试四处共用同一口径，新增 24 个纯单元格式兼容用例锁定（两代格式正/负样本 + null/空串边界）。
- **开启 core.fsmonitor 的仓库"丢失变更"：Undo 快照 / stash 创建漏掉被 fsmonitor daemon 漏报的文件（fsmonitor 系列第 7 处）**：`git stash create / push / save`、`git add -f`、`git reset HEAD` 及工作区干净判定（`git status` / `git diff-index`）此前未带 `-c core.fsmonitor=false` 四件套。repo 开启 core.fsmonitor 且 daemon 运行时，stash 计算工作区快照 diff 前先问 daemon"哪些文件脏了"，daemon 的脏文件列表过期漏报（inotify 事件合并 / 守护进程重启窗口期 / index stat 缓存陈旧 / 时序竞争）时，被漏报文件的变更被静默排除出快照 commit。Undo 的 `PreOperationStashSha` 是 discard/stage/unstage/删分支等破坏性操作的前置防线，快照缺文件 → Undo 时 `stash apply` 恢复不回被漏报的那部分工作区变更，被永久丢弃（"丢失变更"）。修复为把上述右链全部切到 `ReliableGitFlags.Prefix`（与 status/diff/add/reset 同源四件套），强制真实 stat + 内容比较；新增回归用例：先经 fsmonitor-aware 命令把 FSMONITOR 扩展 seed 进 index，再用恒报"无变更"的桩脚本使裸 `stash create` 判"干净"，断言快照 commit 必含该文件变更（防丢失契约）。
- **FileDiff 短栏在长栏滚到底后仍能继续下滚（左右不对齐，2026-09-12）**：SideBySide 模式滚动同步原逻辑用 `IsVerticalOffsetWithinDocumentArea` 判断"目标偏移在目标文档区内"才放行——偏长侧（如右侧）滚到偏短侧（如左侧）够不到的位置时直接跳过同步，偏短侧被留在原地且滚动条仍有空余，用户手动还能继续往下滚，两侧视觉"不对齐"。修复为同步时改用新增的 `ClampVerticalOffsetToDocumentArea` 把目标偏移先夹到目标栏自己的文档区（`0 .. extent-viewport`）再滚动：偏短侧被钳到其自身文档末尾"对齐定格"，滚动条随之到顶/到底，不再留可继续下滚的空余；配套新增 `ClampHorizontalOffsetToDocumentArea`（水平同源修复备用），并新增回归用例覆盖钳制语义（超界期望压回自身最大偏移、区内期望原样放行）。
- **仓库刚打开即开"创建分支"等五个对话框随机崩溃（NullReferenceException）**：仓库刚打开、状态刷新（RepositoryStatusUpdate 管线）尚未完成时 `RepositoryStatus` 为 null——此时打开创建分支等窗口（Ctrl+Shift+B / 菜单），`CreateBranchWindow` 构造直呼 `WorkingDirectoryIsDirty` 扩展方法 NRE 崩溃（E2e28 RepoDialogs 实证）；`CheckoutRevision` / `TrackRemoteBranch` / `CheckoutBranch` / `LeanBranchingStart` 四窗同款调用一并暴露。修复为扩展方法收口 null 安全：状态未知按"干净"处理（各窗口只用它决定 stash 提示文案/选项，不涉及写入路径）。
- **未暂存区上万文件时滚动条滑块被压成 1px 无法拖动**：v4.0.9 的滚动条修复为对齐 WPF"thumb 精确反映内容比例"把 Thumb 的 `MinHeight` 显式设为 0 覆盖 Avalonia 内置下限，纯比例缩放下 2 千文件滑块仅 2.0px、2 万+ 文件 1.0px（如未忽略 node_modules 级误选），鼠标无法命中拖动、只能靠滚轮。修复为在比例语义基础上加回 `MinHeight=10` 下限（对齐 Avalonia 内置 thumbMinLength）：任意大列表滑块仍可拖动；10px 远小于曾致"冻住不动"的 18px 下限，几百级长列表（比例滑块约 8px）仅轻微钳到 10px，暂存/取消暂存改变列表长度时 thumb 仍随内容明显移动，不重蹈"冻住不动"覆辙。新增回归测试 StageListScrollbarReproTests 锁定下限语义；既有 E2E E2eStageScrollbarRefresh 原精确比例断言同步适配 10px 下限语义（test only）。
- **gitignore 弹窗首开 Pattern 已填字但 Preview 不自动生成**：`UpdatePreview` 原用 `TaskScheduler.FromCurrentSynchronizationContext()` 抓构造期同步上下文回 UI 线程，首开时机不可靠（构造期/线程池同步上下文竞态），首次打开弹窗预览区空白、必须手改 Pattern 才出内容。修复为 `Task.Run` 后台跑 git + `Dispatcher.UIThread.Post` 显式回 UI 线程回填（路径确定、线程安全），构造期立即预填一次（热启动预览）+ 窗口 `Opened` 后再兜底刷一次，首开即出 Preview。
- **gitignore 弹窗 Pattern/Preview 多行内容超框无滚动条**：`PlaceholderTextBox` 模板内层 `PART_ScrollViewer` 硬编码水平/垂直滚动条可见性 Hidden，无视 XAML 对弹窗两文本框显式设置的 `ScrollViewer.VerticalScrollBarVisibility=Auto`——Pattern/Preview 行数超框也无滚动条，长内容看不全。改为 TemplateBinding 到 `ScrollViewer.*` 附加属性：默认仍 Hidden（对齐 WPF 原版 PART_ContentHost 观感），显式设 Auto 的控件（本弹窗 Pattern/Preview）内容超框即出滚动条。新增回归测试 GitIgnoreDialogTests（预览数据源 + 滚动条可见性）。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.0.12-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.0.12-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.0.12-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.0.12-macos-arm64.zip` |

## v4.0.11

> 二分查找通知条不可用修复 + 好/坏互斥 + 右键菜单快捷键：仓库菜单"二分查找"后标签下方通知条不出现（WPF 迁移丢失动画），右键菜单快捷键原仅显示不生效，同提交既标好又标坏会毒化 bisect 会话。

### 修复

- **仓库菜单"二分查找"后标签下方通知条不出现**：WPF 原版通知条由 NotificationBarBorder 样式的 DataTrigger + Storyboard 把高度 0↔28 动画；迁移 Avalonia 时该样式被注释成空壳，Border 高度硬编码 0 永远生效，IsControlVisible 属性无人消费——二分查找的 Good/Bad/Skip 按钮只在该通知条上，导致功能整体不可用；同因受害 merge / rebase / cherry-pick / revert / squash / am / unmerged / .gitignore 建议等所有通知条全场景不可见。修复为 IsControlVisible 直接驱动通知条高度、axaml 挂 DoubleTransition(0.7s) 对齐 WPF 原版观感。
- **二分查找同一提交可以同时标记好和坏**：git 对同一提交既标好又标坏是先落库再报错（`<sha> was both good and bad`），双标记一旦落库后所有后续 bisect 命令（good/bad/skip）全部卡死，只有 reset 能救。修复为执行 good/bad 前按 git 实时 refs 预检相反标记（读 refs/bisect/*，不受 UI 异步刷新滞后影响），冲突时直接返回 git 同款错误并弹窗提示"不能同时标记好和坏"，不执行命令、不毒化会话，双向（先好后坏 / 先坏后好）均有拦截。
- **右键菜单快捷键只显示不生效**：Avalonia 的 MenuItem.InputGesture 仅用于显示快捷键提示文本，不像 WPF 会自动响应按键执行命令，因此右键菜单各项的快捷键（如分支右键 Delete 删除分支）全部无效。在 WpfCompat 层补齐 WPF 语义——ContextMenu 自身与宿主窗口均挂 Tunnel KeyDown，菜单打开时按键命中某启用叶子项显示的 InputGesture 即等价点击该项（触发 Click、收起菜单、吞掉按键并避免与窗口级 CommandBinding 双触发），子菜单递归查找。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|-----|
| Windows x64 | `win-x64` | `ForkPlus-4.0.11-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.0.11-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.0.11-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.0.11-macos-arm64.zip` |

## v4.0.10

> SSH 密钥删除修复收官 + 全局滚动滚轮修复 + 统计图表悬浮提示恢复 + 首次启动细条标题栏修复。

### 修复

- **删除 SSH 密钥确认框置底、点"删除"没反应**：确认框默认 owner 是 MainWindow，但 SSH 密钥窗口本身已是模态（MainWindow 已被禁用），确认框挂错模态链导致置底、点击无效、密钥删不掉。改为把确认框 owner 设成当前 SSH 密钥窗口（与账号弹窗 / 变基确认框同款修复），模态链正确嵌套后确认生效，私钥/公钥文件真正删除并从列表消失。
- **删除 SSH 密钥确认框文案未翻译**：补齐全部语言词条——"要删除 SSH 密钥 '{0}' 吗？"、"私钥和公钥文件将从磁盘永久删除……"、"删除 SSH 密钥失败"、"以下 SSH 密钥文件无法删除……"（德/西/法/日/韩/简中/繁中），确认框完整本地化。
- **所有裸 ScrollViewer 点过滚动条后滚轮滚不动 / thumb 不跟随**：v4.0.9 的修复只覆盖显式使用 TouchpadAwareScrollViewer 的地方，普通 ScrollViewer（AI 辅助开发弹窗、提交界面、RevisionSummary 等）仍有同款 bug。新增 ScrollViewerWheelFix 附加属性，在 ScrollViewer 主题里一个 Setter 全局生效：Tunnel（预览）阶段接管滚轮、ScrollBy 设 Offset 后手动同步垂直/水平 ScrollBar 的 Value，任意 ScrollViewer 无需逐处改 XAML 即修复；模板先于属性应用的情况（PART 滚动条挂接竞态）也做了兜底。
- **AI 辅助开发弹窗、RevisionSummary 滚动改用 TouchpadAwareScrollViewer**：消息列表与提交详情这两处原先还是裸 ScrollViewer，替换后获得同款滚动修复（含触控板小步长逐行滚动）。
- **统计页柱状图鼠标悬浮无数据提示**：OxyPlot.Wpf 的 TrackerControl 已在迁移期隔离不可用，原先 tracker 模板被注释成空，悬浮柱状图看不到任何数据。改用 Avalonia 原生 Border+TextBlock 实现 tracker（DataContext 绑定 TrackerHitResult，ToString 输出格式化文本），悬浮即可看到星期/小时维度的数值。
- **首次启动偶发一个细条标题栏的怪弹窗**：WPF 兼容层的代理 owner 窗口（透明 1x1 占位）默认仍带系统 chrome，即便不透明度 0 也会在屏幕上渲染出一条细的空标题栏。改为 SystemDecorations.None 无边框，配合原透明/不进任务栏设置，彻底不可见。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|-----|
| Windows x64 | `win-x64` | `ForkPlus-4.0.10-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.0.10-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.0.10-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.0.10-macos-arm64.zip` |
## v4.0.9

> 拖动残留/滚动/窗口状态专项修复：拖动中断后残留矩形、显示更少后滚动条卡底、滚轮与 thumb 失联、最大化保存与启动竞态、git mm 子仓标签拖动等一批问题。

### 修复

- **拖动后残留矩形挡界面**：拖动被中断（取消/丢焦/释放在非法落点）时 OnDrop/OnDragLeave 可能都不触发，ShowDropAdorner/ShowPreview 加的 DropPlaceAdorner（插入位置矩形）与选中态背景染色残留，视觉上"一块矩形挡住界面"。四类拖拽控件（DragAndDropListViewItem / MultiselectionListViewItem / DragAndDropListBoxItem / MultiselectionTreeView）指针离开控件边界（OnPointerExited）时兜底清一次，覆盖"拖出列表外释放"等全部中断路径。
- **首次启动也偶发矩形挡界面**：虚拟化容器回收/启动期布局竞态可能让 DropPlaceAdorner 残留在图层里、选中态背景染到错位条目上。四类控件加载完成时（OnLoaded）兜底清一次，覆盖启动期与容器回收期的残留。
- **显示更少标签后滚动条卡在底部、滚轮滚不上去（加强力版）**：截断切换（显示全部/更少）后列表项数变化，旧滚动偏移可能超出新 extent，Avalonia 的 ScrollViewer 不自动 clamp，thumb 卡在底部、滚轮向上 offset 不变。原先 ResetScrollOffset 只在调用方延迟一帧设 Offset=0，虚拟化延迟 realize、extent 异步更新等时序会让单次重置"偶尔失效"，且单设 Offset 会被虚拟化面板的 keep-in-view 每帧还原（保持原底部可见项）。改为 EnsureScrollToTop：挂钩 ScrollViewer 的 PropertyChanged，每当 Extent/Offset 变化即把 Offset 钳到 [0, max(0, extent-viewport)]，超出即强制归零，直到稳定为 0 或重试上限（15 次）后自动解钩——直接在 extent 变化的那一刻钳制，不依赖时序。
- **滚轮滚动有用但 thumb 不跟随**：Avalonia 内部 ScrollBar.Value 与 Offset 的双向绑定在拖过 thumb 后偶发不反向同步（Offset 变了 Value 不跟），thumb 卡住不动。ScrollBy 设 Offset 后手动把垂直/水平 ScrollBar 的 Value 设成同一值，强制 thumb 跟随移动。
- **点过滚动条后滚轮滚不动**：点过 ScrollBar thumb 后 ScrollBar 捕获焦点，滚轮事件在 bubble 阶段被 ScrollBar 标记 Handled 并停止冒泡，ScrollViewer 的 OnPointerWheelChanged 永远不触发。改为在 Tunnel（预览）阶段挂处理——ScrollViewer 自身与 PART_VerticalScrollBar / PART_HorizontalScrollBar 两个模板部件（覆盖焦点在 ScrollBar 上、路由路径不经过 ScrollViewer 的情况），先于 ScrollBar 处理并标记 Handled，滚轮总能滚动；垂直滚轮统一自行处理（触控板小步长逐行滚动，鼠标每档 48px）。
- **窗口最大化没保存/下次启动不最大化**：SystemDecorations.None 自绘 chrome 下 Avalonia WindowState 与 Win32 实际状态偶发不一致（Avalonia 已最大化但 Win32 ShowCmd 仍是 Normal），保存端读取状态用 Win32 ShowCmd 会误存成 Normal。改为状态读 Avalonia 的 window.WindowState（用户实际看到的状态），还原矩形仍取 Win32 placement（还原几何正确）。
- **最大化启动时矩形挡界面**：原先在构造期设 WindowState=Maximized——此时窗口未 Show，Win32 未真正最大化，Avalonia 属性与 Win32 实际状态不一致引发布局/渲染竞态（矩形挡界面 + 误存小窗口）。改为 OnOpened 同步几何后，最大化延迟到下一渲染帧（Render 优先级，窗口已 Show + 首帧布局完成、Win32 就绪）再设，保证 Avalonia 与 Win32 同步稳定生效。
- **git mm 子仓标签不能拖动**：上一轮只改了落点读取（GetData("ForkPlusItem")），漏改拖拽发起——DoDragDrop 仍把 WeakReference<TabItem> 直接传入，ToTransfer 的 default 分支把它 ToString 成类型名字符串，落点拿不回原对象，重排不执行。改用 WpfDataObject.SetData 把原始对象引用存进进程内直通表（RuntimePayload），落点用字符串格式名 "ForkPlusItem" 读取，与主窗口 ClosableTabItem 同款做法。
- **活动管理器 git-mm 标签页单仓也显示**：git-mm 标签页仅在 git mm 仓库有意义，单仓/普通仓库的活动管理器不显示该标签（默认隐藏，按当前活动仓库是否 git mm 仓切换可见性）；保存的视图模式是 git-mm 但当前不是 git mm 仓时回退到"全部"（避免无选中 tab），正停在 git-mm 视图而切到非 git mm 仓时自动切回"全部"视图。
- **下拉菜单隐藏 Lean Branching 分组**：分支下拉菜单里的 Lean Branching 分组（Start Branch / Sync / Finish）暂不对外暴露，整块移除。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|-----|
| Windows x64 | `win-x64` | `ForkPlus-4.0.9-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.0.9-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.0.9-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.0.9-macos-arm64.zip` |
## v4.0.7

> 交互专项修复：文本框拖选、侧边栏"显示所有"行为对齐 WPF，外加一批窗口/弹窗/通知问题。

### 修复

- **弹窗 TextBox 长文本无法拖选全部内容（如重命名贮藏的消息框）**：WPF 原版全部 8 个 TextBox 系模板的内容宿主都是 `ScrollViewer PART_ContentHost`（滚动条隐藏但可滚动）；迁移时被误换成裸 TextPresenter——presenter 被裁剪为可视宽度，超出框长的文字永远选不中。全部模板补回 ScrollViewer（`PART_ScrollViewer`，对齐官方 Fluent 主题做法）：鼠标拖到框边缘即可扩选全部文字，光标越界自动滚动。新增 headless 探针测试覆盖"拖出框缘应全选 + 自动滚动"。

## v4.0.8

> 跨平台迁移期 UI/交互修复批次：切主题、弹窗、窗口、凭据、通知、git mm、标签页等一批问题对齐 WPF 原版行为。

### 修复

- **侧边栏"显示所有标签 / 显示所有分支 / 显示所有贮藏"单击无反应、右键弹空菜单、双击误弹检出**：TruncateSidebarItem 的 DataTemplate 用 HyperlinkButton 承载超链接，但未设 x:Name，也未接 RequestNavigate（迁移期丢失 WPF Hyperlink.RequestNavigate 接线）→ 单击无响应；右键释放时 ContextMenu 经 ContextRequested 原生路径重开成空菜单（一个小点）；双击时 TruncateSidebarItem 不可选中，SelectedItem 仍是之前选中的分支/标签/贮藏，会误触发"检出"弹窗。修复：按钮点击处理器按 DataContext 识别 truncate 行，单击/双击均切换该分组的截断状态（同一 TruncateSidebarItem 类型覆盖分支/标签/贮藏三处）；右键复用贮藏分组的输入期菜单抑制（清项 + Close + 临时置空引用，彻底杜绝空菜单闪现）；双击在进入检出逻辑前拦截。对齐 WPF 原版行为。
- **弹窗 TextBox 长文本无法拖选全部内容（如重命名贮藏的消息框）**：WPF 原版全部 8 个 TextBox 系模板（TextBox / PlaceholderTextBox / AutoCompleteTextBox / CommitPlaceholderTextBox / CommitDescriptionTextBox / SearchPanelPlaceholderTextBox / FilterTextBox / 编辑型 ComboBox 内嵌 TextBox）的内容宿主都是 `ScrollViewer PART_ContentHost`（滚动条隐藏但可滚动）；迁移时被统一误换成裸 TextPresenter 直接放进 Border——presenter 被裁剪为可视宽度，而 Avalonia TextBox 拖选时把指针坐标钳制到 presenter 边界（= 可视宽度），超出框长的文字永远选不中、也滚不过去。全部模板补回 ScrollViewer（Avalonia 部件契约名 `PART_ScrollViewer`，对齐官方 Fluent 主题做法）：presenter 以内容全宽测量，鼠标拖到框边缘即可扩选全部文字，光标越界自动滚动（多行提交框的垂直滚动同理受益）；Background 显式透明防止主题 ScrollViewer 背景盖掉文本框底色。新增 headless 探针测试覆盖"拖出框缘应全选 + 自动滚动"。
- **git mm 结束等场景丢失系统原生 Toast 通知**：Toast 服务在 Avalonia 迁移期被降级为空操作（仅记日志）。恢复 Windows 原生 Toast：非 MSIX 桌面应用发 Toast 需先注册 AUMID——幂等写入 HKCU 注册表路径（DisplayName/IconUri）；发送经 PowerShell 子进程走 WinRT ToastNotificationManager（net10.0 无 WinRT 投影，不引入新 NuGet 包），XML 以 base64 传递规避转义问题，fire-and-forget 不阻塞 UI 线程。非 Windows 平台保持降级记日志。
- **切换主题偶发卡死（"Grid already has a visual parent ContentPresenter"）**：切主题 = ControlTheme 换新实例 → 模板重建，旧 PART_SelectedContentHost 的 Host 已被清 null，TabControl 基类的 ClearOwningContentPresenter 失效，旧 presenter 仍把选中内容持为视觉子级，新 presenter 测量时抛"already has a visual parent"——异常虽被全局兜底吞掉，但抛在 Measure 阶段导致布局 pass 反复重试，UI 表现为卡死。新增 GuardedTabControl（裸 TabControl 加兜底释放覆写，StyleKey 沿用原生 TabControl，外观零变化）用于侧边栏；TabControlContentHostGuard 兜底同步加固：新 presenter 注册时无条件强制释放旧 presenter 的 Content/ContentTemplate/DataContext，不再依赖基类赋值时序与内容引用相等。
- **切换某些主题后弹窗外圈边距颜色与内部不一致**：弹窗内容 Grid 有 20/0/20/20 外边距，边距区域露出窗口自身 Background——该值经 ControlTheme 的 DynamicResource Setter 绑定，运行时热替换主题字典后不重新解析（停留在旧主题色，如 Light 灰白），而内容 Grid 走命令式刷新已切到新主题色。初始化与 RefreshBrushes 两条路径同步命令式刷新窗口 Background，外圈与内部配色一致。
- **交互式变基改过内容后点取消，二次确认框没反应**：确认框默认以 MainWindow 为 owner，但变基窗口本身已是模态（MainWindow 已被禁用），嵌套对话框挂错模态链导致输入无法路由。改为以变基窗口为 owner（与 PushWindow / ConfigureSshKeysWindow 等嵌套对话框同款做法）。
- **重启后窗口位置/大小/最大化状态没完全恢复**：Windows 端原先走 Win32 SetWindowPlacement，但 Avalonia 的 WindowState 属性不随 Win32 状态变化更新，且实测两者互相打架，恢复不可靠。改为与 Unix 端完全一致的跨平台原生 API 路径：Width/Height（DIP）+ Position（物理像素 = DIP × RenderScaling）+ WindowState，先设正常态几何再切最大化；Win32 GetWindowPlacement 仍用于保存端读取还原矩形。
- **未暂存区选中文件夹时右上角 Stage 按钮点不动**：按钮启用条件含 `!IsDirectory`，选中目录时直接置灰——但 StageSelectedFiles 走目录展开成文件再暂存，目录本就是可暂存单元；Unstage 侧用 `Length != 0`（含目录）却正常。改为选中目录（无论 ChangeType）或非 Unchanged 文件均可启用，两侧一致。
- **窗口非最大化时边缘无 resize 箭头/感知不到可调整大小**：SystemDecorations=None 后系统原生 resize 边框（含悬停箭头）不再渲染，仅剩按住拖拽。PointerMoved（Tunnel 预览，先于子控件）里按与拖拽同口径的 6px 边缘命中设置对应 SizeXxx 光标（角/边分级），离开边缘还原默认，子控件自身光标不受影响。
- **凭据 helper 对 git 2.39+ 协议 v2 参数误警**：`capability[]=authtype` / `wwwauth[]=Basic realm=...` 等数组型参数此前落 default 分支，每条打 "Unknown credentials description parameter" 警告。解析器按前缀识别这两类参数（本 helper 是 v1-only，仅识别不消费，响应时不回显）。
- **二分查找找到首个 bad commit 时弹错误窗**：git bisect 缩到唯一提交时输出 "is the first bad commit" 并退出码 0（成功），但 BisectGitCommand 把它当 Failure 返回，弹 ErrorWindow（红色错误图标），用户误以为出错。改为识别该完成分支，用 MessageBoxWindow 信息窗展示结果，其余真正失败仍走 ErrorWindow。
- **另存为补丁点保存后取消文件选择窗口，补丁弹窗也被关掉**：OnSubmit 里 Close() 在 if 块外无条件执行——用户在系统文件对话框点取消时补丁弹窗仍被关闭，无法重试。改为仅在确实选了保存位置时才关闭补丁弹窗。
- **另存为补丁弹窗保存按钮灰色不可点击**：ForkPlusDialogWindow.IsOperationInProgress 原为自动属性，SetStatus 把它从 InProgress 切回 None 后不刷新 Submit 按钮——UpdateSubmitButton 只在 AddFooter/Enable/Disable 里调。改为带副作用的属性，赋值时若变化即调 UpdateSubmitButton，所有用 SetStatus 切换 InProgress↔None 的弹窗都受益。
- **git mm 命令输出收编到活动管理器**：活动管理器新增 "git-mm" 标签页（独立内容区，排在 全部/用户/后台 右边），右侧直接展示当前活动 GitMmUserControl 的命令输出（经 GetOutputText() 读取，_refreshTimer 周期刷新）；git mm 窗口不再显示命令输出覆盖层（SetOutputOverlayVisible 一律隐藏，输出仍写 _outputLines 供活动管理器读取），顶部 Output 切换按钮隐藏。
- **git mm 操作时下面的子仓库界面被锁住**：SetBusy 期间把 SubreposTabControl / SubrepoFilterButton 一并禁用，命令运行时整个子仓库界面无法切换/查看。其他 git 操作（fetch/pull 等）不禁用主界面。改为只禁用 Start/Sync/Upload 三个命令按钮（防并发，RunBackground 已会先 Cancel 旧任务），子仓库界面保持可交互。
- **账号弹窗点一下被置底、可无限开新账号弹窗**：AddAccountWindow / AccountsWindow 打开的 loginWindow 默认 owner 是 MainWindow，但当前已是嵌套模态（MainWindow 被 AccountsWindow 禁用），loginWindow 挂错模态链导致置底、下方可交互、能再开新弹窗。改为把 loginWindow 的 owner 设成当前活跃模态窗口（AddAccountWindow / AccountsWindow），正确嵌套（与 IR 确认框、PushWindow 编辑远端同款修复）。
- **标签页不能拖动换位置**：ClosableTabItem 的 TabItem_PreviewMouseMove / TabItem_Drop 要求 e.Source 是 ClosableTabItem，但 PointerMoved/Drop 的 e.Source 通常是标签头里的子控件（CenteredDockPanel/TextBlock 等），条件恒假，拖拽永不发起。改为用 this（事件订阅者本身即标签页）作拖拽源/落点，排除点中按钮的情况。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|-----|
| Windows x64 | `win-x64` | `ForkPlus-4.0.8-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.0.8-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.0.8-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.0.8-macos-arm64.zip` |

## v4.0.6

> 崩溃/卡顿专项版本：让每一次崩溃和卡住都留下现场，并关掉三条已知的进程级死亡路径。

### 新增

- **native 崩溃转储（dump-\*.dmp）**：启用 .NET 运行时自带的 createdump（`DOTNET_DbgEnableMiniDump` + WithHeap 类型），SIGSEGV/SIGABRT 等运行时级硬崩不再"无声消失"——崩溃瞬间自动写转储到日志目录（保留最近 5 份），`dotnet-dump analyze` 可直接看到崩溃线程的完整托管栈。v4.0.5 的 crash-\*.log 只覆盖托管异常，native 层硬崩此前进程内零现场。
- **UI 冻结看门狗（freeze-\*.log + freeze-\*.dmp）**：独立后台线程每秒向 UI 线程投递心跳，连续 6 秒无响应即写冻结报告（版本/系统/冻结时长/运行中的全部后台任务/GC 状态），并调用 createdump 对自身做一份冻结现场转储（冷却 60 秒）。"卡着卡着崩溃"的前半段——卡住当下 UI 线程在做什么——从此有据可查。单调时钟计时，系统休眠唤醒不误报；环境变量 `FORKPLUS_DISABLE_FREEZE_WATCHDOG=1` 可整体停用。
- **诊断包一键导出（帮助菜单 → Export Diagnostics...）**：把日志目录（fork.log 滚动归档、crash-\*.log、freeze-\*.log、\*.dmp）打包成单个 zip 供直接反馈，内附版本/系统 README；超过 100MB 的单个文件（通常是 WithHeap 转储）默认跳过并列明。崩溃现场从"藏在 %LOCALAPPDATA% 深处用户很难找到"变成"一次另存为"。八语言词条齐备。

### 修复

- **跑着带输出的 git 命令（fetch/push/stage）时进程无声消失**：biturbo 读管道线程反向调用托管回调（`SpawnWithCallbackInner.HandleCallback`）处无异常防护——任何解析器抛出的托管异常都会试图展开穿过 native（Rust）栈帧，CLR 检测到后直接 FailFast 终止进程，v4.0.5 的三路异常兜底（Dispatcher/AppDomain/TaskScheduler）与 CrashDumper 全部拦不住。边界处就地拦截：异常吞噬并落 crash-\*.log（kind=SpawnCallback，含命令路径与流类型），最坏丢一行输出，进程存活。
- **文件/文件夹选择对话框卡死界面（慢目录/网络盘死锁）**：WPF 兼容层 OpenFileDialog/SaveFileDialog 的阻塞等待 `GetAwaiter().GetResult()` 在 UI 线程上裸等异步任务——任务完成需要 UI 线程派发（StorageProvider 内部回调）时即死锁；即使不死锁，等待期间主窗口也全程无响应。改为 PushFrame 嵌套消息循环等待（与 ShowDialog/Clipboard 兼容层同款既有模式），等待期间界面持续泵消息，异常语义与原先一致。AI 对话框"复制"按钮的剪贴板同步等待同款修复（async/await 化）。
- **native 互操作边界零防御**：`BiturboExtensions` 的 Marshal.Copy 此前按对端返回的长度裸拷贝（数组/缓冲/字符串/nul 终止符扫描），对端未来任何回归（Rust bug、ABI 错位、内存踩踏）都会把异常长度直接变成 SIGSEGV 硬崩。全面钳制：数组 ≤1000 万元素 / 缓冲 ≤256MB / nul 扫描有界，越限按损坏数据降级为空结果 + 日志；revision 列表的 indexes 前置范围校验，越界降级为带定位信息的命令失败而非 IndexOutOfRangeException。当前 Biturbo v1.1.3 契约已逐项核对无问题，此为纯防御层（防未来回归时"硬崩"变"报错"）。
- **冻结报告的任务可见性**：JobQueue 增加进程内全部队列实例的弱引用注册表（主窗口/仓库页/账号页/统计页等十余处各自建队列），冻结报告能看到"卡住当下"真正在跑的全部后台任务（名称/已耗时/进度），而不只是个别静态可达队列。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.0.6-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.0.6-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.0.6-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.0.6-macos-arm64.zip` |

## v4.0.5

> v4.0.4 是一个玩笑版本（404 Not Found，没有任何构建产物 😄）——真正的修复都在这里。

### 修复

- **Linux ARM64 版本配置文件不持久化（x86_64 版正常）**：仓库列表（repositories.toml）的读写走 biturbo 原生库（libgit2 封装），而 `libbiturbo.so` 要求 GLIBC ≥ 2.34——较老的 ARM 发行版（Debian 11、Ubuntu 20.04 等）加载即失败，`RepositoryManager.Save()` 的 21 处调用点全部零防护：异常直接炸 UI（"无响应崩溃"表象），且配置一个字节都写不出去，表现为"ARM 版没有持久化配置"。修复：原生保存失败（加载异常或返回错误码）时自动降级为托管兜底——完整仓库状态镜像写入 settings.json 的 RepositoryManager 节，与 `Load()` 既有回退路径（从该节导入）闭环，原生读写不可用的环境配置不再丢失。
- **无 CJK 字体的环境界面全是方框（□□□）**：minimal Linux / 部分 ARM 发行版 / 精简容器没装中文字体，中日韩文本全部渲染为方框。内置 Noto Sans CJK SC 子集字体（Regular + Bold 双字重，覆盖 CJK 统一表意、谚文、假名、CJK 标点、全半角形式等区间），经 Avalonia `FontManagerOptions` 字形级回退生效——系统字体缺字时自动落到内嵌字体，中文界面开箱即用，不依赖目标机安装任何字体。
- **UI 无响应/崩溃后无从排障**：三层兜底——① 新增 CrashDumper 独立崩溃转储（crash-*.log，与应用日志同目录，最多保留 10 份）：UI 线程未处理异常、AppDomain 终结性异常、未观测任务异常全部落盘，且 UI 线程异常置 `Handled=true` 让应用存活（正在进行的合并/暂存不再因一次异常全丢）；② 修复"每次启动删除旧日志"（DeleteOldFileOnStartup）——崩溃后一重启现场就没了，改为按天滚动归档保留 14 份 + 即时刷盘（KeepFileOpen + AutoFlush）；③ 未观测任务异常显式置 Observed，防御任何遗留的终止配置。崩溃后把 logs/ 目录打包反馈即可定位。
- **老版本 git 上变基功能整体不可用**：交互式变基硬编码 `--update-refs`（git 2.38 才引入），变基冲突预检硬走 `git replay`（git 2.44 才引入）——内置 git 实例缺失回退系统 git 时，Ubuntu 22.04（git 2.34）/ 24.04（git 2.43）等主流发行版上交互式变基被 git 整条拒收（"unknown option"）、普通变基弹窗直接报错。修复：新增 git 版本能力探测（按实例缓存），`--update-refs` 仅在 git ≥2.38 时附加（老版本变基弹窗同步隐藏该开关，预览与执行一致），变基预检在 git <2.44 时自动降级为旧式三参数 `git merge-tree` 三方合并预演（与拣选/回退预检同款方案，git 1.4 时代即可用）。
- **构建告警清零**：清理 200 个 AVLN3001（XAML 视图缺公共无参构造——全工程零运行时 XAML 加载路径，项目级抑制并注释论证）及 3 个真实告警（CS0109 多余 `new` 修饰符、CS0219 死变量、AVP1001 兼容封装层局部抑制），主工程 Release 构建达到 **0 警告 0 错误**。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.0.5-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.0.5-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.0.5-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.0.5-macos-arm64.zip` |

## v4.0.3

### 修复

- **已暂存/未暂存区域键盘上下键选择文件时右侧 FileDiff 不刷新**：键盘导航（上下键、`SelectNextFile`/`SelectPreviousFile`）不更新 `TreeView.LastClickedItem`——它仍指向上次鼠标点击的文件，而该文件已不在当前选中集合中，选中事件携带过时文件，`CommitUserControl.UpdateDiff` 末尾的"文件仍在选中集合"守卫丢弃结果，diff 面板停留旧内容（鼠标点击一切正常）。修复：`NotifySelectionChangedFromCurrentItems` 仅当 `LastClickedItem` 仍在当前选中集合中（多选场景下的主选中项）才使用它，否则回退到选中集合的第一个文件；补 E2E 回归测试（键盘迁移选中 + 鼠标多选两个方向）。
- **界面重构（v4.0.0 WPF → Avalonia）后大量界面国际化丢失**：约 100 个对话框与控件（创建/切换/变基/合并/推送/拉取等全部操作弹窗、仓库设置页、偏好设置的提交/AI/导入导出页、合并冲突视图、变基改写弹窗、服务标签页、修订搜索面板等）在重构中丢失了 `PreferencesLocalization.Apply()` 调用，非英文界面下整页显示英文。统一在构造函数 `InitializeComponent()` 后补回本地化调用（翻译机制幂等，与父级调度共存）；同时补齐 zh-Hans / zh-Hant 各 6 条缺失词条（"记住密码"、"SSH 配置："、"API 密钥"等），并去重语言文件中 2 条完全相同的重复键。
- **检查更新在多平台 Release 下下载链接错位**：v4.0.2 起四平台安装包（windows-x64 / linux-x64 / linux-arm64 / macos-arm64）并行上传，GitHub API 返回的资产顺序不可控，旧实现固定取 `assets[0]`——三平台时代恰好只有三个 zip 时碰巧可用，四平台后可能给 Windows 用户下载 Linux 包。修复：按运行时平台（OS + 架构）匹配资产名 `ForkPlus-{版本}-{平台}.zip`，精确匹配失败时回退平台后缀匹配，再失败回退 Release 页让用户手动选择。

## v4.0.2

### 新增 Linux ARM64（aarch64）平台

- **第四个平台**：构建矩阵从三平台扩展为四平台（windows-x64 / linux-x64 / linux-arm64 / macos-arm64），Linux ARM64 在 GitHub 原生 ARM64 runner（`ubuntu-22.04-arm`，公开仓库免费）上原生构建发布，不做 x86_64→aarch64 交叉。产物为 self-contained publish（自带 .NET 10 运行时），树莓派 4/5、ARM 服务器、Apple Silicon 虚拟机（UTM/Virtualizor）等 ARM64 Linux 目标机解压即用。
- **native 依赖链路全面适配 aarch64**：
  - **biturbo**：消费 [Biturbo v1.1.3](https://github.com/hebin123456/Biturbo/releases/tag/v1.1.3) 新增的 `libbiturbo-arm64.so` release 资产（落地重命名为 `libbiturbo.so`，运行时 DllImport 库名不变）。该资产依赖 Biturbo v1.1.3 的 rust-lld 链接修复（rustc 注入的 anonymous 版本脚本与 `biturbo.exports.map` 在 GNU ld 下冲突，aarch64 默认 GNU ld，v1.1.1 已知限制自此解除）。
  - **tokei**：消费 [tokei v14.0.1](https://github.com/hebin123456/tokei/releases/tag/v14.0.1) 的 `tokei-aarch64-unknown-linux-gnu.tar.gz` 资产。
  - `RestoreBiturbo` / `RestoreTokei` target（Unix 腿）在构建机 `uname -m` 为 `aarch64` 时自动分流对应资产，本地在 ARM64 Linux 上构建同样开箱即用。
- **SkiaSharp / HarfBuzzSharp**：linux-arm64 的 native 运行时包按 RID 自动解析（Avalonia 12 / SkiaSharp 3 均原生支持），无需额外配置。

### 平台覆盖

| 平台 | RID | 产物 |
|------|-----|------|
| Windows x64 | `win-x64` | `ForkPlus-4.0.2-windows-x64.zip` |
| Linux x64 | `linux-x64` | `ForkPlus-4.0.2-linux-x64.zip` |
| Linux ARM64 | `linux-arm64` | `ForkPlus-4.0.2-linux-arm64.zip` |
| macOS ARM64 | `osx-arm64` | `ForkPlus-4.0.2-macos-arm64.zip` |

### 修复

- **彩色主题下弹窗按钮/Tab 指示条等浮出一圈系统默认蓝**：v4.0.1 已修窗口边框刷的同一类问题，但还有一处漏网——`SystemAccentBrush`（默认按钮"继续/确定"的描边、Tab 指示条、进度条、超链接等全部强调色引用点的基础资源）在 Windows 上仍读取系统 DWM 着色色（注册表 `HKCU\...\DWM\ColorizationColor`，常见为 #0078D4 系统蓝），非 Windows 平台则回退主题色——同一主题跨平台表现不一致，Windows 上 Purple / Green 等彩色主题的弹窗里"继续"按钮一圈仍是系统蓝。跨平台统一：`SystemAccentBrush` 一律取当前主题的 AccentColor（与窗口边框刷同一策略），任意主题、任意平台下强调色与主题配色完全一致；新增 SystemAccentBrushThemeConsistencyTests 回归测试（多主题遍历断言资源值 = 主题 AccentColor + PurpleDark 下默认按钮描边 = #A855F7）。
- **git mm 命令输出弹窗内容被裁剪、超链接不可点击**：迁移时输出区降级为 TextBox，而应用自定义 TextBox 主题模板内只有 TextPresenter、没有 ScrollViewer，长输出纵向直接被裁剪显示不完整。重构为显式 ScrollViewer + SelectableTextBlock 富文本（保留 ANSI 颜色分段与文本选择/复制能力，NoWrap + 横向滚动保留终端语义）：纵向/横向均可滚动；输出中的 URL 渲染为可点击超链接（主题强调色 + 下划线 + 手型光标，悬停加亮，点击即打开系统浏览器，点按不误触文本选择）。

## v4.0.0

### 里程碑：跨平台版本重构（WPF → Avalonia 12）

- **支持 Linux 与 macOS**：UI 层从 WPF 全面迁移至 Avalonia 12（.NET 10），一套代码运行于 Windows / Linux / macOS 三平台。底层 Rust 引擎（biturbo native）、git mm 工作流、git-ai 集成（AI 归属、Blame 徽标、统计区块）、AI 辅助开发、8 种语言、主题皮肤、贡献热力图、仓库树图等全部能力三平台可用，GitHub Actions CI 并行产出三平台构建（windows-x64 / linux-x64 / macos-arm64）。
- **自包含发布扩展至三平台**：延续 v3.10.0 的自包含策略，Linux 与 macOS 产物同样自带 .NET 10 运行时，目标机无需安装任何框架。主程序与 AskPass / RI 两个 git 子进程辅助程序（凭证输入、交互式变基）全部自包含发布到同一目录，git 拉起 helper 的完整链路在无运行时环境下可用。
- **配置与状态跨平台持久化**：设置、仓库列表、窗口布局等全部状态在 Linux / macOS 上正确持久化（迁移期修复了配置写入不生效的问题）；HTTP(S) 凭据以独立存储（credentials.json）跨平台持久化，不再依赖 Windows 专用的凭据管理器。

### 新功能

- **凭据管理器三档记忆**：
  - **第一档：自动记住账号（默认行为）**——HTTP(S) Username 询问提交后自动记住，下次弹窗预填；
  - **第二档：记住密码**——密码落盘，下次弹窗仍出现但密码框自动预填且预勾选；
  - **第三档：记住密码 + 不再弹出**——credential get 与 askpass 全链路静默回填，完全不弹窗；凭据失效被 git erase 后快速失败，不会死循环弹窗。
  - **偏好设置新增 Credentials 页**：可提前录入账号密码并设置"不再弹出"，支持单条编辑 / 删除、"不再弹出"开关即时生效（随时恢复弹窗）与全局恢复询问。
- **测试体系重建为跨平台 E2E**：原 Windows-only FlaUI 自动化套件替换为 Avalonia.Headless 无头测试（4400+ 用例，覆盖 25 个功能模块的端到端测试），随 CI 全量运行；滚动同步、滚动条渲染、主题色加载、列表虚拟化等关键 UI 行为均有布局级回归防线。

### 修复

- **git mm 子命令"命令行可用、GUI 报 'mm' is not a git command"**：三层修复——跨平台可执行名（原版硬编码 `git-mm.exe`，Unix 上无法解析，改为按平台解析）；系统位置兜底探测（PATH 中各 git 的 exec-path、`~/.local/bin`、`~/bin` 均纳入解析链，桌面启动的 GUI 不再因进程 PATH 是 shell 子集而找不到命令行里可用的 git-mm）；git 子进程 PATH 注入（git mm 所在目录前置进每次 git 请求的子进程 PATH，封堵"GUI 用哪个 git 实例 + 进程 PATH 初始如何"的所有组合）。
- **git-ai stats 报 'stats' is not a git command（argv[0] 代理模式）**：git-ai 二进制按自身文件名分发命令——非标准名安装（`git-ai-linux-x64`、改名副本）会进入 git 透明代理模式，把 stats 原样转发给 git 导致报错。现在非标准名自动在数据目录建标准名符号链接执行（argv[0] 修正）；Windows 无符号链接权限时优雅降级，并识别代理症状翻译成可定位的提示。
- **FileDiff 左右视图滚动不同步**：三方件 AvaloniaEdit 12 的 `ScrollToVerticalOffset` / `ScrollToHorizontalOffset` 为空操作，Side-by-side 文本 diff、十六进制 diff、Blame 列表↔编辑器同步、切换文件恢复滚动位置等链路全部改走模板 ScrollViewer 的 `Offset`，恢复与 WPF 原版一致的同步行为。
- **"在文件资源管理器中显示"打开文档目录而非目标目录**：git 相对路径的正斜杠未规范化，explorer.exe 无法解析 `/select` 参数而回退打开"文档"库——修复 Windows 分支的路径规范化（Unix 的 xdg-open 分支不受影响）。
- **横向滚动条渲染为 13px 小方块**：WPF 样式迁移时丢失横向分支的宽度重置与 Track 方向绑定——修复后横向滚动条正确铺满视口宽度，thumb 沿水平方向布局。
- **自定义颜色窗口显示全白**：Avalonia 资源索引器不穿透合并字典（与 WPF 语义不同），30 个颜色 key 全部取不到主题色——改用链式资源查找，主题当前色与用户自定义覆盖色均正确加载。
- **偏好设置 Credentials 页未国际化**：页面全部文案（描述、表头、按钮、开关、占位符）均未录入语言包，非英文界面下整页显示英文——补齐简体/繁体中文、日语、韩语、法语、德语、西班牙语 8 语词条，含"凭据"页签名。
- **偏好设置 Credentials 页输入框无占位提示**：自定义 TextBox 主题不渲染 Avalonia 的 Watermark，"提前录入"三个输入框与列表行内编辑框显示为无提示白框——统一改用带 Placeholder 的 PlaceholderTextBox（与登录窗口同模式），行内账号/密码框也补齐占位符，"不再询问"开关增加悬浮提示。
- **添加账号窗口平台卡片选中无反馈**：WPF DataTrigger（监听 ListBoxItem.IsSelected 改卡片边框/背景色）在 Avalonia 迁移时无模板级等价物被丢弃——改为类选择器方案（`ListBoxItem:selected Border.tileBorder`），选中卡片恢复主题色边框与背景。
- **登录窗口"管理个人访问令牌"文字贴到上方输入框**：TextButtonStyle 模板将按钮 Margin 透传给内部 TextBlock，WPF 时代用于抵消按钮内边距的负 Margin（`2,-3` / `0,-6`）在 Avalonia 下使文字双重上移——清除全部负 Margin 并统一字号与垂直对齐（GitHub / GitHub Enterprise / GitLab / Gitea / Bitbucket / Bitbucket Server / OpenAI 七个登录窗口）。
- **彩色浅色主题弹窗内外配色不一致**：Blue / Cyan / Green / Orange / Purple / Red / Yellow 七套浅色主题的弹窗表面色（Window.Dialog / Panel / ListBox / TreeView / MenuItem / StatusBar / Sidebar / Tab / ComboBox 等 19 项）漏配为纯白/中性灰，导致弹窗仅外圈为彩色、内部整片白色——对照 SolarizedLight 的同构配色模式补齐（大面积表面=各主题次背景色，滚动视图/Tab/日历=主背景色，滚动条拇指改主题淡色）。
- **彩色主题弹窗四周浮出一圈亮蓝边框**：窗口边框刷（WindowBorderBrush，两套窗口模板的 1px BorderBrush 均引用）在浅色/深色下都写死为 #3BACED 亮蓝——Solarized（蓝色系）下恰好协调，但 Purple / Green / Orange 等彩色主题下弹窗左下右浮出突兀的亮蓝外圈——改为跟随当前主题的 AccentColor，取不到时回退默认蓝；同时修复主题切换命令里边框刷在新主题字典加载前刷新的时序问题（切到紫色后边框仍是旧主题色）。
- **彩色主题弹窗外圈颜色仍不一致（残余根因：系统强调色分支漏网）**：Windows 注册表 DWM\ColorPrevalence（系统"在标题栏/窗口边框显示强调色"，Win10/11 常见开启）生效时，窗口边框刷取的是【系统】强调色（常见默认蓝）而非当前【主题】的 AccentColor——SolarizedLight 恰为蓝色系看不出异常，Purple / Green 等彩色主题下弹窗四周仍浮一圈系统蓝。跨平台移植后边框一律跟随主题 AccentColor（三平台一致），彻底移除系统强调色分支，任意主题下边框与主题配色统一。
- **合并冲突窗口（Side-by-side）打开即卡死、随后 UI 崩溃**：三个编辑器（本地/远端/合并结果）各自的 MergeConflictView 行数不同 → 滚动范围（Extent）不同 → 纯事件驱动的滚动同步在钳制边界互相拉扯形成回声链（A 滚到 X → 同步 B/C → B 钳到自己的 max ≠ X → 回调再同步 A → …… 100ms 防抖每到期放行一轮，三编辑器全量重排 ~10 次/秒；大文件/高 DPI 下布局永远追不上 → UI 永久卡死，Windows 上即"打开即卡住 → 崩溃"）。三重防线修复：1) 回声断路器——同步写入引发的连锁滚动回调直接忽略；2) 熔断器——2s 内同步超 40 次自动暂停联动 5s（兜底保证 UI 永不因同步卡死）；3) 初始定位与前后冲突块导航改为按冲突节点直接滚动三个编辑器，不再依赖事件链。同类防线同步应用到 Side-by-side 文本 diff 与提交 diff 控件。
- **合并结果栏从不滚动到冲突块、一直停在文件开头**：上条防线 3 把初始定位改为"按冲突节点直接滚动三个编辑器"，但 `ScrollEditorChunkIntoView` 的守卫 `Lines.Length == 0` 把合并结果视图的未解决冲突块整个拦掉——该视图里未解决冲突块没有内容行（ResultLines 为空，块内只有 "--- Merge Conflict ---" 对齐占位行），守卫直接 return，合并结果栏从不定位到冲突块、一直停在文件开头（本地/远端视图的块带各自内容行不受影响；remote-only 冲突在本地视图的块同理被拦）。修正：内容行为空时回退用块首对齐行定位（对齐行行号与块在各视图中的行号同步推进），初始定位与 Next/Prev 冲突块导航时三个编辑器真正滚到同一冲突块；E2E 回归测试补充 Merged 视图跟随导航的断言。
- **QuickFetch 偶发弹 "cannot lock ref" 错误窗**：QuickFetch（Ctrl+Shift+Alt+F）与后台自动 fetch（Fetch remotes automatically，默认开启）并发时，两个 git fetch 进程竞争 refs/remotes/* 的乐观锁——后完成的一方 compare-and-swap 失败，git 报 "cannot lock ref 'refs/remotes/...': is at X but expected Y" 并弹 ErrorWindow。QuickFetch 现在与后台自动 fetch 同款防重入：同名 fetch job 已在跑时直接跳过（在跑的那个做的是同一件事），E2E 测试环境同时全局禁用后台自动 fetch 消除偶发红。

### 性能

- **提交列表（轨道树）性能与 WPF 原版一致**：迁移后全面审计确认数据层与原版逐字节相同、列表虚拟化生效（5000 项首帧约 14ms、滚动后容器回收不累积），并新增三条性能回归防线（虚拟化失效、容器回收失效、全量实化即测试红灯），防止后续改动破坏。


## v3.13.2

### 新功能

- **ForkPlus 内置 AI 接入 git-ai checkpoint**：AI 开发与 AI 代码审查修改的文件现在会自动上报给 git-ai，进入其作者归属体系（refs/notes/ai），提交后可在 Blame 视图与统计页看到 "ForkPlus" 智能体的行级归属：
  - **遵循官方 agent-v1 preset 协议**：AI 编辑文件前上报 human 检查点（把上次 AI 插入之后的人工改动标记为人类，并附带 will_edit_filepaths 让 git-ai 收窄 diff 范围），编辑完成后上报 ai_agent 检查点（携带完整对话 transcript、agent 名 ForkPlus、模型、会话 id 与实际编辑的文件列表）。
  - **AI 开发窗口**：每轮 AI 修改文件前后自动打检查点；transcript 取自完整多轮对话历史（工具调用中间轮次天然被过滤，符合协议建议）；清空对话时会话 id 自动重置。
  - **AI 代码审查**：应用审查建议（Apply suggestion）前后自动打检查点，transcript 如实记录审查建议原文。
  - **独立开关**：偏好设置 → Git 新增 "将 ForkPlus AI 的修改上报给 git-ai（checkpoint）" 复选框（默认开启），与 "启用 AI 归属" 总开关独立控制；需两者同时开启且 git-ai 可用才生效。
  - **完全无感降级**：checkpoint 上报全部尽力而为——git-ai 未安装、版本过旧不识别 agent-v1、或上报失败时仅记日志并静默跳过，绝不影响 AI 功能本身的文件修改；上报带 15 秒超时，编辑后的上报在线程池执行，不阻塞 UI。
  - **基础设施**：ShellRequest 新增标准输入（stdin）支持（agent-v1 协议要求 JSON 走 stdin），读取输出与写入输入并行处理避免管道死锁。
  - 8 种语言补齐开关文案与提示翻译。

## v3.13.1

### 性能优化

- **大幅降低 git-ai 集成的卡顿**：修复启用 AI 归属后 Blame 窗口与统计页长时间等待的问题：
  - **Blame 并行加载**：git blame 与 `git-ai diff` 由串行改为并行执行，blame 结果一到立即渲染列表（不再等归属数据），AI 徽标在归属数据到达后通过属性变更通知异步浮现，无闪烁；git-ai 冷启动（首次调用启动 daemon 可达数秒）不再拖住整个 blame 流程。
  - **结果缓存**：新增 git-ai 查询 LRU 缓存（64 条）——同一提交反复 Blame、再次打开统计页或切回同一统计区间直接命中缓存，零开销秒出；未使用 git-ai 的仓库（空归属）也会缓存，不再重复 spawn 进程；失败不缓存，下次自动重试。
  - **超时保护**：`git-ai diff` 15 秒、`git-ai stats` 60 秒超时后强制结束进程并优雅降级（Blame 正常显示、统计区显示错误可重试），彻底杜绝 git-ai 卡死导致界面永久等待。
  - **缓存正确失效**：统计区间的 revSpec 解析为真实 sha（而非字面 HEAD），新提交产生后缓存 key 自动变化，绝不展示陈旧数据；Refresh 按钮强制跳过缓存重查。

## v3.13.0

### 新功能

- **集成 git-ai：在 GUI 中识别与统计 AI 生成代码**：接入 [git-ai](https://usegitai.com)（基于 Git Notes `refs/notes/ai` 记录行级 AI 作者归属的官方 Git 扩展），无需改变任何工作流即可在 ForkPlus 内查看哪些代码由 AI 写成：
  - **检测与配置**：启动时自动检测 git-ai（PATH / 配置目录），偏好设置 → Git 新增 "git-ai 实例" 选择器（与 git 实例选择器同构，支持自定义路径）与 "启用 AI 归属（git-ai）" 总开关；未安装或关闭时相关 UI 自动隐藏，全部功能优雅降级，不影响原有 blame / 统计。
  - **Blame 窗口 AI 归属徽标**：开启后 Blame 视图按所查提交调用 `git-ai diff` 获取行级归属数据，AI 生成的行所在 blame 块在作者栏显示紫色 "AI" 徽标，鼠标悬停可见生成该代码块的智能体（tool · model）、"n of m lines" 部分归属行数与提交该代码的人类作者。归属数据缺失或命令失败时静默降级为标准 blame 视图，不影响原有功能。
  - **统计窗口 AI Authorship 区块**：统计页新增 AI 作者归属区块，调用 `git-ai stats` 展示区间内 AI 生成行占比饼图（人类 / 混合 / AI 三分），以及按智能体（工具 · 模型）维度的 AI 行数、直接采纳行数与占比列表；支持最近 100 / 500 / 1000 个提交与全历史区间切换。
  - **AI diff 归属数据层**：新增 `git-ai diff --json` 解析（hunks + sessions + annotations 三级结构），兼容单提交与区间两种 JSON 形态，供后续 diff 视图标注复用。
  - **主题与国际化**：22 套主题全部适配 AI 徽标配色（紫色系，明暗皮肤分别调校）；新增 22 条文案，覆盖 zh-Hans / zh-Hant / ja-JP / ko-KR / fr-FR / de-DE / es-ES 全部 8 种语言。

## v3.12.3

### 修复

- **AI 辅助开发窗口：AI 回复气泡未靠左的问题**：AI 对话气泡设置了 `MaxWidth = 700` 但未显式指定水平对齐，WPF 中 `Stretch` 对齐被 `MaxWidth` 截断时元素会居中放置，导致窗口较宽时 AI 回复气泡悬在消息区中间、左右留白不对称。现在流式回复气泡（`CreateStreamingResponseBubble`）与完整回复气泡（`AddAiResponseMessage`）均显式 `HorizontalAlignment = Left`，AI 气泡贴左、用户气泡靠右，形成标准对话布局。已排查确认欢迎横幅、状态文本、diff 结果容器等其他消息元素不受影响。
- **AI 辅助开发窗口：修复靠左后气泡宽度塌陷的问题**：`WebView2` 为 HwndHost 系控件，期望宽度极小，气泡改为靠左对齐后失去 `Stretch` 撑满机制，宽度收缩到仅剩内边距的窄条（约几十像素），内容无法查看。现在气泡宽度按消息面板实际宽度显式指定（上限 `MaxWidth = 700`），窗口缩放时通过 `MessagePanel.SizeChanged` 同步更新所有 AI 气泡；面板尚未布局时（首次显示前）跳过，待首次布局触发 `SizeChanged` 补齐。
- **补齐 v3.12.2 MessageBox 替换引入的 8 个缺失国际化键**：v3.12.2 将原生 MessageBox 替换为 `MessageBoxWindow` 时，部分新引入的文案键未写入语言包，非英文界面回退显示英文。现已补齐 7 个语言包（zh-Hans / zh-Hant / ja-JP / ko-KR / fr-FR / de-DE / es-ES）：`Stash changes`（贮藏更改）、`Unsupported Platform`、`Failed to load file`、`Confirm Import`、`Import Complete`、`Import` 覆盖确认与导入完成两条多行提示、`Force push`（强制推送）。术语与各语言包既有译法对齐（stash → 贮藏/貯藏/スタッシュ/스태시/Remisage/Stash/stash）。已全量校验 9 个改动文件中 81 处 `MessageBoxWindow` 字面量全部命中语言包。

## v3.12.2

### 修复

- **清理原生 MessageBox 残留，统一使用自定义 MessageBoxWindow**：全仓库 29 处 `System.Windows.MessageBox.Show` 残留全部替换为 ForkPlus 自定义弹窗 `MessageBoxWindow`，弹窗样式与主题（明暗皮肤、自定义配色）保持一致，不再出现系统原生灰框：
  - 覆盖 9 个文件：CustomColorsDialog（12 处，配色导入/导出提示与校验错误）、CheckForkSyncCommand（4 处，远端同步预检警告）、CreatePartialStashWindow（3 处）、App.xaml.cs（3 处，32 位系统警告与 git 版本检测）、RepositoryUserControl（2 处，Undo/Redo 前确认）、SaveStashWindow（2 处）、ImportExportUserControl（2 处，配置导入确认与完成提示）、RevisionListViewUserControl（1 处，AI 解释 commit 未配置提示）、AiReviewPreferencesUserControl（1 处，技能文件加载失败）。
  - 图标语义映射：原 `Warning`/`Error` → 警告图标；`Information` → 无图标；纯通知单按钮 OK。
  - 原 `YesNo` 场景（stash 前确认）：提交键 = 先 stash 并继续，取消键 = 中止，语义不变。
  - 原 `YesNoCancel` 场景（已推送提交的 Undo 确认）：拆为两步弹窗——第一步确认是否继续（取消即中止），第二步选择"强制推送远端"或"仅本地撤销"，三条路径全部保留。
  - 文案继续走 `PreferencesLocalization` 国际化查表，语言包中已有键的翻译不丢失，无键文案回退英文（与替换前行为一致）。
  - 清理后全仓库不再残留 `MessageBox.Show` / `MessageBoxButton` / `MessageBoxImage` / `MessageBoxResult` 引用。

## v3.12.1

### 新功能

- **mm 子仓 Push 防呆（与 v3.11.2 Pull 防呆同构）**：在 git mm 子仓中触发推送时，与拉取一样弹出告警引导：
  - 检测逻辑与 Pull 防呆完全一致（`FindGitMmWorkspacePathForSubrepo`），同时覆盖"mm 页签内选中子仓"与"单仓页签打开但路径位于 mm 工作区内"两种场景。
  - 推荐路径：切换到所属 git mm 工作区并自动打上传窗口执行 `git mm upload`，多个子仓变更一起推送，保持子仓间一致性。
  - 逃生口：用户明确选择"仅推送该仓库"时按普通单仓 push 继续；取消则中止。
  - 覆盖全部三个推送入口：Push 窗口（菜单/快捷键 Ctrl+Shift+P）、Quick Push、分支右键 Push。
  - 新增公共 `GitMmUserControl.OpenUploadWindow()`（与 `OpenSyncWindow` 同构），供上传按钮与引导流程复用。
  - 新增文案已国际化（zh-Hans/zh-Hant/ja-JP/ko-KR/fr-FR/de-DE/es-ES）。

## v3.12.0

### 新功能

- **拉取默认使用 Rebase（全局开关）**：偏好设置 → 通用新增"默认使用变基方式拉取"复选框。开启后拉取代码走 `--rebase` 而非 merge，从源头保持提交历史线性，本地不再产生 "Merge branch 'xxx'" 这类合并提交。该开关与 Pull 窗口 / Quick Pull 的既有 rebase 选项同源（同一设置项），一处开启处处生效。
- **推送前 Squash（合并多条未推送提交）**：Push 窗口新增"Squash 未推送的提交"选项，解决"多次 commit → 拉取 → 解冲突 → 再 commit → 推送"后远端出现多条零碎提交的问题：
  - 勾选后，推送前自动把本地所有未推送提交合并为一条（`reset --soft` 到上游 + 重新提交），内容零丢失。
  - 仅当分支有上游且未推送提交数 ≥ 2 时可用，复选框自动显示待合并条数（如"压缩 3 个未推送的提交"）。
  - 合并后的提交信息默认取最早一条提交的标题 + 全部标题清单，可在窗口内直接编辑后再推送。
  - 命令预览会同步展示实际执行的完整命令链（reset --soft → commit → push），所见即所得。
  - 推送前会重新校验未推送提交数，若期间已被推送（少于 2 条）则自动跳过 Squash 直接推送。
  - 两项功能的新增文案均已国际化（en/zh-Hans/zh-Hant/ja-JP/ko-KR/fr-FR/de-DE/es-ES）。

## v3.11.2

### 新功能

- **mm 子仓单仓 Pull 防呆（检测 + 引导 + 逃生口）**：git mm 工作区由多个子仓组成，单独对某个子仓执行 `git pull` 会破坏子仓间版本一致性。现在在 mm 子仓内触发 Quick Pull 或 Pull 窗口时：
  - **检测**：自动判定当前仓库是否隶属某个 git mm 工作区（覆盖"mm 页签内选中子仓"与"单仓页签打开但路径位于 mm 工作区内"两种场景，向上递归查找 `.repo/.mm` 工作区根）。
  - **引导**：弹出引导窗口说明风险，默认推荐切换到所属 git mm 工作区并打开同步窗口执行 `git mm sync`，保持所有子仓版本一致。
  - **逃生口**：用户明确选择"仅拉取当前仓库"时，按普通单仓 pull 继续，不阻断有意的单仓操作。
  - 引导窗口文案已国际化（en/zh-Hans/zh-Hant/ja-JP/ko-KR/fr-FR/de-DE/es-ES 8 种语言）。

### 修复

- **补漏引导窗口描述文案的国际化**：mm 子仓 pull 引导窗口中"仅拉取当前仓库"单选框下方的描述文本（带句号版本 "Skip git mm sync and pull this repository as a standalone repository."）此前只添加了 ToolTip 用的无句号 key，导致该描述在非英文界面一直显示英文。现已在 7 个非英语语言文件中补齐该 key。
- **移除误提交的 libbiturbo.so**：`third_party/libbiturbo.so`（Linux 平台原生库）被误提交进了仓库。biturbo 原生库本就由构建期 `RestoreBiturbo` target 按编译平台从 Biturbo 仓库最新 release 直接拉取，不应纳入版本管理；且仓库中残留的 `.so` 会让 macOS 本地构建误判"已存在"而跳过拉取正确的 `.dylib`。现已删除，并在 `.gitignore` 中补齐三个平台产物（biturbo.dll / libbiturbo.so / libbiturbo.dylib）的忽略规则，防止再次误提交。

## v3.11.1

### 修复

- **过滤嵌套子仓与 Windows NUL 文件**：git mm 子仓目录下若嵌套另一个子仓（untracked 的 git worktree 目录条目），或在 mm 标签页/单仓打开时出现 Windows 保留设备名文件（NUL/CON/PRN 等），这些条目完全无法操作，现已在未暂存区过滤：
  - mm 标签页：过滤 untracked 且本身是 git worktree 且路径在 mm 子仓列表中的条目（嵌套子仓入口）。
  - 单仓打开：同样过滤 untracked 的 git worktree 目录条目，与 mm 标签页行为一致。
  - 两类场景均过滤 Windows 保留设备名文件。
  - 修复判定根因：git status 输出中 untracked（`??`）条目在 `ChangedFile.NewChangeType` 中映射为 `ChangeType.Added` 而非 `Untracked`，导致过滤条件从未命中；改用 `StatusType.Untracked` 判定并清理路径尾部斜杠。

## v3.11.0

### 新功能

- **git mm 界面重构**：git mm 页签界面布局大幅优化，与单仓界面风格统一：
  - git mm 自建状态栏融入主活动状态栏（与单仓 NotificationBar 同款样式：中间显示当前选中子仓名，左侧活动管理器按钮，右侧按当前过滤按钮）。
  - 原底部命令输出区域移除，命令输出改为浮层 Popup，点击活动管理器右侧"输出"按钮切换显隐（仅在用户主动点击时弹出，不再自动弹出）。
  - 新增命令历史按钮，与输出按钮并排；按钮 tips 国际化。

## v3.10.2

### 修复

- **git mm 子仓状态刷新与大列表渲染**：修复 git mm 打开子仓时感知不到文件变化、或只显示变化数量看不到 diff 内容的问题（根因是 git fsmonitor daemon 与 diff/status 命令口径不一致，现统一绕过 fsmonitor 并对齐 core.checkStat 配置）；修复文件数量多时未暂存树文件夹图标不绘制的问题；移除 5000 文件变更数加载阈值，有多少加载多少。
- **交付件精简**：移除发布包中冗余的语言卫星程序集文件夹（各语言文件夹内 dll 内容相同）。

## v3.10.1

### 修复

- **右键菜单文案修正**：仓库树图（Repository Overview）、Blame 视图、文件历史视图右键提交时的菜单项"在 Fork 中显示"已改为"在 ForkPlus 中显示"。该项此前残留了上游 Fork 的品牌名，未随 ForkPlus 改名。同步更新 8 种语言的翻译 key 与值。

## v3.10.0

### 新功能

- **自带 .NET 10 运行时，用户无需另装运行时**：发布包改为 **self-contained 自包含**模式，把 .NET 10 运行时（coreclr、基础类库等）直接打进发行包里。用户下载解压即可运行，不再需要先去微软官网下载安装 ".NET 10 Desktop Runtime"。
  - ForkPlus / ForkPlus.AskPass / ForkPlus.RI 三个 exe 共用同一份运行时文件（同目录加载），不重复占用空间。
  - 取舍：发行包体积由原来约 20MB 增至约 70–85MB（zip），这是打包运行时的必然代价，换来零安装依赖的体验。
  - 不做 trimming（WPF 大量使用反射，裁剪后运行时易崩）、不做 single-file（现有原生库加载逻辑依赖目录结构）。
  - 说明：仅打包了 .NET 运行时；WebView2 运行时仍依赖系统随 Edge 预装（Win10/11 默认都有），不在本次打包范围。

### 修复

- **CI 触发分支修正**：`build.yml` 的 push 触发分支由已删除的 `master-update` 改回 `master`。此前推送到 `master` 不会触发 CI 构建，只有打 tag 时才构建；现在推送 `master` 也会正常跑 CI。

## v3.9.2

### 修复

- **AI 解决冲突按钮无反应**：修复按钮点击后完全没反应的问题。此前 `_aiResolving` 标志若卡在 true（如上次请求异常退出未重置），按钮会永远静默 return。现在：
  - 正在处理中再次点击 → 弹窗提示"AI 正在解决冲突，请等待当前任务完成"，不再没反应
  - 文件/仓库未就绪 → 弹窗提示，不再静默
  - 文件路径解析失败 → 弹窗提示错误，不再静默
  - 异常退出时自动重置 `_aiResolving` 和按钮 loading 态
- **AI 解决冲突文案国际化**：修复解决冲突后显示的文字只有英文、未走国际化的问题。此前所有面向用户的文案（"AI Resolve"、"AI is not configured..."、"No conflict markers found..."、"AI returned empty content..."、"AI output still contains conflict markers..."、"AI resolved all conflicts. Apply..."、"Apply"/"Cancel" 等）都是硬编码英文字符串。现已全部改为 `PreferencesLocalization.Current` 调用，并为 8 种语言（en/zh-Hans/zh-Hant/ja-JP/ko-KR/fr-FR/de-DE/es-ES）补充翻译。

## v3.9.1

### 新功能

- **"Open in" 菜单智能推荐 IDE**：工具栏的 "Open in" 下拉菜单现在会根据当前仓库的项目类型，只显示匹配的 JetBrains IDE，不再无差别列出所有已安装的 IDE：
  - Node 仓库（有 `package.json`）→ 仅显示 WebStorm
  - Maven 仓库（有 `pom.xml`）→ 仅显示 IntelliJ IDEA
  - Android 仓库（`build.gradle` + `AndroidManifest.xml`）→ 仅显示 Android Studio（新增检测）
  - Python 仓库（`requirements.txt`/`pyproject.toml`/`setup.py`）→ 仅显示 PyCharm
  - Go 仓库（`go.mod`）→ 仅显示 GoLand
  - PHP 仓库（`composer.json`）→ 仅显示 PhpStorm
  - .NET 仓库（`*.sln`/`*.csproj`）→ 仅显示 Rider / Visual Studio
  - 识别不到项目类型 → 仅保留通用编辑器（VSCode/Cursor/Sublime 等）和终端/文件管理器
- 不匹配项目类型的 IDE（例如 Node 仓库里已装的 PyCharm）不再出现在菜单，保持菜单简洁。

## v3.9.0

### 优化

- 统一所有 AI 辅助界面（AI 解决冲突、AI 辅助开发、AI 解释代码、AI 代码检视、AI Commit Composer、AI PR 描述生成）的设计与实现，消除此前各窗口"各写一套"的重复代码与不一致体验：
  1. **统一 AI 操作按钮**：新增 `AiActionButton` 自定义控件，封装一致的样式（统一 padding、高度、字号、emoji 前缀）、加载状态管理（`SetBusy` 方法）及根据 AI 配置状态自动控制可见性。将 5 处原生 `Button` 替换为 `AiActionButton`。
  2. **抽取结果窗口基类**：新增 `AiResultWindowBase` 抽象基类，封装 ModelComboBox 初始化/切换、CSS 资源读取、Markdown→HTML 转换等共享逻辑。`AiTextResultWindow`、`AiCodeReviewWindow`、`AiCommitComposerWindow` 均继承此类，消除三份几乎相同的模型下拉初始化代码。CSS 读取和 Markdown 转换委托给 `AiStreamingWebView` 静态方法，与 `AiDevelopmentWindow` 共用同一份实现。
  3. **统一流式 Markdown 渲染控件**：新增 `AiStreamingWebView` 控件，封装 WebView2 初始化、节流渲染（避免每个 chunk 都触发 markdown→html→NavigateToString 卡顿）、滚动位置跟随（用户在底部附近时自动跟随新内容，主动上滚时不打断阅读）、错误处理与加载动画。`AiTextResultWindow` 和 `AiCodeReviewWindow` 用此控件替换各自约 250 行重复的流式渲染代码。`AiDevelopmentWindow` 的聊天气泡复用控件的静态 CSS/markdown 转换方法。`AiStreamingWebView` 还支持 `ResumeStreaming()` 用于部分重试时保留已有内容继续渲染。
  4. **统一窗口基类**：所有 AI 窗口统一继承 `CustomWindow`（`AiSuggestionPreviewWindow` 经 `ForkPlusDialogWindow` 间接继承），与程序其余界面视觉风格一致。
- 统一加载状态指示：所有 AI 界面使用一致的进度条 + 状态文字 + 取消按钮组合，替代此前各窗口手动管理 `IsEnabled`/`ToolTip` 的方式。
- `AiDevelopmentWindow` 中文硬编码字符串收口为英文资源键，并为 zh-Hans、zh-Hant、ja-JP、ko-KR、fr-FR、de-DE、es-ES 共 7 个语言文件补充翻译。
- 修复 `OpenAiLoginWindow` 标题错误显示为 "Login to GitLab" 的问题，改为 "Login to OpenAI"。

## v3.8.3

### Bug 修复

- 全面排查并修复多处可能导致应用闪退的 Bug：
  1. **[高] AI 解决冲突按钮闪退**：`MergeConflictUserControl` 和 `SideBySideMergeWindow` 中的 `AiResolveButton_Click` 是 `async void` 事件处理器，`await Task.Run` 之后直接访问 UI 元素（`AiResolveButton`、`_repositoryUserControl` 等），若用户在 AI 请求期间切换 Tab 或关闭窗口，会抛出未捕获异常导致应用闪退。修复方案：将 `async void` 拆分为 try-catch 包装器 + `async Task` 核心方法，确保所有异常被捕获并记录日志；await 后增加 `IsLoaded` 检查，控件/窗口已卸载时安全退出。
  2. **[高] 未变更文件视图空引用闪退**：`FileDiffControl.LoadUnchangedFileContent` 中 `repositoryUserControl` 来自 DependencyProperty（默认值 null），未做 null 检查直接访问 `.GitModule` 导致 NullReferenceException。`ShowUnchangedFileContentView` 同样存在 `RepositoryUserControl` 属性在异步回调期间被清空的空引用风险。均已补充 null 检查。
  3. **[中] 合并冲突面板多处空引用**：`UpdateResolveButton`（CheckBox 在 `SetConflict` 完成前被操作时 `_changedFile` 为 null）、`StageButton_Click`（链式访问 `_repositoryUserControl.Content.CommitUserControl` 未做 null 检查）、`ShaButton_Click`（`_repositoryUserControl` 和 `_changedFile` 未做 null 检查）均已补充防护。
- 顺带将 `SideBySideMergeWindow` 中 AI 解决冲突流程的 7 处原生 `MessageBox` 也替换为 ForkPlus 自定义弹窗 `MessageBoxWindow`，与 v3.8.2 保持一致。

## v3.8.2

### 优化

- 优化「AI 解决冲突」（AI Resolve）功能的弹窗体验：将 `MergeConflictUserControl` 中 AI 冲突解决流程里使用的 7 处原生 `System.Windows.MessageBox` 全部替换为 ForkPlus 自定义弹窗 `MessageBoxWindow`，使其与程序其余界面的视觉风格统一。涵盖的场景包括：AI 未配置提示、读取冲突文件失败、未检测到冲突标记、AI 请求失败、AI 返回空内容、AI 输出仍含冲突标记、应用解决内容前的确认、以及写回失败提示。确认弹窗由 Yes/No 改为「应用/取消」按钮，单按钮提示采用只读「确定」按钮，错误/警告类提示显示警告图标。

## v3.8.1

### Bug 修复

- 修复 v3.8.0 新增的"显示完整工作目录"功能存在的三个问题：
  1. 菜单项 "Show Full Working Directory" 未做国际化，非英文界面下显示英文原文。现已为 zh-Hans、zh-Hant、ja-JP、ko-KR、fr-FR、de-DE、es-ES 共 7 个语言文件补充翻译。
  2. 该视图为只读，但选中未变更文件时 Stage 按钮仍可点击。现已将 Stage 按钮在选中项全部为未变更文件（`ChangeType.Unchanged`）时置灰，避免对只读文件误触发暂存操作。
  3. 点击未变更文件时右侧视图仅显示 "File has no changes"，未展示文件内容。现已在 `FileDiffControl` 中对未变更文件特殊处理：通过 `git rev-parse HEAD` 取当前 HEAD sha，用 `GetFileContentGitCommand` 从仓库读取完整文件内容（文本走 `TextContentControl`、二进制走 `HexContentControl`/`BinaryFileContentControl`，与文件树浏览视图一致），后台线程加载避免阻塞 UI，加载期间可被切换文件取消。

## v3.8.0

### 新功能

- Commit 视图新增"显示完整工作目录文件树"选项。在文件列表的视图设置下拉菜单（View as Tree/List/CombinedList 同一处）追加一项 "Show Full Working Directory"，勾选后未变更的已跟踪文件也会出现在未暂存列表中，按目录树结构展示完整工作目录，未变更文件不显示状态图标（与变更文件的 M/A/D 等图标区分）。该选项与视图模式正交，默认关闭，关闭时行为与旧版完全一致。开启后未变更文件不参与 Stage/Discard/SaveAsPatch/StageAll 操作（菜单项在仅选中未变更文件时自动禁用），避免误操作。数据源通过 `git ls-files --cached -z` 获取全部已跟踪文件，与变更文件做差集后合并，git 调用在后台线程执行不阻塞 UI。新增 `ChangeType.Unchanged` 枚举值表示未变更文件。设置持久化到 `ShowFullWorkingDirectory` 配置项。Amend 模式下不启用此功能（staged 数据源不同，避免混淆）。

## v3.7.2

### Bug 修复

- 修复"检查远端同步状态"和"跟踪"三级菜单中，分支名含多个 `_` 时第一个 `_` 后内容丢失不显示的问题。根因是 WPF 的 `MenuItem.Header` 当为 string 时，`_` 是助记符（mnemonic）前缀：第一个 `_` 会被吞掉，其后的字符带下划线作为 Alt 快捷键。例如分支名 `dev_test_branch` 会显示成 `devtest_branch`（`t` 带下划线、第一个 `_` 消失）。修复方式：对分组 Header（远端名）和分支项 Header（分支短名）中的 `_` 转义为 `__`（WPF 渲染为单个 `_`），并把原始未转义名存入 `MenuItem.Tag` 供搜索框过滤使用，避免转义后的 `__` 干扰用户输入的 `_` 匹配。

## v3.7.1

### Bug 修复

- 修复二进制文件（约 2MB）在变更视图展开时界面卡死的问题。根因是 Hex Diff 视图的 SetContent 在 UI 线程同步执行了字节拷贝、hex 文本格式化、逐字节差异比较、MD5 计算等重活。现已将数据准备阶段移至后台线程，UI 线程只保留 AvalonEdit 文档赋值与高亮重绘（DispatcherObject 必须在 UI 线程访问）。同时加入 CancellationToken：快速切换文件或控件移除时取消未完成的加载，避免旧内容回填。
- 继续修复 1.7MB 量级二进制文件（如 mp4）展开后界面仍卡死的问题。异步化后真正的卡点是 UI 线程上 AvalonEdit 对超长 hex 文本（1.7MB 字节 → 约 8MB 文本 ×2 editor）同步重建 DocumentLine 行树。新增 256KB 单边渲染截断阈值：超过则只格式化并渲染前 256KB，末尾追加截断提示，逐字节 diff 高亮也限定在截断范围内；MD5 仍对完整字节计算（后台线程），hash 完整性不受影响。同时 UI 回调用 Dispatcher.Yield 分帧执行两侧 editor 的赋值与高亮，避免单次回调长时间占用 UI 线程。
- 再次修复 256KB 截断阈值下 1.7MB mp4 仍卡死的问题。根因有二：其一，单边渲染阈值 256KB 偏高，格式化后约 1.2MB 文本 ×2 editor 串行赋值 + WPF 首帧布局仍可达秒级阻塞；其二，HexDiffUserControl 误实现为 FileContentControl.IFileContentControlSubControl，而它实际宿主在 FileDiffControl（DiffControlContainer）下，DiffControlContainer.ShowSubView 切换子控件时只识别 IFileDiffControlSubControl，导致旧控件的取消回调永不触发、_loadCts 不被取消，旧后台 Task.Run 继续往 UI 线程投递大文本赋值，多次切换后重活排队累积成卡死。现已将单边渲染阈值降至 64KB（格式化后约 315KB 文本，AvalonEdit 处理 <80ms，绝不卡顿），并将接口修正为 DiffControlContainer.IFileDiffControlSubControl，使切换文件时正确取消未完成的异步加载。
- 进一步改为增量加载模式，彻底消除 64KB 仍偶发卡顿的问题。首屏只渲染前 16KB（格式化后约 80KB 文本，AvalonEdit 处理 <30ms，绝不卡），编辑器下方显示"加载更多"按钮，点击后后台格式化下一段 16KB 并通过 TextDocument.Insert 增量追加到文档末尾（避免整串 base.Text= 重建行树），同时刷新差异高亮范围。完整字节保留在内存供后续加载，MD5 仍对完整字节计算。按钮文案显示本次追加量与剩余未加载量。

## v3.7.0

### 新特性

- 偏好设置新增「导入/导出」页：支持将 ForkPlus 配置（settings.json、custom-commands.json、accounts.json）打包导出为 zip 文件，或从 zip 导入以在另一台机器上恢复。导出时可选是否包含账号（含 API token 等敏感凭据）。导入会覆盖当前配置并自动重启应用以生效。zip 内只接受白名单文件，防止路径穿越。

## v3.6.5

### 新特性

- 二进制文件 Hex Diff 视图新增 MD5 行：在"每行字节数"工具栏下方、"修改前/修改后"列头上方插入一行，左右两列分别显示修改前、修改后字节流的 MD5（小写十六进制），用等宽字体显示，便于快速对比两侧内容是否一致。

## v3.6.4

### 新特性

- 菜单栏「窗口 → 切换主题」从原来只能在 Light/Dark 之间 toggle 的单项，改造为与工具栏 Appearance 下拉一致的二级菜单：非纯色主题直接列出、"纯色"三级菜单装 14 套纯色主题、"自定义颜色..."单项打开自定义颜色对话框。菜单栏现在也能选到全部 22 套预设皮肤及自定义颜色。

## v3.6.3

### Bug 修复

- 修复添加账号窗口所有服务图标都显示成 Remote.png 的问题：根因是业务层 `IconKeys` 用带 `Remote.` 前缀的键（`Remote.Azure` / `Remote.Bitbucket` / `Remote.Github` / `Remote.Gitlab` / `Remote.Gitea` / `Remote.Generic`），而 XAML 资源字典里只定义了 `XxxIcon` 键（`AzureIcon` / `BitbucketIcon` 等），两套键对不上，`FindImage` 全部返回 null 退化成 `GenericRemoteIcon`。已在两个 Images 主题字典和 Geometries 字典中为每个 `Remote.Xxx` 键追加别名条目指向同一份资源，图标现在能正确区分。

## v3.6.2

### Bug 修复

- 继续修复 .NET 10 迁移后 `UseShellExecute` 默认值变更导致的功能失效：用默认编辑器打开工作区文件、打开历史版本临时文件、打开应用数据文件夹三处 `Process.Start` 均失效，现已补齐 `UseShellExecute = true`。

## v3.6.1

### Bug 修复

- 修复"在文件资源管理器打开/显示"功能失效：根因是 .NET 10 迁移后 `UseShellExecute` 默认值变为 false，工具栏"Open in File Explorer"用文件夹路径直接 `Process.Start` 时因非可执行文件抛异常失效；同时修正 `explorer /select,` 逗号后多余空格导致新版 Windows 不选中目标文件而是打开"文档"库的问题。

## v3.6.0

### 新特性

- 代码行数统计支持临时排除目录/文件：统计界面新增"排除"输入框，每行一个 glob 模式（语义同 .gitignore，如 `tests/`、`**/*.Tests/`、`bin/`），点"按排除重新统计"即可重跑 tokei 并过滤对应路径。配置不持久化，关闭即清空。

## v3.5.3

### Bug 修复

- 修复检查更新点击"下载"按钮无响应、不跳转浏览器的问题：根因是 .NET 10 迁移后 `UseShellExecute` 默认值变为 false，导致 `Process.Start` 不会唤起默认浏览器。

### 优化

- tokei（代码行数统计）改为从 hebin123456/tokei 仓库最新 release 拉取预编译二进制，不再从源码 cargo 编译，CI 构建更快、无需 Rust 工具链。
- CI 触发条件调整：master 分支 push 不再触发构建，仅 tag（`v*`）和 master-update 分支触发。

## v3.5.2

### Bug 修复

- 修复 AI 辅助开发界面 AI 回答内容过长时溢出消息容器、撑爆整页滚动的问题（单条消息 WebView2 限高 + 内部滚动）。
- 修复未配置 AI 时点开"AI 开发"弹出的原生 MessageBox 未国际化的问题，改用 ForkPlus 自带提示框，并提供"打开偏好设置"按钮直达 AI Enhancement 配置页。
- 修复 AI 总是回复"没有目录读取权限"的问题：AI 辅助开发此前没有任何文件访问能力，导致它误报无权限。现已为其提供仓库内只读文件系统访问能力。

### 新特性

- AI 辅助开发新增仓库文件系统只读访问能力：AI 可通过 `<list_dir>`/`<read_file>` 标签请求列出目录、读取文件内容，由 ForkPlus 本地执行后回填给 AI，使其能自主浏览代码、理解上下文，不再误报权限问题。
- AI 未配置提示框新增"打开偏好设置"入口，一键跳转到 AI Enhancement 标签页。

## v3.5.1

### Bug 修复

- 修复运行时缺少 `ForkPlus.AskPass.dll` / `ForkPlus.RI.dll`，导致凭据/SSH 询问弹窗无法弹出、交互式 rebase 助手无法启动的问题。

## v3.5.0

### 框架迁移：.NET Framework 4.7.2 → .NET 10

- 整个解决方案从 .NET Framework 4.7.2 迁移到 .NET 10 LTS（TFM：`net10.0-windows10.0.19041.0`，Windows-only）
- 主工程 `ForkPlus.csproj` 改为 SDK 风格工程：`Microsoft.NET.Sdk.WindowsDesktop` → `Microsoft.NET.Sdk` + `<UseWPF>true</UseWPF>`
- 子进程工程 `ForkPlus.AskPass` / `ForkPlus.RI` 同步迁移到 `net10.0-windows10.0.19041.0`
- 删除 6 个旧 Reference（PresentationCore / WindowsBase / System.Core / System.Net.Http / System.IO.Compression / System.IO.Compression.FileSystem），由 SDK 隐式提供
- 删除 `App.config`（assemblyBinding / enforceFIPSPolicy / supportedRuntime 在 .NET 10 无效）

### 跨平台原生库加载

- `Bt.cs` 引入 `NativeLibrary.SetDllImportResolver`：51 处 `[DllImport("biturbo.dll")]` 在静态构造里按 OS 重定向到 `biturbo.dll` / `libbiturbo.so` / `libbiturbo.dylib`
- `RestoreBiturbo` MSBuild target 多平台化：Windows 用 PowerShell 拉 `biturbo.dll`，Unix 用 bash + curl 按 `uname -s` 选 `.so` / `.dylib`

### 测试框架升级

- 单元测试工程 `ForkPlus.Tests` / `ForkPlus.AskPass.Tests` / `ForkPlus.RI.Tests`：`Microsoft.NET.Test.Sdk` 升级到 17.13.0，TFM 同步迁移
- 系统测试工程 `ForkPlus.AutomationTests`：FlaUI 从 3.2.0 升级到 5.0.0（API 无破坏性改动，仅移除旧 TFM + 添加 nullable 注解）
- 反射加载改用 `AssemblyLoadContext.Default.LoadFromAssemblyPath` 替代 `Assembly.LoadFrom`（.NET 10 推荐方式）
- 路径查找改用 `AppContext.BaseDirectory` 替代 `AppDomain.CurrentDomain.BaseDirectory`
- .NET 10 下 `.exe` 是 native apphost，托管代码在同名 `.dll` 中：测试工程同时拷贝 `.exe` 和 `.dll`

### 过时 API 升级

- NLog：`LayoutRenderer.Register<T>(string)` → `LogManager.Setup().SetupExtensions(s => s.RegisterLayoutRenderer<T>("..."))`
- `WebClient` → `HttpClient`（NetworkHelper.cs）；AvatarManager.cs 局部 `#pragma` 静默（事件回调模式留待后续重构）
- `PipeStream.Read` 改循环读满（修复 CA2022 inexact read bug）

### CI 工作流

- GitHub Actions 改为多平台 matrix（windows / ubuntu / macos），`fail-fast: false` 并行
- Windows runner 跑完整流程：restore → build → 单元测试 → AskPass/RI 测试 → 上传 artifact → tag 时打 release zip
- Linux/macOS runner 暂只跑 biturbo 原生库拉取冒烟测试（WPF `net10.0-windows` 在非 Windows 上无法构建完整产物）
- `setup-msbuild` / `setup-nuget` 替换为 `setup-dotnet@v4` 安装 .NET 10 SDK
- `msbuild /t:Restore` → `dotnet restore`，`msbuild /p:Configuration=Release` → `dotnet build`
- 修复 .NET 10 + WPF testhost 偶发不退出导致的 CI 误判：解析 `dotnet test` 输出中的 `Passed! - Failed: N` 判定结果

### 构建产物优化

- 7 个 csproj 全部加 `<GenerateDocumentationFile>false</GenerateDocumentationFile>`：不再生成 `*.xml` 文档注释导出文件
- `RemoveDuplicateWebView2Loader` target 重写为 `CopyWebView2LoaderToRoot`：按 `$(PlatformTarget)` 选 `win-x64/win-x86/win-arm64` 对应的 `WebView2Loader.dll` 拷到 bin 根目录，再删 `runtimes\` 子目录
- 警告清理：NoWarn 静默 WPF/INPC 模式常见无害警告（CS0067/CS0108/CS0169/CS0414/CS1522/CS0652/CS8073/CS8632/CA1416），构建日志 `0 Warning(s)`

### 环境要求变更

- Windows 10 或更高版本（不变）
- **Visual Studio 2022 17.13+，或 .NET 10 SDK（含 Windows Desktop runtime）**
- Git 2.31 或更高版本（不变）
- git-mm 3.0 或更高版本（不变）


## v3.4.1

### Bug 修复

- 修复外观下拉"纯色"二级菜单无法展开的问题
- 修复图片 diff 视图模式按钮（Side-by-Side / Swipe / Onion Skin）未国际化的问题
- 修复 Hex Diff 顶部"源/目标"标签未与下方编辑器对齐，并改名为更直观的"修改前/修改后"
- 修复 Reflog History 窗口列头及"View Reflog..."菜单项未国际化的问题
- 修复重启 ForkPlus 后撤销栈为空时无法打开 Reflog History 界面的问题
- 修复 Reflog 跳转对话框（Jump to HEAD to xxxx / This will reset your xxxx）未国际化的问题
- 修复 commit 完成后撤销按钮未激活的问题
- 修复「Compose WIP into commits...」快捷键与「Commit & Push」重叠的问题，改为 Ctrl+Alt+Enter
- 修复撤销/重做过程中状态栏标题（Stage / Unstage / Reset File / Delete 'X' / Add remote 'X' 等）未国际化的问题

### 新特性

- 图片等二进制 diff 新增 Hex 视图切换按钮，可用 side-by-side 十六进制对比原始字节
- 工具栏新增独立的 Reflog 按钮，始终可用（不依赖撤销栈状态）


## v3.4.0

### Layer 2：工作区级快照（追平 Tower）

v3.3.0 只能 undo HEAD 移动类操作（commit/checkout/reset 等）。v3.4.0 把 discard/stage/unstage/delete branch 这 4 类工作区高频操作也纳入 Undo/Redo 栈，追平 Tower 的工作区级 undo 能力。

#### 数据结构扩展：UndoEntry 增加 PreOperationStashSha

- **`UndoEntry` 新增第 5 字段 `PreOperationStashSha`**：操作前用 `git stash create --include-untracked` 抓的工作区快照 sha。
  - 工作区干净时为 null（HEAD 移动类操作通常如此，节省一次 stash apply）
  - 失败时为 null（降级到 v3.3.0 行为，只恢复 HEAD）
  - Undo 时用 `git stash apply --index <sha>` 恢复工作区 + index 状态
- **向后兼容**：构造函数第 5 参数默认 null，v3.3.0 调用方无需修改。

#### 命令扩展

- **`SnapshotGitCommand`**：新增 `ReadStashCreate` 调 `git stash create --include-untracked`（git < 2.35 回退到不带该选项）。从 2 次 git 进程 → 3 次。
- **`RestoreSnapshotGitCommand`**：新增第 3 步，如有 `PreOperationStashSha` 调 `git stash apply --index`。失败不阻断（HEAD 已恢复，工作区冲突让用户手动解决）。

#### 4 类工作区操作纳入 Undo/Redo

| 操作 | 修改前 | 修改后 | Undo 行为 |
|---|---|---|---|
| Discard 文件变更 | `JobQueue.Add`（不进栈） | `AddUndoable` | stash apply 恢复被丢弃的变更 |
| Stage 文件 | `JobQueue.Add`（不进栈） | `AddUndoable` | stash apply --index 恢复 stage 前的 index 状态 |
| Unstage 文件 | `JobQueue.Add`（不进栈） | `AddUndoable` | stash apply --index 恢复 unstage 前的 index 状态 |
| Delete local branch | 直接 Execute（无队列） | `AddUndoable` | stash apply + reset 恢复分支引用和工作区 |
| Delete remote branch | 直接 Execute（无队列） | `AddUndoable` | 恢复本地 tracking ref（远程需 push 重建） |

修改文件：
- `DiscardChangedFilesCommand.cs`：`JobQueue.Add` → `AddUndoable`，返回 `discardResult`
- `ToggleFileStageCommand.cs`：Stage 和 Unstage 两处 `JobQueue.Add` → `AddUndoable`
- `RemoveLocalBranchWindow.xaml.cs`：`JobQueue.Add` → `AddUndoable`，用 `finalResult` 跟踪多分支结果
- `RemoveRemoteBranchWindow.xaml.cs`：同上

### UX 增强：Reflog 视图

v3.3.0 的 Undo 下拉只能看栈内 50 条历史。v3.4.0 新增 Reflog 视图，让用户能看到完整 reflog（默认 200 条），包括超栈深度（LostCount）以外的历史，并能从任意历史状态恢复。

#### 新增 ReflogWindow

- **新建 `ReflogWindow.xaml` + `.xaml.cs`**：非模态工具窗口（可同时操作仓库和看 reflog）。
- **ListView 展示**：Index（HEAD@{N}）/ SHA 前 8 位 / Operation / Commit Subject / Time（本地时区）。
- **`UndoIndexStore` left-outer join**：命中索引显示 UI 友好操作名（如 "Commit 'fix: bug'"），未命中降级显示 reflog 原生 subject（如 "commit: fix: bug"）。
- **双击跳转**：弹窗确认后走 `AddUndoable("Jump to HEAD@{N}", reset --hard <sha>)`，让用户能 Undo 回到跳转前状态。
- **Refresh 按钮**：重新加载 reflog。

#### 工具栏入口

- **Undo 下拉菜单底部**加 "View Reflog..." 入口（始终可见，让用户能看完整 reflog 历史 + 跳转）。
- **Redo 下拉菜单底部**对称加上同样入口。
- `ShowReflogWindow` 方法非模态打开（`window.Show()` 而非 `ShowDialog()`）。

#### ReflogEntry 扩展

- **`ReflogEntry` 新增 `TimestampUtc` 字段**：解析 `git reflog --pretty=%H%x00%gs%x00%s%x00%ci` 的第 4 字段。
  - `%ci` 格式：`yyyy-MM-dd HH:mm:ss ±zz`，解析为 UTC DateTime。
  - 解析失败静默返回 null（不抛出），其他字段仍正常解析。
- **`ReflogHistoryProvider.ReadHeadReflog`**：reflog 格式从 3 字段扩展到 4 字段（增加 `%ci`）。

### Ctrl+Z 快捷键（v3.0.0 已实现，本次验证）

- **Ctrl+Z** → Undo（`UndoCommand.Shortcut`，v3.0.0）
- **Ctrl+Shift+Z** → Redo（`RedoCommand.Shortcut`，v3.0.0）
- **Ctrl+Y** → Redo（`RedoCommand.SecondaryShortcut`，v3.0.0）
- **作用范围**：主窗口内有效（WPF `CommandBindings`，不抢其他应用快捷键）。`MainWindow.InitializeKeyBindings()` v3.0.0 已注册，本次仅验证无需重做。

### 单元测试

- **`UndoRedoStackTests` 新增 5 个 PreOperationStashSha 测试**：默认 null / 显式赋值 / WithOperationName 保留 / null 归一化 / 栈操作中保持完整。
- **`ReflogHistoryProviderTests` 新增 5 个 TimestampUtc 测试**：+0800 时区解析 / +0000 时区解析 / 老格式无时间 / 空时间 / 格式错误静默返回 null。
- **新增 `ReflogViewItemTests`**（14 个测试）：IndexDisplay 格式 / ShaDisplay 截断 / 短 sha / 空 sha / OperationName 传递 / null 归一化 / CommitSubject / TimeDisplay 本地时间转换 / 空 timestamp。

### 设计说明

- **stash create 而非 write-tree**：`git stash create --include-untracked` 是 git 原生命令，能完整捕获 tracked + untracked 文件变更 + index 状态，且不写入 stash list（悬空 commit，对仓库无副作用）。
- **stash apply 失败不阻断**：HEAD 已恢复是核心目标，工作区冲突让用户手动解决（避免强行 reset 丢数据）。
- **Reflog 视图非模态**：用户可以同时操作仓库和看 reflog，符合工具窗口使用习惯。

## v3.3.0

### 重构：Undo/Redo 分层架构

把 Undo/Redo 系统从「单一内存快照栈」改造为「reflog 真相源 + 索引文件元数据」的分层架构，对标 Sublime Merge 的持久化机制。**完全打破旧代码**：删除 `RepositorySnapshot`，用更轻量的 `UndoEntry` 替代。

#### Layer 1：reflog 作为真相源（持久化 + CLI 兼容）

- **新增 `ReflogHistoryProvider`**：读取 `git reflog HEAD --pretty=format:%H%x00%gs%x00%s`，解析为 `List<ReflogEntry>`，NUL 分隔字段避免 commit message 换行干扰。
  - reflog 是 git 原生持久化的（`.git/logs/HEAD`，默认保留 90 天），跨会话保留 + CLI 操作天然兼容 + 无栈深度限制。
  - 默认读取最近 200 条（防止超大 reflog 拖慢 UI）。
  - 读取失败永不抛出，返回空列表（不阻断 Undo/Redo）。

#### Layer 0：索引文件保留 OperationName

- **新增 `UndoIndexStore`**：读写 `.git/forkplus-undo-index.json`，存储 `{HeadSha → UndoIndexEntry}` 映射，为 reflog 条目附加 UI 友好的操作名（如「Commit 'fix: bug'」「Checkout 'feature/x'」）。
  - **位置**：`.git/forkplus-undo-index.json`（与 reflog 同生命周期，clone 后是空的）。
  - **原子写入**：先写 `.tmp` 再 rename，避免崩溃导致文件损坏。
  - **文件损坏静默恢复**：JSON 解析失败时删除文件重建，不阻断 Undo/Redo。
  - **容量上限**：默认 500 条，LRU 淘汰（按 TimestampUtc 排序删最早的）。
  - 索引与 reflog 不同步时降级显示 reflog 原生 message（如 `commit: fix: bug`），不报错。
- **新增 `UndoIndexEntry`**：4 字段（HeadSha / OperationName / TimestampUtc / OperationType）。`OperationType` 预留给 v3.4+ 的 UI 图标。

#### 数据结构精简：UndoEntry 替代 RepositorySnapshot

- **新增 `UndoEntry`**：4 字段（HeadSha / CurrentBranchName / OperationName / TimestampUtc），替代旧 `RepositorySnapshot` 的 11 字段。
  - HEAD sha 是恢复真相源，所有 ref 状态都跟着 sha 走。
  - OperationName 通过 UndoIndexStore 持久化到 `.git/forkplus-undo-index.json`。
  - 当前分支名用于 Undo 后切回原分支（避免进入 detached HEAD）。
  - 含 `WithOperationName()` 副本方法，支持「先抓快照、后赋名」场景。
- **删除 `RepositorySnapshot`**（含 `RepositorySnapshotTests`）：不再保存 branch list / tag list / stash list / ORIG_HEAD / IsWorkingTreeDirty / ChangedFilesCount 等 11 字段。
  - 旧版重建分支 / tag / stash 的逻辑反而可能产生副作用（如重建已被用户故意删除的分支）。
  - 这些状态在 Undo 时由 reflog 兜底恢复，无需在快照里冗余保存。

#### 命令简化

- **`SnapshotGitCommand`**：从 7 次 git 进程调用简化为 2 次（`git rev-parse HEAD` + `git symbolic-ref --short -q HEAD`），性能提升 ~70%（大仓库尤其明显）。
- **`RestoreSnapshotGitCommand`**：从 5 步组合命令（checkout + reset --hard + 重建分支 + 重建 tag + 重建 stash）简化为 2 步（checkout 切回原分支 + `git reset --hard <sha>`）。

#### UI 层适配

- **`RepositoryUserControl.AddUndoable`**：操作成功后写入 `UndoIndexStore.Record(...)`，把 OperationName 持久化到 `.git/forkplus-undo-index.json`。
- **`RepositoryUserControl.IsWorkingTreeDirty()`**：实时调 `git status --porcelain` 检测工作区是否 dirty，替代旧 `RepositorySnapshot.IsWorkingTreeDirty` 字段。
- **`ToolbarUserControl`**：4 处 `RepositorySnapshot` 引用改为 `UndoEntry`，下拉历史列表 / JumpUndoTo / JumpRedoTo 签名同步更新。

#### 单元测试

- **重写 `UndoRedoStackTests`**：20 个测试覆盖栈空 / MaxDepth / LostCount / JumpTo / CancelLastRecord 等纯逻辑，新增 3 个 UndoEntry 数据结构测试（null OperationName 归一化、WithOperationName 副本）。
- **新增 `ReflogHistoryProviderTests`**：11 个测试覆盖 ParseLine 各种输入（合法行 / 缺字段 / 空行 / 短 sha / 多 NUL 字段 / amend / checkout 类 subject）。
- **新增 `UndoIndexStoreTests`**：19 个测试覆盖 GetIndexPath / Load / Record / Lookup / 容量淘汰 / 文件损坏恢复 / 空文件 / 跨实例持久化 / 特殊字符 / 原子写入不留 .tmp。用临时目录 + 真实 GitModule 实例，不依赖真实 git 进程。

### 设计决策（v3.4+ 待办）

- **Layer 2（工作区级快照）**：追平 Tower 的 discard / stage / 删 branch undo 能力，待 v3.4 实现。
- **UX 增强**：Reflog 视图（与 reflog 兜底联动）、全局 Ctrl+Z 快捷键、Reflog 视图入口，待 v3.4 实现。

## v3.2.0

### 新特性

- **AI Commit Composer（WIP 拆分）**：在 Commit 下拉菜单中新增「Compose WIP into commits...」入口，一键把当前所有 staged 文件按逻辑分组拆成多个独立 commit。
  - **AI 流式生成方案**：调 OpenAI Chat Completions API（流式 SSE），让 AI 根据 staged diff 把文件归类成多个 commit 分组，每个分组给出 subject / body / files / reason，diff 体量超 30000 字符时自动截断防爆 token。
  - **三栏预览窗口**（`AiCommitComposerWindow`）：左栏列出所有 commit 分组、中栏列出选中分组包含的文件、右栏可编辑 subject / body；AI 给出但未匹配到 staged 文件的路径会以橙色「(not staged)」标识；底部提示「N 个 staged 文件未分配到任何分组」，方便用户核对。
  - **可编辑 + 可撤销 + 可取消**：用户可在右栏修改任意分组的 subject / body；分组 subject 为空时会弹窗拦截（git 不允许空 message）；执行期间进度条 + 状态文本实时反馈（如「Composing commit 2/5: refactor auth module」），可随时点 Stop 中止。
  - **执行流程**：点 Apply All 后用 `ComposeWipCommitsGitCommand` 按「先 `git reset HEAD --` 清空 staging，再逐组 stage + commit」顺序执行；空仓库（无 HEAD）时容错忽略 `ambiguous argument 'HEAD'` 错误；任一分组失败立即中止，已提交分组不回滚（与手动 commit 行为一致）。
  - **集成 Undo/Redo 栈**：用 `RepositoryUserControl.AddUndoable` 包裹整批 commit，与 v3.0.0 引入的 Undo/Redo 栈联动，用户可一键撤销整批拆分。
  - **模型下拉**：标题栏内置 AI 模型下拉，复用 AI Review 设置，与 AI Development / AI Code Review / AI Text Result 窗口行为一致。
  - **路径匹配鲁棒性**：AI 给出的路径与 staged 文件路径可能存在大小写 / 分隔符差异，`WipCommitPlan.RebuildMatchedFiles` 用 `NormalizePath`（替换 `\\` 为 `/`、`TrimEnd('/')`、`ToLowerInvariant`）做归一化匹配；重命名 / 复制文件的 `OldPath` 也加入索引，让 AI 给出的旧路径也能命中。
  - **JSON 解析鲁棒性**：`ExtractJsonArray` 用状态机遍历字符串字面量，正确处理嵌套方括号和 markdown 围栏；支持 `{ "groups": [...] }` 和直接 `[...]` 两种格式。
- **国际化**：8 种语言（简中 / 繁中 / 日 / 韩 / 法 / 德 / 西 / 英）补齐 AI Commit Composer 相关 26 条文案。

## v3.1.1

### 新特性

- **外观菜单 - 纯色二级菜单**：将原来平铺在外观下拉里的紫色、绿色主题收拢到「纯色」二级菜单中，并新增 5 种纯色配色（红、橙、黄、青、蓝），每种都有浅色 / 深色两个变体，按彩虹色排序（红→橙→黄→绿→青→蓝→紫）。父菜单「纯色」与子菜单中当前选中的颜色都会打勾。
- **Hex Diff - 左右行对齐**：二进制对比界面工具栏新增「左右行对齐」复选框，默认勾上。勾上时左右两个 HexEditor 同步滚动 —— 一侧拉到第 N 行，另一侧立即跟随到第 N 行。采用 100ms 防抖 + 重入守卫，避免两侧相互触发滚动事件形成回环。

### 修复与改进

- **Undo/Redo 默认开启**：`UndoRedoEnabled` 默认值从 `false` 改为 `true`，新用户开箱即用，无需手动到偏好设置中勾选。
- **Undo/Redo 开关文案国际化**：偏好设置中 `Enable Undo/Redo (experimental, may impact performance on large repos)` 此前为硬编码英文，现已本地化到 8 种语言。
- **修复提交后状态栏一直转圈 / 取消不掉**：用户启用 Undo/Redo 后提交一个文件，撤销栈里已出现该提交，但状态栏仍显示「Commit 1 File」并一直转圈、无法取消。根因是 Job 状态机在取消信号与完成信号之间存在多处覆盖漏洞，本次系统性修复：
  - `JobMonitor.Update` / `Success` / `Fail` 在 `_state == Canceled` 时直接返回，不允许把 Canceled 改回 InProgress / Succeeded / Failed（否则取消信号被吞掉，状态栏继续转圈、Job 实际完成、栈里仍入 entry）。
  - `JobQueue.Schedule` 用 `try/finally` 包裹 `job.Run()`，确保 action 抛异常时 Job 也能从 `_runningJobs` 移除、`Status` 置为 `Finished`，否则 `IsIdle` 永远为 `false`、状态栏永远转圈。
  - `RepositoryUserControl.AddUndoable` 在 action 返回后检查 `monitor.IsCanceled`，已取消时调用 `CancelLastRecord` 弹出栈顶 entry，避免栈里留下「已取消但未弹出」的孤儿。
  - `CommitCommand` 在 commit 成功回调里加 `!monitor.IsCanceled` 守卫，已取消时不再调 `monitor.Success(null)`。

## v3.1.0

### 新特性

- **Binary / Hex Viewer**：为二进制文件新增 Hex 视图，复用 AvalonEdit 的虚拟化、选中、搜索能力，替代原先仅显示文件大小的 "Binary file" 占位符。
  - **单文件 Hex 视图**（`HexContentControl` + `HexEditor`）：点击工作区或提交里的任意二进制文件（图片除外，<=10MB 自动加载，>10MB 仍走原 Binary 视图），即以 Offset / Hex / ASCII 三列展示。工具栏支持：
    - 字节宽度切换（8 / 16 / 32 字节每行）
    - 显示/隐藏 ASCII 列、显示/隐藏 Offset 列
    - 搜索（支持 ASCII 文本或十六进制字节，如 `41 42`）
    - 复制选中原始字节到剪贴板
  - **Hex Diff 视图**（`HexDiffUserControl`）：二进制文件的 Diff 不再只显示两侧大小，而是 side-by-side 展示两份字节流，逐字节比较，差异字节以金色（Gold）背景高亮。<=10MB 的二进制 diff 自动加载 Hex 视图，超过则回退到原 `BinaryDiffUserControl`。
  - **三列着色**（`HexColorizer`）：Offset 列灰色、Hex 列蓝色（高位）/暗红色（低位）、ASCII 列绿色；不可打印字符显示为 `.`；差异字节在 Hex 列与 ASCII 列同时加背景。
  - **设置持久化**：在偏好设置中新增 `HexViewBytesPerRow` / `HexViewShowAscii` / `HexViewShowOffset` 三项，记忆用户上次选择的字节宽度和列显示偏好，单文件视图与 Diff 视图共享设置。
  - **头部工具栏**：新增 `FileControlHeaderMode.Hex` 枚举值，Hex 视图下隐藏 Text/Image 工具栏按钮（Hex 视图自带工具栏），仅显示文件路径。
- **国际化**：8 种语言（简中 / 繁中 / 日 / 韩 / 法 / 德 / 西 / 英）补齐 Hex 视图相关文案（Bytes per row / Show ASCII / Show offset / Source / Destination / Search / Copy as raw bytes）。

## v3.0.4

### 修复与改进

- **Undo/Redo 总开关（默认关闭）**：在偏好设置 → 通用 tab 新增 "Enable Undo/Redo" 复选框，默认不勾选。关闭时 `AddUndoable` 直接走原始 `JobQueue.Add`，跳过所有快照抓取逻辑，性能回到 v3.0.0 之前的水平。需要 Undo/Redo 功能的用户可手动开启。
- **Undo/Redo 性能优化**：修复"提交一条信息要转很久、取消也停不下来"的卡顿问题。根因是 `AddUndoable` 在 UI 线程同步抓取 7 次 git 进程快照（包括 `git status --porcelain`，大仓库很慢），且不响应取消。优化后：
  - 开关开启时，`TakeSnapshot` 推迟到 Job 内（后台线程）执行，UI 线程立即返回，不再阻塞
  - 在抓快照阶段检查 `monitor.IsCanceled`，用户取消时立即跳出，不再卡死
- 工具栏 Undo/Redo 按钮根据开关显示/隐藏（关闭时 Collapsed），设置变更后立即刷新

## v3.0.3

### 修复与改进

- **Undo/Redo 图标改为 PNG 资源**：原先用 `Viewbox+Path` 矢量绘制（v3.0.2 改用 Material Design path 但仍是矢量），与工具栏其他按钮（Fetch/Pull/Push/Stash 均为 40×40 PNG 资源）风格不一致。本次新增 4 个 PNG 资源 `Undo.png` / `UndoDark.png` / `Redo.png` / `RedoDark.png`（40×40 RGBA，light=#797979、dark=#CFCFCF，与现有图标颜色规范一致），并在 `Images.Light.xaml` / `Images.Dark.xaml` 注册 `UndoIcon` / `RedoIcon` 资源，工具栏按钮改用 `Image` + `DynamicResource` 引用，行为与 Fetch/Pull/Push/Stash 完全一致（主题切换时自动跟随 light/dark 版本）。

## v3.0.2

### 修复与改进

- **Undo/Redo 图标重绘**：原先的矢量图标（简单弧形 + 三角形箭头）过于粗糙。改用 Material Design 标准的 undo/redo 图标（24×24 viewBox，filled 风格，弯曲箭头更精细），在 20×20 工具栏尺寸下更清晰、与业界习惯一致。
- **Undo/Redo 性能优化**：合并 `SnapshotGitCommand` 和 `RestoreSnapshotGitCommand` 里的冗余 git 进程调用：
  - `git status --porcelain` 从 2 次合并为 1 次（同时拿 `IsWorkingTreeDirty` 和 `ChangedFilesCount`）
  - `git for-each-ref` 从 2 次合并为 1 次（`refs/heads/` + `refs/tags/` 一次拿全，按 `%(refname)` 前缀分发）
  - 每次 Undo/Redo 减少约 3 次 git 进程启动（小仓库约省 150-450ms），缓解"Redo 后状态栏转圈"的卡顿感。

## v3.0.1

### 修复与改进

- **Undo/Redo 工具栏按钮对齐**：按钮样式从 `ToolbarButton` 改为 `StashToolbarButtonStyle`，与 Stash 按钮组视觉一致（左圆角 + 右侧 dropdown 形成"按钮组"整体感）；图标用 `Viewbox` 包裹并限定为 20×20 + `Stretch=Uniform`，与其他按钮（Fetch/Pull/Push/Stash 都是 20×20 Image）大小对齐。
- **右键"AI 解释提交..."位置调整**：移到"还原提交"下面、"另存为补丁..."上面，符合"AI 操作紧跟相关 Git 操作"的菜单分组约定。
- **AI 文本结果窗口（AI 解释 commit / AI 生成 PR 描述）加模型下拉**：在 Copy 按钮左侧新增模型下拉，列表从 `/v1/models` 拉取，切换后立即保存到设置并生效，下次请求使用新模型；与 AI Development / AI Code Review 窗口行为一致。
- **国际化补齐**：`Copy result to clipboard`、`Stop the current AI task`、`Select AI model` 在 AiTextResultWindow 此前为硬编码英文，现已本地化到 8 种语言。

## v3.0.0

### 新特性

- **Undo / Redo 任意 Git 操作**：参考 GitKraken / Tower，引入仓库级 Undo/Redo 能力，覆盖 commit / checkout / reset / merge / rebase / cherry-pick / revert / create branch / create tag / stash 等所有写操作。每次写操作执行前抓取 HEAD/分支/tag/stash 状态快照入栈，失败不入栈，Undo 时按快照恢复。
- **工具栏 Undo/Redo 按钮组**：在工具栏 Stash 按钮组后新增 Undo / Redo 按钮，旁边的下拉箭头展开历史列表，可直接跳转到任意一步。
- **Undo/Redo 快捷键**：`Ctrl+Z` 撤销，`Ctrl+Shift+Z` 或 `Ctrl+Y` 重做。
- **dirty 工作区弹窗**：Undo/Redo 前若工作区有未提交变更会弹窗询问，可选择先 stash 再恢复，避免误丢工作区修改。
- **已 push commit Undo 弹窗**：Undo 一个已推送到远端的 commit 时弹窗询问处理方式（仅本地 Undo / 本地 Undo + 强制推送 / 取消），防止误改远端历史。
- **超栈深度提示**：Undo 栈上限 50 步，超出丢弃最底部并在下拉历史底部提示「X 个早期操作未在历史中（可通过 reflog 恢复）」。
- **跨会话不持久化**：关闭重开仓库清空 Undo/Redo 栈，避免基于过期快照恢复。

### 国际化

- 8 种语言（简中 / 繁中 / 日 / 韩 / 法 / 德 / 西 / 英）补齐 Undo / Redo / Undo History / Redo History / (unknown) / dirty 弹窗 / 已 push 弹窗 / 超栈深度提示 等文案。

## v2.2.3

### 修复

- **AI 输出内容宽度自适应**：修复 AI Explain / AI 生成 PR 描述等窗口的 markdown 渲染 CSS 中 `max-width: 780px` 硬编码导致窗口拉宽后内容右侧留大片空白的问题，改为 `max-width: 100%` 跟随容器宽度。

## v2.2.2

### 新特性

- **AI 解释 commit 右键菜单**：在所有提交列表（commit 列表 / stash 列表）的右键菜单中，"与本地变更比较"下方新增「AI Explain Commit...」选项，无需进入 commit 详情页即可让 AI 解读任意 commit。AI 未配置时菜单项置灰。
- **部分文件贮藏 AI 命名**：选择若干文件贮藏（Partial Stash）对话框新增「🤖 AI」按钮，根据所选文件相对 HEAD 的 diff 自动生成 stash message，与全量贮藏对话框能力对齐。

### 优化

- **AI Explain 按钮国际化**：commit 详情页的「🤖 AI Explain」按钮文本原为硬编码英文，现按 UI 语言本地化显示（8 种语言）。

## v2.2.1

### 新特性

- **Cherry-pick / Revert 冲突预检**：Cherry-pick 和 Revert 对话框打开时自动用 `git merge-tree` 做无副作用的 3-way merge 预演，在对话框底部状态栏显示「可以无冲突完成」或「将产生冲突」，让用户在执行前心里有数。Cherry-pick 多 commit 场景对每个 commit 逐个预检，任一会冲突即整体提示冲突。

## v2.2.0

### 新特性

- **AI 解释 commit**：commit 详情页新增「🤖 AI Explain」按钮，AI 流式输出该 commit 的概述、变更内容、动机和影响，方便快速理解陌生提交。
- **AI 自动命名 stash**：保存贮藏对话框新增「🤖 AI」按钮，根据工作区 diff 自动生成简洁的 stash message，流式写入输入框。
- **AI 生成 PR 描述**：分支/commit range 右键 AI 菜单新增「Generate PR Description...」，基于 commit 列表和聚合 diff 流式生成结构化 PR 描述（概述/变更内容/测试建议）。

### 优化

- **AI 协助冲突解决扩展到冲突列表**：合并冲突列表页每个文件新增「🤖 AI Resolve」按钮，无需打开三方合并窗口即可一键让 AI 解决该文件所有冲突；SideBySideMergeWindow 的 AI 解决逻辑提取到 OpenAiService 公共方法复用。

## v2.1.5

### 新特性

- **仓库树图问号提示**：仓库树图弹窗标题左侧新增问号图标，鼠标悬停显示说明，解释视图用途、面积含义、操作方式等，支持 8 种语言。

### 优化

- **AI 代码检视流式输出滚动跟随**：流式输出时滚到底部查看新内容，下一个内容块到达后自动跟随最新内容，不再弹回顶部；用户主动上滚浏览历史时保持阅读位置不打断。

### 其他

- 删除 docs 目录下的用户手册。

## v2.1.4

### 修复

- **空仓库无限加载**：`git init` 完毕的新仓库用 ForkPlus 打开不再无限转圈卡死。
- **空仓库状态显示"分离 HEAD"**：空仓库状态栏正确显示当前 branch 名（如 master），不再误显示为"分离 HEAD"。
- **空仓库新建文件夹感知不到**：空仓库在工作区新建文件/文件夹后能正常检测显示，与 `git status` 行为一致。

## v2.1.3

### 新特性

- **自定义颜色导入/导出**：自定义颜色对话框新增"导入颜色"和"导出颜色"按钮，支持 JSON 格式的颜色配置文件，方便分享和备份配色方案。导入时严格校验文件格式（schema、颜色 key 白名单、hex 颜色合法性），格式不对阻止导入并提示具体错误。

## v2.1.2

### 修复

- **随机配色时 Diff 颜色不动**：点击 Random Palette 后 Diff 相关颜色项正常随机变化。
- **换色不立即落盘**：换色后立即保存到 settings.json，关闭/重启不丢失。
- **换色后主界面不刷新**：换色后主界面立即刷新生效，无需重启应用（核心刷新机制重写，模仿主题切换的强力刷新）。

### 优化

- 移除自定义颜色对话框的 OK/Cancel 按钮（换色实时落盘后已失去语义）。
- 注释掉 CI 中的系统测试步骤（windows-latest runner 无交互式桌面会话，WPF UIA 不稳定）。

## v2.1.0

### 新特性

- **用户自定义颜色**：在多预设皮肤基础上，支持对任意皮肤的颜色进行自定义覆盖。主题菜单新增"自定义颜色..."入口，提供 18 个核心颜色的 hex 输入和颜色选择器，改动即时生效，持久化到 settings.json。

## v2.0.0

### 新特性

- **多预设皮肤系统**：从只有 Light/Dark 两个硬编码主题升级为可扩展的多预设皮肤架构，内置 8 套皮肤（Light/Dark/Solarized Light/Solarized Dark/GitHub Light/GitHub Dark/Dracula/Monokai）。兼容旧 settings.json。

## v1.7.0

### 新特性

- **代码行数统计**：仓库统计面板新增代码行数统计区域，集成 tokei 支持 200+ 语言，区分 code/comments/blanks。支持统计当前工作区或历史 commit/分支/tag 快照，提供饼图 + 列表双视图，按占比和明细两个角度看语言分布。
- **分支右键"代码统计"入口**：本地分支右键菜单新增"Code statistics..."，点击以该分支为初始 ref 打开统计窗口并自动滚动到代码行数区域。

## v1.6.4

### 修复

- **仓库树图点击崩溃**：在 Repository Overview 窗口点击文件夹后不再整体崩溃；打开窗口加载完成后也不再崩溃。

### 新特性

- **贡献热力图图例与统计摘要**：贡献热力图下方新增色阶图例（Less/More）和统计摘要（总提交数/最长连续提交天数/最活跃日期）。

## v1.6.3

### 新特性

- **贡献热力图**：统计面板新增 GitHub 风格的 53 周 × 7 天提交热力图，一眼看出近一年的提交活跃度分布，支持按作者统计当天提交数。

## v1.6.2

### 优化

- **跟踪右键改为二级菜单 + 分支级搜索框**："跟踪"右键菜单改为按远端分组的二级菜单，分支那一级顶部加搜索框置顶不受滚动影响，跟踪和检查远端同步状态都复用此模板。

## v1.6.1

### 修复

- **远端同步状态弹窗布局拥挤**：图标和文字不再挤在一起。
- **检查更新"已是最新版本"未显示版本号**：现在显示当前版本号。
- **git mm 子仓变更数量"从有到无"**：子仓变更数字短暂显示后不再变成 0。
- **git mm 子仓视图左侧树/未暂存区为空**：子仓自身的变更不再被误过滤。
- **远端同步状态弹窗显示 `[Dialog Description]` 占位符**：占位符不再暴露。

### 优化

- **"检查 Fork 同步状态"改为"检查远端同步状态"**：表述更准确，不限于 fork 工作流。
- **远端同步状态改为二级菜单选择远端分支**：用户显式选择目标远端分支，立即弹框显示检测中。

### 新特性

- **git mm 子仓右键"作为独立仓库打开"**：子仓 tab 右键菜单新增选项，点击用单仓方式新开一个 tab。

## v1.6.0

### 新特性

- **AI 解决合并冲突**：合并冲突解决窗口新增「🤖 AI Resolve」按钮，一键让 AI 合并两侧变更并解决全部冲突。
- **Fork 工作流同步冲突预检**：push 前预检本地分支与 upstream 目标分支是否会冲突，三态结果展示（安全推送/建议同步/有冲突）。
- **Commit 面板 Gitmoji**：commit subject 输入 `:` 时弹出 gitmoji emoji 选择器（如 `:bug:` → 🐛）。
- **AI 辅助开发对话 Markdown 渲染 + Emoji 彩色显示**：AI 回复改用 WebView2 渲染 Markdown，emoji 显示为彩色。

## v1.5.8

### 修复

- **变更数量大时暂存区/未暂存区被强制平铺**：变更文件数达到 5000 时不再从用户选择的树状自动降级为平铺。

## v1.5.7

### 修复

- **git mm 子仓变更仍不显示**：v1.5.6 修复无效，子仓状态检测命令对齐单仓变更列表参数（含 untracked 文件）。

### 易用性

- **子仓页签右键"打开 git mm 仓"快捷入口**：单仓方式打开的子仓页签右键可快捷跳转到对应的 git mm 页签。

## v1.5.6

### 修复

- **git mm 视图子仓变更不显示**：子仓状态检测命令对齐单仓脏检查参数，规避锁竞争和 fsmonitor 误判。

### 重构

- **AI 代码检视页面**：新增模型下拉选择、状态栏进度承载、流式实时输出、Stop 按钮取消任务、排队/重试状态外显。

## v1.5.5

### 修复

- **git 命令预览过长挤掉确认按钮**：对话框的 git 命令预览区限制最大高度并加滚动条，确认按钮不再被裁出可视区。

## v1.5.4

### 修复

- **AI 排队场景返回错误码**：v1.5.3 修复只对非流式路径生效，本次彻底修复流式路径（影响 AI 辅助开发 + AI 代码检视 + commit 消息生成）。

## v1.5.3

### 优化

- **AI 辅助开发体验**：新增模型下拉选择、需求队列不阻塞输入、停止任务按钮、正确处理排队场景、上下文超长自动压缩、commit 消息即时写入。

## v1.5.2

### 优化

- **AI 辅助开发界面**：AI 按钮迁移到顶部工具栏，对话增加记忆支持连续追问，新增清空按钮和欢迎信息。

### 修复

- **检查更新按钮无反应 + 504 网关超时**：改为"先弹窗后检测"交互，独立 HttpClient 直连 GitHub API 避免系统代理 504。

## v1.5.0

### 新特性

- **自动检测更新**：启动后自动检测新版本（默认 24 小时间隔），帮助菜单新增"Check for Updates..."主动检测，发现新版本时弹出提示窗口。

## v1.4.7

### 优化

- **AI 开发窗口改用流式输出**：AI 生成的文本逐 chunk 实时追加到聊天气泡，不再卡一段时间无输出。
- **AI 开发新增"撤销 AI 修改"按钮**：AI 修改文件后可一键撤销，无需手动 `git checkout`。
- **国际化补全**：AiDevelopmentWindow 中文字面量补齐 7 种语言翻译。

### 修复

- **`PathHelper.GetParent` 空路径崩溃**：对 null/空/非法路径返回 null。
- **单元测试超时**：从 300s 缩短到 120s 减少等待。

## v1.4.6

### 优化

- **AI 检视流式输出 + 超时处理**：OpenAI HTTP 路径改用 SSE 流式输出，Claude CLI 路径新增超时处理。
- **工具栏下拉菜单国际化**：Appearance/Stash/Workspaces 三个下拉菜单的硬编码英文改为本地化。

## v1.4.4

### 新特性

- **命令预览收尾**：补全 6 个执行 git 命令但缺命令预览的弹窗（LeanBranchingStart/Finish、InteractiveRebase、SaveSnapshot、GitLfsTrack、AddGitIgnorePattern）。

### 修复

- **LeanBranchingStartWindow FriendlyName 取错**：改为 `Name` 规避显式接口实现问题。
- **LeanBranchingFinishWindow 编译错误**：修正构造函数括号结构。

## v1.4.3

### 修复

- **新建分支/标签/删除分支弹窗显示 git 命令预览**：构造函数末尾补刷 `RefreshCommandPreview`。
- **"Cannot parse revision" 国际化 + AI 生成提交信息取消后仍写入**：补齐翻译 key，Dispatcher 回调补 `monitor.IsCanceled` 检查。

## v1.4.2

### 修复

- **git mm 下拉框两行**：取版本输出首行去除内嵌换行。
- **交互式变基弹窗闪退**：`Close()` 后补 `return` 避免 NRE。
- **右键"在文件树中显示"闪退**：新增延迟展开模式，`RootItem` 就绪后再展开。
- **追溯/历史弹窗显示 "Cannot parse revision"**：Windows `\r\n` 行尾问题，统一替换为 `\n`。
- **变基/重置分支弹窗默认不显示 git 命令预览**：构造函数末尾补刷。
- **追溯/历史弹窗显示类型名而非错误描述**：基类 `GitCommandError` 重写 `ToString` 返回 `FriendlyDescription`。

## v1.4.1

### 新特性

- **git 命令预览复制按钮**：预览右侧新增复制图标按钮。
- **国际化**：git-mm Instance 标签、远端右键菜单 Edit/Delete 'xxx' 补齐 7 种语言。

### 修复

- **偏好设置打开卡顿**：恢复 `GitMmVersionText` 原始实现，修复版本输出含内嵌换行的问题。

## v1.4.0

### 新特性

- **Git 命令预览**：所有对话框窗口（45 个）底部新增 git 命令预览区域，修改选项时实时更新。

### 修复

- **CI 构建失败**：DeleteWorktreeWindow/CheckoutRevisionWindow 的 struct 与 null 比较问题。
- **打开偏好设置异常**：未找到 git-mm 时 `SelectedItem` 设为 null，添加 `_isRefreshingGitMm` 守卫标志。

## v1.3.4

### 修复

- **所有 push 操作报 "src refspec xxx does not match any"**：移除 `PushGitCommand` 中 5 处 `Quotify()` 调用。

## v1.3.3

### 性能优化

- **启动速度**：合并重复的 git version 子进程，缓存 PATH 遍历结果，git-mm 检测改为后台线程。

### 修复

- **窗口位置/大小/状态不按上次保存恢复**：先设置 WPF 依赖属性再调 `SetWindowPlacement`，新增 `OnStateChanged`。

### 国际化

- 补全 18 个未本地化的命令 Title（Remote/Branch/Tag/Worktree 等），7 种语言各新增 16 个 key。

## v1.3.2

### 修复

- **新文件详情页显示原始 diff 头部**：`git diff` 退出码 1（有差异）不再误判为失败。
- **`PatchParser.Parse` 返回 null 导致 NRE**：原生 tokenizer 失败时返回 `Failure` 而非 null。

## v1.3.1

### 新特性

- **git mm 版本检测**：仅当用户打开 git mm 仓库时检测 git-mm 是否存在及版本是否满足 3.0，偏好设置新增 git-mm 实例选择下拉框。

## v1.3.0

### Git 命令健壮性

- 修复 `Quotify()` 未转义参数内嵌引号的问题。
- 修复 `GetChangedFilesGitCommand` 解析 Copied/Renamed 状态时越界访问崩溃。
- `CommitGitCommand` 写入提交信息显式使用 UTF-8 无 BOM 编码。
- 分支名、远程名、refspec 统一通过 `Quotify()` 包裹。

### 修复

- `Connection.cs` 修复 socket 与内存泄漏。
- 12 处 `async void` 事件处理器补充 try/catch。
- `FileHelper.OpenInWindowsExplorer` 改用 `Process.Start(ProcessStartInfo)`。

### 性能优化

- `GitMmUserControl.RefreshSubrepoRuntimeState` subrepo 状态查询从串行改为最多 4 路并发。
- `RevisionFileTreeUserControl.Refresh` 和 `RevisionChangesUserControl.UpdateDiff` 异步化。

### 国际化

- 修复 9 处 `ErrorWindow` 字符串拼接，改为 `FormatCurrent` 模板化翻译。
- 新增 11 个翻译 key，补全 7 种语言。
