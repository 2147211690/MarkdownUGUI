# MarkdownUGUI

基于 **Markdig** + **TextMeshPro / UGUI** 的高扩展、可换肤流式 Markdown 渲染器，支持 Unity 2022.2 及以上版本（不使用旧版 `UnityEngine.UI.Text`）。

![Demo screenshot](docs/screenshots/demo-render.png)

## 特性

- **Markdig 语法核心**：Markdig 0.41.3（netstandard2.1），内置 GFM 核心扩展，可通过插件追加 Markdig 扩展与自定义节点映射。
- **流式渲染**：任意线程 `Push` / `Complete`；后台单线程合并解析、不可变快照、块级 diff 与视图复用、未闭合语法尾修复、`StreamPacer` 平滑输出；首部已完成块冻结（缓存测量/布局，解析复用前缀模型）。
- **元素渲染可替换、可扩展**：块级 / 行内 / 代码围栏 / 按 `ElementKey` 注册渲染器；不修改库代码即可新增或替换任意 Markdown 元素。
- **主题体系**：`MarkdownTheme`（ScriptableObject）+ 可序列化 `MarkdownElementTheme` 模块，内置完整默认主题；自定义元素主题可继承内置模块，并通过自定义主题子类或 `theme.Set<T>()` 注册。
- **表格与大表格滑动窗口**：表头/表内容独立文字布局与配色主题；仅当表格高度超过 `maxHeight` 或宽度超过可渲染宽度时，才在文档内启用带吸顶表头、横纵滚动条和行虚拟化的滑动窗口。
- **异步元素**：`IMarkdownAssetLoader` + 异步视图生命周期（取消、重绑定校验、完成后主线程应用与重布局）；图片默认异步加载，`http://` 图片支持 `HttpClient` 回退。
- **默认表情精灵图集**：文本主题 `MarkdownTextTheme.spriteAsset` 内置 TMP 精灵图集字段，默认配置包内 Twemoji 全面免费表情图集（4009 个 emoji，6 张图集链式回退），所有 TMP 文本自动应用，可替换为自定义 `TMP_SpriteAsset`。
- **高解耦**：`MarkdownUGUI.Core` 不依赖 UnityEngine；`MarkdownUGUI.Runtime` 通过 `MarkdownRenderContext` 注入全部服务与注册表。

详细文档见 [Assets/MarkdownUGUI/README.md](Assets/MarkdownUGUI/README.md)。

## 安装

### 方式一：Unity Package Manager（Git URL，推荐）

Unity 菜单 `Window > Package Manager > + > Add package from git URL...`，输入：

```
https://github.com/2147211690/MarkdownUGUI.git?path=/Assets/MarkdownUGUI
```

或在项目的 `Packages/manifest.json` 的 `dependencies` 中加入：

```json
"com.markdownugui.renderer": "https://github.com/2147211690/MarkdownUGUI.git?path=/Assets/MarkdownUGUI"
```

> 需要 Unity 2022.2+，并已安装 TextMeshPro 与 UGUI。首次使用 TMP 时请导入 TMP Essential Resources（`Window > TextMeshPro > Import TMP Essential Resources`），并为主题中的文本主题指定包含中文字形的 `TMP_FontAsset`。

### 方式二：导入 `.unitypackage`

