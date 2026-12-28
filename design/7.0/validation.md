# 7.0 界面验收

[设计总览](README.md) · [开发分支](https://github.com/hebin123456/ForkPlus/tree/feature/7.0-ui) · [GitHub 里程碑](https://github.com/hebin123456/ForkPlus/milestone/1)

## 1 · 工具栏

[任务 12](https://github.com/hebin123456/ForkPlus/issues/12) 在 `4035739` 完成。14 个主工具栏图标与 3 个 Git MM 图标沿用原尺寸。Linux 无头环境通过 61 项相关测试，覆盖前景色、缩放、禁用态与同步角标。[轮廓和实际尺寸对照](screens/Toolbar.png)

## 2 · 偏好设置

[任务 13](https://github.com/hebin123456/ForkPlus/issues/13) 的主实现见 `edc2cde`。实际窗口截图包括[通用](../../docs/evidence/e2e/21-preferences/01-general-tab.png)、[浅色外观](../../docs/evidence/e2e/21-preferences/10-appearance-light.png)、[深色外观](../../docs/evidence/e2e/21-preferences/09-appearance-dark.png)、[窄窗口插件](../../docs/evidence/e2e/21-preferences/11-plugins-compact.png)、[凭据搜索](../../docs/evidence/e2e/21-preferences/12-search-credentials.png)和[自定义命令](../../docs/evidence/e2e/21-preferences/06-custom-commands.png)。

在搜索框输入分类或字段关键词。方向下键或回车进入匹配项，Esc 清空，Ctrl+F 或 ⌘F 返回搜索。搜索不创建隐藏页，已访问页面保留输入和滚动位置。通用页在首次展开预览或编辑差异显示设置时创建差异编辑器，以后复用。手动主题优先于系统配色。自定义底色跨越明暗时，控件跟随有效配色，原有主题设置保留。

### 计时方法

同一 Linux 环境、.NET 10 Release、Avalonia Headless 软件绘制。对照为 `4035739`，沿用相同的 `PreferencesNavigationTests.MeasureFirstFrameAndRepeatedPageSwitches` 探针。每次启动独立测试进程，计时包含构造、布局、首次 JIT 和捕获渲染帧。通用和提交两页连续切换 12 次，首次进入提交页单列。表中对多次运行取中位数，单位为毫秒。

| 场景 | 对照，3 次 | 新版，5 次 |
| --- | ---: | ---: |
| 打开通用页到首帧 | 1934.1 | 1486.8 |
| 第一次进入提交页 | 94.1 | 171.1 |
| 后续切页 | 51.4 | 26.9 |

首帧减少约 447 毫秒，首次切到提交页多约 77 毫秒。延迟创建编辑器后，部分控件的首次初始化推迟。单次测量受测试进程启动与机器负载影响，结果只用于对比相同环境下的版本，不能直接推算桌面客户端的真实启动时间。

偏好设置、语言、主题、凭据、插件及窗口冒烟回归共 96 项通过。另跑 20 项偏好设置、仓库设置与下拉框用例，验证自定义命令的目标说明与选择态修复。两轮有重叠。

## 3 · Git 和 Git MM 弹窗

[任务 14](https://github.com/hebin123456/ForkPlus/issues/14) 复用原有图标和入口。共用标题、字段、折叠选项、风险提示、命令预览和操作区。工作区数量表示已加载的仓库数，执行范围以预检和 Git MM 参数为准。

| 流程 | 已验证的行为 |
| --- | --- |
| [开始](../../docs/evidence/e2e/operation-dialogs/start.png)、[同步](../../docs/evidence/e2e/operation-dialogs/sync.png)、[上传](../../docs/evidence/e2e/operation-dialogs/upload.png) | 已启用选项计数。折叠后仍显示强制操作风险。仅本地与仅网络、就绪与进行中分别互斥。 |
| [获取](../../docs/evidence/e2e/15-remote/01-fetch-default.png)、[拉取](../../docs/evidence/e2e/15-remote/04-pull-default.png)、[推送](../../docs/evidence/e2e/15-remote/05-push-force.png) | 检查默认上游、变基选项、强制推送警告和实际更新结果。 |
| [贮藏](../../docs/evidence/e2e/14-stash/08-remove-single.png)、[新建分支](../../docs/evidence/e2e/11-branchops/03-create-branch-command-preview.png)、[工作树](../../docs/evidence/e2e/16-submodule-worktree/04-createworktree.png) | 删除提示与预览一致。分支预览列出不跟踪、丢弃改动选项。工作树预览包含新分支和起始提交，修改起点后实时更新。 |

Linux 无头环境的 63 项回归通过，使用临时仓库验证合并冲突、分支、贮藏、远端、子模块和工作树。测试发现 Git 在工作树路径非空时可能先建分支再失败。增加后台目录检查后，同一弹窗可改路径重试，原文件未被覆盖，取消也不会创建分支。若在检查后目录发生变化，Git 仍可能报错，客户端不会擅自删除已创建的引用。

URL 中的用户信息、常见令牌参数和授权头在命令预览、提示和复制时隐藏。测试核对原始输入未被改写，普通 SSH 地址和长命令仍可完整复制。此保护作用于命令预览，不能推断所有自由文本或外部工具日志均已脱敏。
