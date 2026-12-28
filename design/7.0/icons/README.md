# 工具栏图标

先检查原图的轮廓在 20 DIP 下能否认出。能认出的图形沿用原意，统一笔画、留白和颜色。相邻操作容易混淆时才调整轮廓。保留 ForkPlus 标志、第三方标志和插件提供的图形。

- 快速启动使用放大镜，和左侧打开仓库的文件夹区分开。贮藏保留收纳盒，AI 保留双星。新建分支和 Git MM 开始共用分支轮廓，左侧加号表示新建。
- 活动管理器使用脉冲线，Git MM 命令历史把回转箭头和终端提示符组合起来。两个入口在状态栏左侧并排，和进度、取消按钮分开。
- 获取使用云端下箭头。拉取和推送用带托盘的相反箭头。Git MM 同步使用循环箭头，上传使用云端上箭头。保留文字，避免只靠颜色或方向区分含义。
- 撤销和重做使用镜像箭头。Reflog 使用时钟回转箭头，表示浏览引用历史。
- 使用 20 × 20 DIP 画布，1.65 DIP 描边，圆头、圆角连接。按原坐标放置，保留边缘空隙。按钮处理点击、禁用和悬停，图形跟随 `ToolbarForeground`。SVG 中对应 `currentColor`。

## 修改与验证

修改 [ToolbarIcons.axaml](../../../src/ForkPlus/Theme/Styles/ToolbarIcons.axaml) 的路径或共用样式。客户端直接加载该资源字典。此目录的 SVG 用于设计评审，从仓库根目录使用 Python 3.9 或更新版本同步。

```sh
python3 design/7.0/export-icons.py
python3 design/7.0/export-icons.py --check
dotnet test src/ForkPlus.Tests/ForkPlus.Tests.csproj --filter FullyQualifiedName~ToolbarGlyphTests
```

[对照图](../screens/Toolbar.png)用于人工评审，图形变动时同步更新。检查实际按钮在 100%、125%、150%、200% 下的边缘、基线、角标和辨识度。重点比较相邻图标、深浅主题、自定义前景及禁用态。

## 参考

[VS Code 产品图标](https://code.visualstudio.com/api/references/icons-in-labels)按用途命名图标。[JetBrains 工具窗口图标](https://plugins.jetbrains.com/docs/intellij/icons.html)提供小尺寸轮廓设计参考。[Fluent 2 图标指南](https://fluent2.microsoft.design/iconography)区分普通操作与选中状态。以上仅供设计参考，客户端不依赖这些图标库。