在 [GitHub Releases](https://github.com/2147211690/MarkdownUGUI/releases) 下载 `MarkdownUGUI-<version>.unitypackage`，在 Unity 中 `Assets > Import Package > Custom Package...` 导入即可（资源会解压到 `Assets/MarkdownUGUI/`）。

## 快速开始

```csharp
using MarkdownUGUI;
using MarkdownUGUI.Theme;
using UnityEngine;
using UnityEngine.UI;

// 在 ScrollRect 的 content（建议 anchorMin=(0,1), anchorMax=(1,1), pivot=(0.5,1)）上挂 MarkdownView
var view = contentGo.AddComponent<MarkdownView>();
view.Theme = myTheme;          // 可留空使用 MarkdownTheme.Default
view.FollowTail = true;

// 流式输出（Push / Complete 可在任意线程调用）
view.Push("# Hello\n\nThis is **streaming** Markdown.\n\n");
view.Push("| A | B |\n|---|---|\n| 1 | 2 |\n");
view.Complete();

// 或一次性加载完整文档
view.SetMarkdown("# Full document\n\n...");
```

更多用法（自定义元素渲染器、主题继承、插件、异步加载、表格主题字段等）见 [Assets/MarkdownUGUI/README.md](Assets/MarkdownUGUI/README.md)。

## 仓库结构

```
Assets/
  MarkdownUGUI/                 可发布的库本体（UPM 包根目录，含 package.json）
    Core/                       纯 C# 核心（Markdig 解析、流式文档、尾修复、节奏器、diff）
    Runtime/                    主题、渲染器注册表、块/行内渲染器、表格滑动窗口、异步服务、MarkdownView
    Plugins/Markdig.dll         Markdig 0.41.3 (netstandard2.1)
    Docs/demo-render.png
    README.md                   库完整文档
  MarkdownUGUI.Demo/            演示场景与示例插件（CalloutPlugin、异步图片加载器）
  MarkdownUGUI.Tests/           Unity EditMode / PlayMode 测试
  MarkdownUGUI.Packaging/       Editor 打包脚本（导出 .unitypackage）
  Test.cs                       运行时输入框 + Confirm 按钮流式输出测试脚本
  MarkdownTheme.asset           示例主题（含中文点阵/黑体 TMP 字体引用）
Assets/MarkdownUGUI.Demo/Scenes/MarkdownDemo.unity   演示场景
docs/                           架构设计、实施计划、截图
tests/MarkdownUGUI.Core.Tests/  本地 dotnet 测试工程（复用 EditMode/Core 测试源码）
Tools/export_unitypackage.sh    unitypackage 打包脚本
```

## 运行演示

1. 用 Unity 2022.2+ 打开仓库根目录工程（本项目使用 2022.3.62f3）。
2. 打开 `Assets/MarkdownUGUI.Demo/Scenes/MarkdownDemo.unity`，点击 Play 查看流式渲染、Callout 插件、代码块、小表格、大表格滑动窗口与异步图片。
3. 或打开 `Assets/Scenes/SampleScene.unity` 点击 Play：`Assets/Test.cs` 会自动创建输入框与 Confirm 按钮，输入 Markdown 并点击 Confirm 后以流式方式输出到 `MarkdownRender`。

## 测试

- Unity Test Runner：`Assets/MarkdownUGUI.Tests`（EditMode / PlayMode）。
- 本地 dotnet 测试 Core：`cd tests/MarkdownUGUI.Core.Tests && dotnet test`。

## 打包 `.unitypackage`

- Unity 菜单：`MarkdownUGUI > Export UnityPackage`。
- 命令行（先关闭当前占用工程的 Unity 编辑器）：

```bash
./Tools/export_unitypackage.sh
# 或指定 Unity 路径
UNITY_PATH="/c/Program Files/Unity/Hub/Editor/2022.3.62f3/Editor/Unity.exe" ./Tools/export_unitypackage.sh
```

脚本会调用 `MarkdownUGUI.Packaging.PackageExporter.ExportFromCommandLine`，读取 `Assets/MarkdownUGUI/package.json` 的版本号，在 `Build/` 生成 `MarkdownUGUI-<version>.unitypackage`。`Build/` 与 `*.unitypackage` 已加入 `.gitignore`，发布时通过 GitHub Release 附加该文件。

## 第三方声明

- Markdig 0.41.3（BSD-2-Clause）、libwebp native binaries（BSD-3-Clause，Windows x64 WebP 解码）：见 `Assets/MarkdownUGUI/Plugins/THIRD-PARTY-NOTICES.md`。
- 流式架构参考 TKCode.Arc / StreamMark（MIT），未闭合语法尾修复参考 vercel/streamdown `remend`（Apache-2.0）。
- TextMeshPro Essential Resources 属于 Unity Companion License，随项目附带用于开箱运行演示。
- `Assets/SmileySans-Oblique.ttf` / `Assets/SmileySans-Oblique SDF.asset`：Smiley Sans（得意黑）字体，SIL Open Font License 1.1。

本仓库当前未附带代码许可证文件；如需开源许可证（如 MIT）请按需添加。
