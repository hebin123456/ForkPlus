# 7.0 消息与确认弹窗

选择操作前，用户应能看清会影响哪个对象、确认后会发生什么，以及如何退出。原有应用图标和警告标识继续沿用。

| 普通提醒 | 长列表 |
| --- | --- |
| [![变更已贮藏](screens/dialogs/info-light.png)](screens/dialogs/info-light.png) | [![文件清单](screens/dialogs/long-light.png)](screens/dialogs/long-light.png) |

## 选用哪种布局

| 场景 | 内容与操作 |
| --- | --- |
| 通知、版本检查、验证提示 | 标题写结果，正文只补充必要信息。短消息收紧宽度，单按钮窗口可按 Esc 关闭。 |
| 批量分支、文件列表、长路径 | 标题独立换行。多行清单单独滚动，底部“复制”取全部文本，确认和取消始终可见。 |
| 丢弃、删除、重置、中止操作 | 用动词说明动作，标出实际会改变数据的按钮。区分从列表移除、移到回收站和永久删除。 |
| 已推送提交的撤销 | 默认仅改本地。勾选更新远端后，主按钮变为“强制推送”，使用 `--force-with-lease`。关闭、Esc 和取消都不执行撤销。 |
| 错误与修复 | 上方写原因和建议，中间保留可复制的输出。缺少仓库、文件或其他必要信息时隐藏相关修复动作。普通程序错误使用“错误”标题。 |
| 凭据、受保护分支、共享命令 | 说明认证目标、受影响分支或信任范围，保留原有输入和二次确认。认证失败可直接打开偏好设置的凭据页。 |
| 自定义命令 | 参数框独立滚动。第二个按钮可能执行另一条命令，按 Esc 只关闭。执行结果为空时明确提示。 |

| 默认仅撤销本地提交 | 勾选后更新远端 |
| --- | --- |
| [![仅本地](screens/dialogs/undo-light.png)](screens/dialogs/undo-light.png) | [![同步远端](screens/dialogs/force-light.png)](screens/dialogs/force-light.png) |

| 身份验证 | 索引锁 |
| --- | --- |
| [![打开凭据页](screens/dialogs/auth-light.png)](screens/dialogs/auth-light.png) | [![移除前的提示](screens/dialogs/locked-dark.png)](screens/dialogs/locked-dark.png) |

| 命令参数 | 结果与日志 |
| --- | --- |
| [![自定义命令](screens/dialogs/custom-light.png)](screens/dialogs/custom-light.png) | [![日志复制](screens/dialogs/output-dark.png)](screens/dialogs/output-dark.png) |

## 确认前看清影响范围

标题说明动作，下面紧跟操作后果。文件、分支、目录或插件名称放入独立清单。清单可以选中文本和滚动，滚到最后一行时仍能看到风险说明和底部操作。左下角的“复制”取出全部原始名称，每项一行。只含长日志的提示仍复制完整正文。

| 批量删除分支 | 只恢复一个文件的冲突 |
| --- | --- |
| [![保留撤销范围说明](screens/dialogs/branches-light.png)](screens/dialogs/branches-light.png) | [![恢复冲突](screens/dialogs/resolve-again-light.png)](screens/dialogs/resolve-again-light.png) |

| 丢弃子模块改动 | 删除工作区 |
| --- | --- |
| [![未跟踪文件风险](screens/dialogs/discard-submodules-dark.png)](screens/dialogs/discard-submodules-dark.png) | [![工作区成员仍保留在磁盘上](screens/dialogs/remove-workspace-dark.png)](screens/dialogs/remove-workspace-dark.png) |

- [重置文件](screens/dialogs/reset-files-light.png)显示目标提交及文件清单。选择“提交前”时保留父提交标记。
- [移除源代码目录](screens/dialogs/forget-source-light.png)只移除已不属于其他源代码目录的仓库记录，不写入忽略列表，也不会移除磁盘上的文件。
- 用户命名的[控件](screens/dialogs/remove-control-light.png)、规则和命令直接显示原名。即使名称刚好匹配界面翻译词条，也应保持原样。

## 外部工具启动失败

