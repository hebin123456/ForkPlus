# ForkPlus 7.0 界面设计

7.0 保留紧凑的桌面工作区。用户可以在同一屏看清仓库、分支和本次操作的影响范围。颜色用于突出选中项、同步状态、冲突和风险。普通操作以文字和单色图标为主，避免和轨道图的分支色竞争。

[实施路线图](roadmap.md) · [图标使用规范](icons/README.md) · [验收记录](validation.md) · [GitHub 里程碑](https://github.com/hebin123456/ForkPlus/milestone/1)

## 工具栏

![6.6.4 与 7.0 浅色、深色工具栏图标对照](screens/Toolbar.png)

上图按客户端的路径绘制。前两组放大展示轮廓，底部展示原尺寸排布。保留按钮位置、文字和快捷键，优先解决单仓与多仓操作使用相同图形的问题。

## v7.0.0 里程碑

开发分支为 `feature/7.0-ui`，对照版本为 `v6.6.4`。每个阶段都要检查深浅色、已有个性化设置、键盘操作与缩放。跨平台验收单独记录。

| 阶段 | 交付范围 | 关键验收 |
| --- | --- | --- |
| 1 · 工具栏 | 设计目录、14 个主工具栏与 3 个 Git MM 图标 | 保持原尺寸，切换主题时跟随前景色。单仓与多仓按钮能凭轮廓区分。 |
| 2 · 偏好设置 | 分类与搜索、统一页面背景与表单，先迁移通用、外观、凭据和插件 | 搜索后切回原页仍保留编辑和滚动位置。记录首次打开及切页耗时。 |
| 3 · 操作弹窗 | Git MM 同步与上传、拉取与推送，再迁移贮藏、分支和工作树 | 预览脱敏，风险提示始终可见。验证默认值、取消、冲突与失败重试。 |
| 4 · 仓库工作区 | 导航、历史轨道、差异、暂存和提交 | 切仓保留草稿与选择。使用同一大仓库对比滚动性能，检查工作树下的滚动条拖动。 |
| 5 · 辅助窗口与发布验收 | Reflog、统计、健康、AI、插件、引导和手册 | 三个桌面系统、八种语言、高 DPI 与性能回归。Windows 增测原生贴靠、标题栏和任务栏。 |

## 页面图解

以下为布局提案，图中沿用早期图标。工具栏以本页的对照图及客户端资源为准。

| [历史与轨道](screens/History.png) | [差异与提交](screens/Commit.png) |
| --- | --- |
| [![历史与轨道](screens/History.png)](screens/History.png) | [![差异与提交](screens/Commit.png)](screens/Commit.png) |
| [偏好设置](screens/Preferences.png) | [Git MM 同步](screens/Sync.png) |
| [![偏好设置](screens/Preferences.png)](screens/Preferences.png) | [![Git MM 同步](screens/Sync.png)](screens/Sync.png) |
| [新手引导](screens/Guide.png) | [迁移思路](screens/Rollout.png) |
| [![新手引导](screens/Guide.png)](screens/Guide.png) | [![迁移思路](screens/Rollout.png)](screens/Rollout.png) |
