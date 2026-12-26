# ForkPlus 6.4.0 规划与检查记录

基线为 v6.3.0 和 master 的 d9f0bd2。v6.4.0 包含目录扫描、仓库重扫修复和手册改版。下表其余候选项按优先级留到后续 6.4.x 小版本分批推进。

| 优先级 | 范围与进度 | 验收方式 |
| --- | --- | --- |
| P0 | 已实现目录发现。手动打开普通目录时先询问，确认后扫描，勾选要打开的仓库。 | 普通 Git、嵌套仓、关联工作树均可选。遇到 `.mm` 或 `.repo` 只列根目录。取消、空结果及无权限目录都不应误初始化。 |
| P0 | [#10 提交备注空格不可见](https://github.com/hebin123456/ForkPlus/issues/10) v6.4.1 增加编辑时的空格标记。 | 测试中英文混排、连续空格、行尾空格和输入法组合。比较实际文本、光标横坐标、选区、复制结果及提交对象。覆盖 100%、125%、150% 缩放，保留用户输入。 |
| P1 | [#11 菜单字号](https://github.com/hebin123456/ForkPlus/issues/11) v6.4.1 修正弹出菜单的缩放和行高，沿用通用设置。 | 默认跟随全局字号，允许单独调整和恢复。主菜单、右键菜单、子菜单、快捷键提示一起生效，长翻译不能截断。 |
| P1 | 大工作区的增量刷新和取消反馈。 | 先测 10、100、500 个子仓冷启动和再次刷新。记录首条结果、全部完成、Git 进程数、峰值内存、取消耗时。验证隐藏子仓、清单变化和失效工作树不会使用旧结果。 |
| P2 | [#8 Windows 安装](https://github.com/hebin123456/ForkPlus/issues/8) 先验证便携版 Scoop 清单。 | 校验两个架构的 ZIP、SHA-256、完整解压与升级后设置保留，再评估 WinGet。独立于客户端发版。 |

[AI 入口建议 #7](https://github.com/hebin123456/ForkPlus/issues/7) 沿用统一提交信息入口。可以补快捷键提示，避免增加一排重复按钮。

## 已修正的问题

- [打开仓库](../src/ForkPlus/UI/Commands/OpenRepositoryCommand.cs) 和最近列表在打开失败后曾重复执行 Git 探测。现在复用第一次返回的错误，仅对找不到仓库的现有目录展示提示，保留不安全仓库错误处理。Git 能识别所属父仓库的子目录仍会打开所属仓库。
- [自动重扫](../src/ForkPlus/UI/Commands/RescanUserRepositoriesCommand.cs) 原先用字符串前缀判断忽略路径，忽略 `api` 可能同时隐藏 `api2`，还会漏掉使用 `.git` 指针文件的工作树。现在按完整路径判断，保留自动扫描的深度限制和首个仓库边界。
- 删除旧扫描中未使用的文件列表读取。手动扫描在后台用栈遍历，直接校验本地 Git 元数据，跳过 Git 内部目录和目录链接，不为每个文件夹启动 Git。用户主动扫描不改变已保存的源目录和忽略列表。见 [FolderScanTests](../src/ForkPlus.Tests/FolderScanTests.cs)。
- GitHub Pages 原先随标签成功部署，但首页版本和说明长期固定在 v5.6.5。现在从发布说明生成版本记录，并在部署前检查所有章节、锚点和本地图片。更新手册后可运行 `python3 tools/build-manual.py` 再打开 [手册首页](manual/index.html)。

## 代码检查与待验证风险

| 模块 | 证据与下一步 |
| --- | --- |
| Git MM | [ScanSubrepos](../src/ForkPlus/UI/UserControls/GitMmUserControl.axaml.cs) 里普通目录和 `.mm/projects` 分两次遍历。每层 `GetDirectories()` 会先物化整个数组，深度限制也无法避免循环链接内的重复访问。建议用真实清单、嵌套子模块和共享项目链接核对发现结果，再尝试流式枚举和物理路径去重。此处需要展开子仓，和打开普通目录时的规则不同。 |
| 工作区总览和工作树 | [WorkspaceScanner](../src/ForkPlus/Git/Commands/WorkspaceScanner.cs) 已有并发上限 4、路径去重和在途请求共享。先统计连续打开菜单与总览时重复的状态查询。仅对未变更项尝试复用，手动刷新、切换分支和写操作后必须重读。 |
| 改动分组 | [RefreshFiles](../src/ForkPlus/UI/Dialogs/ChangeTasksWindow.axaml.cs) 每次搜索输入都合并路径、去重、重新创建数组。建议在文件和任务变化时重建路径集合，在万文件场景测量连续输入的耗时和分配量。另给 [FollowRenames](../src/ForkPlus/Git/ChangeTasks.cs) 补多文件同时改名、复用旧路径、撤销和刷新两次的测试，确认映射不随枚举顺序变化。 |
| 提交编辑器 | [WrapString](../src/ForkPlus/UI/Controls/CommitDescriptionTextBox.cs) 会拆分空格，仅由显式段落换行操作调用。v5.8.0 已修复内嵌字体的空格宽度，v6.4.1 在编辑时标出行首、行尾和连续空格。已在 Linux 下验证光标、选区和像素结果，仍需 Windows 实机验证。 |
| 凭据和 AI | 保留 Git MM 同步、凭据失败重试、取消和 AI 分组回归。Linux 无头环境不能确认 Windows GCM 弹窗和真实供应商服务行为。发布前需要 Windows 实机和测试账户验证。 |

## 轨道图基线

Linux x64，.NET 10.0.16，Release 构建，100 次采样。构建测试项目后运行 `dotnet run --file tools/graph-benchmark.cs -c Release -- "$PWD"`。

| 线性历史数据源场景 | P50（ms） | P95（ms） | P50 分配（MiB） |
| --- | ---: | ---: | ---: |
| 建立 2 万行并追加 1 万行 | 0.3271 | 4.3388 | 1.25900 |
| 从 2 万行追加至 3 万行 | 0.0021 | 0.0035 | 0.00017 |
| 跳到第 18001 行 | 0.8181 | 1.2970 | 0.04500 |
| 搜索与 100 次序号访问 | 0.1836 | 0.5031 | 0.00983 |

以上只覆盖内存数据源。下一轮应在真实多分支仓库分别测量 Biturbo 读取、布局、首帧、滚动时丢帧和切换排序后恢复，优先调查耗时最长的阶段。当前数据不足以支持替换轨道布局算法。