先区分程序不存在和程序无法启动。保留可复制的路径和系统原因，完整的异常堆栈写入日志。比较工具、合并工具和终端都可以从弹窗直接进入“偏好设置 → 集成”。关闭偏好设置后仍可回看原来的错误。

| 比较工具启动失败 | 没有检测到默认终端 |
| --- | --- |
| [![检查路径和运行权限](screens/dialogs/tool-start-light.png)](screens/dialogs/tool-start-light.png) | [![列出可安装的终端](screens/dialogs/tool-terminals-dark.png)](screens/dialogs/tool-terminals-dark.png) |

[文件和仓库编辑器](screens/dialogs/tool-editor-light.png)由客户端自动探测，不显示无法修改相应设置的入口。后台任务失败时，界面线程负责创建并打开窗口。已取消的任务不再启动工具或弹出错误。

## 进度与结果

远端同步检查把本地分支和目标分支并排显示。对当前分支执行预检时，拉取窗口沿用该目标。检查其他分支时只显示结果，并提示切换分支。补丁生成时显示目标文件，已知文件总数后显示实际进度。

| 远端同步检查 | 导出补丁 |
| --- | --- |
| [![检测到冲突](screens/dialogs/sync-conflict-light.png)](screens/dialogs/sync-conflict-light.png) | [![显示文件计数](screens/dialogs/patch-dark.png)](screens/dialogs/patch-dark.png) |

## 分支与历史确认

把目标对象放在选项前面，命令预览留在操作按钮上方。选择“丢弃”或“硬重置”时，用一个警告说明会丢失什么。切回其他操作后撤掉警告。清空下拉框时禁用提交，清除上一次命令。

| 检出并硬重置 | 重置当前分支 |
| --- | --- |
| [![检出后同步到远端提交](screens/dialogs/checkout-sync-light.png)](screens/dialogs/checkout-sync-light.png) | [![硬重置的影响](screens/dialogs/reset-hard-dark.png)](screens/dialogs/reset-hard-dark.png) |

合并选项的说明可以换行。“暂不提交”同时使用 `--no-ff` 和 `--no-commit`，即使允许快进，也会在提交前停下来供用户检查。拣选多条提交时，列表、命令预览和实际执行顺序一致。

| 暂不提交的合并 | 拣选多条提交 |
| --- | --- |
| [![合并选项和实际参数](screens/dialogs/merge-nocommit-light.png)](screens/dialogs/merge-nocommit-light.png) | [![按执行顺序显示](screens/dialogs/pick-multiple-dark.png)](screens/dialogs/pick-multiple-dark.png) |

### 合并提交的主线选择

选择主线父提交会影响拣选和还原的结果。窗口打开后再检查冲突，改选时立即清除旧结果。等待期间可以切换选项或取消。下图来自同一条合并提交。

| 第一位父提交，无冲突 | 第二位父提交，有冲突 |
| --- | --- |
| [![命令使用 -m 1](screens/dialogs/pick-parent-light.png)](screens/dialogs/pick-parent-light.png) | [![命令使用 -m 2](screens/dialogs/pick-parent-conflict-light.png)](screens/dialogs/pick-parent-conflict-light.png) |

### Git Flow 与精简分支

开始分支时，固定前缀和可编辑的名称分开显示。起点取自打开弹窗的仓库。输入有误时，保留输入内容并显示修正提示，隐藏不能执行的命令。

| 填写名称 | 名称校验 |
| --- | --- |
| [![前缀与分支名](screens/dialogs/flow-feature-start-light.png)](screens/dialogs/flow-feature-start-light.png) | [![分支名不能以斜杠结尾](screens/dialogs/flow-branch-check-dark.png)](screens/dialogs/flow-branch-check-dark.png) |

完成分支时，选择保留会在预览中显示 `-k`。选择删除才显示受影响的分支、远端风险和“完成并删除”。发布窗口用仓库里实际配置的生产和开发分支说明合并方向，标签说明可以换行。

| 删除前确认 | 保留发布分支 |
| --- | --- |
| [![完成功能分支并删除](screens/dialogs/flow-feature-delete-light.png)](screens/dialogs/flow-feature-delete-light.png) | [![发布说明和回合并方向](screens/dialogs/flow-release-dark.png)](screens/dialogs/flow-release-dark.png) |

