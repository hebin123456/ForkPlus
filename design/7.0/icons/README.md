# 7.0 图标与按钮

主界面沿用 6.6.4 的原版图片和深浅色资源。保持一个资源来源，新入口优先复用已有图标。布局、按钮尺寸和悬停反馈可以单独调整。

- [原版图像资源](../../../src/ForkPlus/Assets) · [浅色映射](../../../src/ForkPlus/Theme/Styles/Images.Light.axaml) · [深色映射](../../../src/ForkPlus/Theme/Styles/Images.Dark.axaml)
- [工具栏](../../../src/ForkPlus/UI/UserControls/ToolbarUserControl.axaml) · [状态栏](../../../src/ForkPlus/UI/UserControls/StatusUserControl.axaml) · [Git MM](../../../src/ForkPlus/UI/UserControls/GitMmUserControl.axaml)

| 使用位置 | 主题资源 | 图像尺寸 |
| --- | --- | --- |
| 标题栏品牌 | [ForkPlusIcon.png](../../../src/ForkPlus/Assets/ForkPlusIcon.png) | 22 |
| 紧凑菜单 | ListIcon | 17 |
| 快速启动、获取、拉取、推送 | OpenQuicklyIcon、FetchIcon、PullIcon、PushIcon | 20 |
| 贮藏、撤销、重做、Reflog | StashIcon、UndoIcon、RedoIcon、RevisionListIcon | 20 |
| 分支、工作区、外观 | CreateBranchIcon、WorkspaceIcon、LayoutVerticalIcon | 20 |
| 控制台、AI、打开方式 | ConsoleIcon、AiIcon、OpenInIcon | 20 |
| Git MM 开始、同步、上传 | BranchIcon、PullIcon、PushIcon | 20 |
| 活动管理器、命令历史 | ListIcon、RevisionListIcon | 16 |

状态栏的两个图标均在 28 × 28 的按钮内居中，不让图像单独拦截鼠标。主工具栏按剩余宽度逐组收起文字，保留提示和快捷键。用以下测试检查资源、125% 缩放下的实际绘制及八种语言的按钮边界。

```sh
dotnet test src/ForkPlus.Tests/ForkPlus.Tests.csproj --filter 'FullyQualifiedName~ToolbarGlyphTests|FullyQualifiedName~GitMmActivity'
```