[精简分支](screens/dialogs/lean-start-light.png)只在有本地变更时询问如何处理。完成前先检查目标和上游分支，缺少上游时给出原因，无法合并时不展示可执行的命令。

### 跟踪、重命名与工作树

找不到原上游时，先说明原因，让用户选择远端分支。只有明确选中“不跟踪”才启用“停止跟踪”。这一步保留本地和远端分支。

| 上游不存在 | 主动停止跟踪 |
| --- | --- |
| [![没有替用户选择操作](screens/dialogs/missing-tracking-dark.png)](screens/dialogs/missing-tracking-dark.png) | [![停止跟踪会保留两个分支](screens/dialogs/unset-tracking-light.png)](screens/dialogs/unset-tracking-light.png) |

重命名时保留原分支名供对照。同时重命名远端时，提示旧名称将被删除，命令区列出推送和重新设置上游的步骤。新建分支时，关闭“创建后检出”也会收起丢弃选项、风险提示和对应参数。

远端改名使用原远端提交创建新分支，保留本地未推送的提交。推送时用 `--force-with-lease` 核对原分支和目标引用，用 `--atomic` 保证远端创建和删除一起成功。若原分支已有新提交、目标指向其他提交，或服务器不支持原子推送，操作会停在本地改名后。[部分完成的提示](screens/dialogs/rename-partial-dark.png)会说明已完成的步骤，并保留 Git 输出。若两边都已改名但跟踪设置失败，提示用户获取新分支并设置上游。

| 重命名本地和远端 | 创建前处理本地变更 |
| --- | --- |
| [![远端重命名的影响](screens/dialogs/rename-upstream-light.png)](screens/dialogs/rename-upstream-light.png) | [![丢弃并创建](screens/dialogs/new-branch-drop-light.png)](screens/dialogs/new-branch-drop-light.png) |

[检出为工作树](screens/dialogs/checkout-worktree-light.png)时检查当前分支和关联工作树。分支已被使用时，保留可复制的现有路径，隐藏目录选择按钮，禁用重复创建。

### 标签与快照

新建标签时单独输入说明，命令预览只显示临时文件名。没有远端时隐藏推送选项，保留原有推送偏好。快照会保留工作区变更，预览中的 `<snapshot-id>` 表示 `git stash create` 返回的对象编号。选择暂存新文件时，保存后这些文件仍在暂存区。

| 带说明的标签 | 保留变更的快照 |
| --- | --- |
| [![标签说明和推送范围](screens/dialogs/create-tag-dark.png)](screens/dialogs/create-tag-dark.png) | [![先创建快照再保存到贮藏列表](screens/dialogs/snapshot-light.png)](screens/dialogs/snapshot-light.png) |

## 如何检查

按 C# 语法树统计，preview.32 的生产代码中有 73 处直接创建通用消息框，201 处直接创建错误窗口。preview.24 时分别为 82 和 223 处，之后合并了中止、撤销、补丁导出、丢弃子模块和外部工具等重复处理逻辑。这里统计的是代码中的调用位置，同一位置可能出现多种消息。

- 按调用点的标题、说明、按钮和分支条件整理布局样例。动态仓库、路径、日志与插件名使用测试数据。在八种界面语言下检查按钮是否相交、标题与正文是否可见，以及滚动到末行时操作区是否移动。
- 对可缩放的错误窗口分别检查默认和最小尺寸。重点看长按钮换行、复制位置、无仓库时的可用操作。截图取自 Avalonia 无头窗口。
- [消息窗口回归测试](../../src/ForkPlus.Tests/MessageDialogTests.cs)验证键盘、复制、认证跳转、自定义命令参数、远端选项和窄窗。多提交拣选用临时仓库制造第二次提交冲突，分别检查取消和中止后的 HEAD、索引与序列状态。
- [通用弹窗端到端测试](../../src/ForkPlus.Tests/E2e25CommonDialogsTests.cs)验证锁文件清理、错误原文和认证输入等行为。截图检查只验证排版，不会向真实远端推送或删除用户文件。
