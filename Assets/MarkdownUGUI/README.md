# MarkdownUGUI

![Demo screenshot](Docs/demo-render.png)

基于 **Markdig** 与 **TextMeshPro / UGUI** 的高扩展、可换肤流式 Markdown 渲染器（Unity 2022.2+，不使用旧版 `UnityEngine.UI.Text`）。

## 特性

- **Markdig 语法核心**：Markdig 0.41.3（netstandard2.1），内置 GFM 核心扩展（PipeTables、TaskLists、Strikethrough/EmphasisExtras、AutoLinks、Mathematics），可通过插件追加 Markdig 扩展与自定义节点映射。
- **流式渲染**：任意线程 `Push` / `Complete`；入口合并、后台单线程解析（单飞 + 脏标跳过中间版本）、不可变快照、块级稳定 key/指纹 diff、视图复用、未闭合语法尾修复、`StreamPacer` 平滑节奏、可选跟随尾部与流式光标。
- **所有元素可替换 / 可扩展**：块级 `IMarkdownBlockRenderer<T>`、行内 `IMarkdownInlineRenderer<T>`、按围栏语言替换 `RegisterFence`、按 `ElementKey` 注册、fallback 渲染器；不修改库代码即可新增元素。
- **主题体系**：`MarkdownTheme`（ScriptableObject）+ 可序列化 `MarkdownElementTheme` 模块；提供完整默认实现；文本主题 `Text` 内置 `TMP_SpriteAsset` 字段并默认配置包内 Twemoji 全面免费表情图集（4009 个 emoji，6 张图集通过 `fallbackSpriteAssets` 链式回退）；自定义元素主题可继承内置模块或 `MarkdownElementTheme`，在自定义主题子类 `EnsureDefaults()` 中 `RegisterElement` 或用 `theme.Set<T>()` 注册。
- **表格滑动窗口**：仅当表格实际渲染高度超过 `maxHeight` 或宽度超出可渲染宽度时，才自动把表格放进**文档内的有界滑动窗口**（不是弹窗）：表头吸顶、横纵滚动条、行虚拟化、滚轮转发；表头/表内容文字布局、颜色、字号、内边距、对齐、边框、滚动条全部由 `MarkdownTableTheme` 配置。能完整放下的表格保持内联，不创建嵌套滚动窗口。
- **统一的行内图片与异步元素**：图片保持为行内 `LinkInline` 节点，不再提升为独立图片块；段落、标题、列表、引用与表格单元格统一由 `MarkdownInlineFlow` 分段渲染文本和图片，每张图片由 `MarkdownImageView` 异步加载并独立测量/重布局；`Image.inlineLayout` 支持“每遇到图片就换行渲染”（默认）或“渲染到原地与文本流式排列”，`Image.inlineMaxWidth` 限制图片面积；`IMarkdownAssetLoader` 具备取消与重绑定版本守卫，图表/公式/高亮等自定义块可复用 `RunAsync`。
- **高解耦**：`MarkdownUGUI.Core` 不依赖 UnityEngine；`MarkdownUGUI.Runtime` 通过 `MarkdownRenderContext` 注入全部服务与注册表；`IMarkdownPlugin` 打包解析扩展 + 渲染器 + 服务 + 主题默认值。

## 依赖与准备

- Unity 2022.2 及以上；本工程为 2022.3.62f3。
- `com.unity.textmeshpro` 3.x（**仅使用 TMP**）、`com.unity.ugui` 1.0.0。
- 已包含 Markdig 0.41.3 `netstandard2.1`：`Assets/MarkdownUGUI/Plugins/Markdig.dll`（许可证见 `THIRD-PARTY-NOTICES.md`）。
- **TMP Essentials**：本工程已导入 `Assets/TextMesh Pro`。移植到其他工程时请先执行 `Window > TextMeshPro > Import TMP Essential Resources`，或在主题中为文本指定 `TMP_FontAsset`。中文字符请使用包含中文字形的 TMP 字体资产（把字体资产赋给 `theme.Text.font` 等字段）。

## 快速开始

```csharp
using MarkdownUGUI;
using MarkdownUGUI.Theme;
using UnityEngine;
using UnityEngine.UI;

// 1) 在 Canvas 下建立 ScrollRect，把 MarkdownView 挂在 content 的 RectTransform 上
//    content: anchorMin=(0,1) anchorMax=(1,1) pivot=(0.5,1)，ScrollRect.viewport 指向 Viewport
var view = contentGo.AddComponent<MarkdownView>();
view.Theme = myThemeOrNull;          // null 使用 MarkdownTheme.Default
view.FollowTail = true;

// 2) 流式输出（Push/Complete 可在任意线程调用）
view.Push("# Hello\n\nThis is **streaming** markdown.\n\n");
view.Push("| A | B |\n|---|---|\n| 1 | 2 |\n");
view.Complete();

// 3) 或者一次性显示完整文档（后台解析，就绪后自动应用）
view.SetMarkdown("# Full document\n\n...");

// 4) 重新开始一段流
view.Clear();
```

`MarkdownView` 每帧 `Update` 自动驱动节奏器、应用最新快照、执行 diff 与手动布局，无需额外调用。

## 目录结构

```
Assets/MarkdownUGUI/
  Plugins/            Markdig.dll、第三方声明
  Core/               MarkdownUGUI.Core.asmdef (noEngineReferences: true)
    Model/            不可变节点模型、SourceSpan、Fingerprint、Snapshot
    Parsing/          MarkdownParserOptions、MarkdigMarkdownParser、ParseContext、mapper 接口
    Streaming/        MarkdownStreamDocument（后台工作器）、MarkdownNodeDiff、Controller、Options
    Healing/          StreamTailHealer / StreamHealOptions（未闭合语法尾修复）
    Pacing/           StreamPacer / StreamPacerOptions（节奏器）
  Runtime/            MarkdownUGUI.Runtime.asmdef (TMP + UGUI)
    Theme/            MarkdownTheme 与全部元素主题模块
    Rendering/        MarkdownView 相关：Registry、Context、BlockViewCollection、BlockView 基类与池
      Inline/         富文本行内管线、MarkdownInlineFlow、MarkdownImageView、MarkdownImageMetrics 与默认行内渲染器
      Blocks/         段落、标题、引用、列表、代码块、分割线、HTML、数学、Fallback
      Table/          TableMeasure、TableLayoutBuilder、MarkdownTableView、TableScrollWindowView
    Services/         资源加载、链接、剪贴板、高亮、测量、日志接口与默认实现
    Plugins/          IMarkdownPlugin / MarkdownPluginBuilder
Assets/MarkdownUGUI.Demo/       演示场景与示例插件（CalloutPlugin、异步 Demo 加载器）
Assets/MarkdownUGUI.Tests/      EditMode / PlayMode 测试
```

## 主题

```csharp
// 运行时默认主题
var theme = MarkdownTheme.CreateDefault();
theme.DocumentTheme.paddingLeft = 24;
theme.Text.fontSize = 16;
theme.Text.spriteAsset = MarkdownDefaultAssets.DefaultSpriteAsset; // 默认即内置 Twemoji 图集，可替换为自定义 TMP_SpriteAsset
theme.Inline.linkColor = Color.blue;
theme.Table.scrollWindow.maxHeight = 320;

// 行内图片：Smart（默认，智能布局）/ NewLine / InPlace
theme.Image.inlineLayout = InlineImageLayoutMode.Smart;
theme.Image.inlineMaxWidth = 240f;          // 0 表示沿用 maxWidth / 可用宽度（Smart/InPlace 行内流时生效）
theme.Image.inlineVerticalAlignment = InlineImageVerticalAlignment.Top; // 行内流中文本/图片相对行高的垂直位置：Top/Center/Bottom
theme.Table.image.enabled = true;            // 表格单元格图片
theme.Table.image.preferredWidth = 160f;     // 单元格图片参与列宽计算的期望宽度
theme.Table.image.marginTop = 2f;
theme.Table.image.marginBottom = 2f;

// 直接挂在资产的 Theme 字段，或代码 view.Theme = theme
```

主题模块：`DocumentTheme`（内边距/最大宽度/背景）、`Text`、`Heading`（H1–H6 独立字号/颜色/对齐/上下间距）、`Inline`（粗体/斜体/删除线/行内代码/链接/行内 HTML/行内数学）、`Paragraph`、`Quote`、`List`（符号、有序格式、缩进、任务勾选框）、`CodeBlock`（背景/边框/内边距/头部/复制按钮/代码字体与配色）、`Table`（含 `Table.image` 表格图片设置）、`Image`（含 `inlineLayout` / `inlineMaxWidth` / `inlineVerticalAlignment` / `maxWidth` / `maxHeight` / 占位与标题样式）、`Rule`、`Html`、`Streaming`（光标/闪烁/跟随尾部）、`Spacing`。

### 默认表情精灵图集（Text.spriteAsset）

- `MarkdownTextTheme.spriteAsset` 是 `TMP_SpriteAsset` 字段；所有由文本主题生成的 TMP 文本（段落、标题、列表、引用、表格单元格、行内流、代码标签等）都会自动应用。
- 默认值为包内 `Resources/MarkdownSprites/Twemoji_0.asset`：Twemoji 全面免费表情集（4009 个，CC-BY 4.0），分为 6 个 2048×2048 图集，`Twemoji_0` 通过 `fallbackSpriteAssets` 依次链接 `Twemoji_1..5`。
- 单码点 emoji（包括代理对，如 😀 `1f600`）直接写在 Markdown 文本中即可由 TMP 自动匹配精灵；多码点组合序列受 TMP 3.x 文本解析限制，可按名称从图集中查找/通过自定义行内渲染器输出 `<sprite name="1f600">`。
- 可在主题中设置 `theme.Text.spriteAsset = mySpriteAsset` 替换；置空时会回退到默认 Twemoji；`theme.Text.ResetToDefaults()` 也会恢复默认图集。
- 图集来源与许可见 `Resources/MarkdownSprites/TWEMOJI-LICENSE.txt` 与 `Plugins/THIRD-PARTY-NOTICES.md`。

修改主题字段后调用 `theme.NotifyChanged()`（或重新赋 `view.Theme`）即可让现有视图重新套用主题并重排。

### 自定义元素主题（继承扩展）

```csharp
[System.Serializable]
public class CalloutTheme : MarkdownElementTheme   // 也可以继承 MarkdownTextTheme 等内置主题
{
    public Color accentColor = Color.cyan;
    public Color backgroundColor = new Color(0xDDEEFFFF);
    public float padding = 10f;
}

// 方式 A：运行时/插件注册
theme.Set(new CalloutTheme { accentColor = Color.orange });

// 方式 B：自定义主题资产子类，Inspector 可调
public class MyMarkdownTheme : MarkdownTheme
{
    [SerializeField] private CalloutTheme callout = new CalloutTheme();
    public override void EnsureDefaults()
    {
        base.EnsureDefaults();
        RegisterElement(callout);
    }
}

// 渲染器中取用（缺失时自动创建并注册默认实例）
var calloutTheme = context.Theme.Get<CalloutTheme>();
```

## 替换 / 新增元素渲染器

```csharp
// 替换内置元素
view.Renderers.Replace<TableBlock>(new MyTableRenderer());
view.Renderers.ReplaceInline<LinkInline>(new MyLinkInlineRenderer());
// 也可用 view.Renderers.Register<TBlock>(renderer) 覆盖

// 新增自定义块模型（通过 Markdig mapper 产生 CustomBlock / 自定义类型）
view.Renderers.Register<MyCalloutBlock>(new MyCalloutBlockRenderer());
// 或按 ElementKey（CustomBlock 的 ElementKey 为 "custom:<CustomKind>"）
view.Renderers.RegisterKeyed("custom:note", "my:callout", (block, ctx, parent) =>
{
    var rect = MarkdownUi.CreateRect("MyCallout", parent);
    return rect.gameObject.AddComponent<MyCalloutView>();
});

// 按代码围栏语言替换代码块视图（默认只在围栏闭合后替换）
view.Renderers.RegisterFence("mermaid", new MyMermaidRenderer(), whileStreaming: false);
view.Renderers.RegisterFence("diff", new MyDiffRenderer());

// 注册后让现有内容按新渲染器重建
view.Rebuild();
```

块渲染器创建 `MarkdownBlockView` 子类，实现：

```csharp
public sealed class MyBlockView : MarkdownBlockView
{
    protected override void OnBind(MarkdownBlock node, MarkdownRenderContext ctx, bool isStreamingTail) { /* 构建/更新内容 */ }
    public override float Measure(float width, MarkdownRenderContext ctx) { /* 定位子对象并返回总高度（含外边距） */ }
    protected override void OnThemeChanged() { /* 重新读取 ctx.Theme 并 RequestRelayout() */ }
    protected override void OnRecycled() { /* 释放资源、清空引用；异步由基类取消 */ }
}
```

行内渲染器实现 `IMarkdownInlineRenderer<TInline>`，向 `context.Builder` 追加 TMP 富文本（文字用 `context.AppendLiteral(text)` 以 `<noparse>` 安全输出，链接用 `context.RegisterLink(inline)` + `<link="id">`）。渲染器切换后调用 `MarkdownView.Rebuild()`。

## 插件

```csharp
public sealed class CalloutPlugin : IMarkdownPlugin
{
    public string Name => "Callout Sample";

    public void Configure(MarkdownPluginBuilder builder)
    {
        builder.ConfigurePipeline(p => p.UseCustomContainers());
        builder.RegisterKeyedBlock("custom:note", new CalloutRenderer());
        builder.Theme.Set(new CalloutTheme());
        builder.SetAssetLoader(new MyAssetLoader());
    }
}

view.InstallPlugin(new CalloutPlugin());
```

`InstallPlugin` 会按新的解析选项重建流控制器并清空当前内容，请在开始渲染前调用（完整示例见 `Assets/MarkdownUGUI.Demo/Demo/DemoPlugins.cs`）。

## 异步加载

```csharp
public interface IMarkdownAssetLoader
{
    Task<Sprite> LoadSpriteAsync(string url, CancellationToken cancellationToken);
}
```

默认实现 `UnityWebRequestAssetLoader` 支持 `resource:path`、`file://`、`http(s)://` 并按 URL 缓存，可解码 PNG / JPEG / WebP（WebP 在 Windows 使用内置的 `Plugins/x86_64/libwebp.dll`，Android 使用 `BitmapFactory`，其余平台可替换 `IMarkdownAssetLoader`）。加载 `http://`（非 HTTPS）图片需要 Unity 的 `Project Settings > Player > Allow downloads over HTTP`（本工程已设为 `Always allowed`，对应 `ProjectSettings.asset` 的 `insecureHttpOption: 2`）；当该设置未生效时，默认加载器还会对 `http://` 使用 `HttpClient` 回退下载，保证图片仍可渲染。替换方式：

```csharp
view.Context.Assets = new MyAssetLoader();       // 例如 Addressables / 本地缓存 / 模拟延迟
```

图片统一按行内元素渲染（不再存在独立的 `ImageBlock` / 图片块提升逻辑）：

- 解析层所有图片都保持为行内 `LinkInline`（`IsImage == true`），与文本处于同一行内流；`MarkdownInlineFlow` 将段落/标题/表格单元格的行内内容拆分为文本段和图片段，按原始顺序布局。图片与文字混排时不再降级成 `[image: alt]` 占位链接。
- 每张图片由 `MarkdownImageView` 独立异步加载，加载完成/失败会向上触发所属段落或表格重布局；流式更新只重绑变化的文本段，未变化的图片行不会重复请求。
- 布局与尺寸由 `MarkdownImageTheme` 控制：
  - `inlineLayout = InlineImageLayoutMode.Smart`（**默认**，智能布局）：
    - 图片位于连续文本段中（段落/标题里图片前后有可见文本）时，使用行内流渲染：图片在原始位置与相邻文本同行排列，放不下自动换行，并受 `inlineMaxWidth` 限制最大宽度。
    - 图片位于独立单行/纯图片段落，或表格单元格等有可用空间时，尽量占满可用宽度（忽略 `inlineMaxWidth`，仍受 `maxWidth` / `maxHeight` 约束）。
  - `inlineLayout = InlineImageLayoutMode.NewLine`：每遇到图片就强制换行，图片独占一行渲染。
  - `inlineLayout = InlineImageLayoutMode.InPlace`：始终渲染到原始位置，与相邻文本同行流式排列，放不下时自动换行。
  - `inlineMaxWidth`：限制行内流图片（`Smart` 连续文本 / `InPlace` / 显式 `NewLine`）的最大宽度（0 表示沿用 `maxWidth` / 可用宽度），同时仍受 `maxWidth`、`maxHeight` 约束，用于限制图片面积。
  - `inlineVerticalAlignment`（默认 `InlineImageVerticalAlignment.Top`）：行内流（`InPlace` 或 `Smart` 连续文本流）中同一行文本与图片相对行高的垂直对齐位置，可选 `Top`（顶部）、`Center`（居中）、`Bottom`（底部）。
- 表格单元格图片使用同一套行内流：`MarkdownTableTheme.image.enabled` 控制是否渲染；`preferredWidth` 是参与列宽计算的期望宽度；`marginTop` / `marginBottom` 控制边距。关闭时单元格回退为 `[image: alt]` 占位文本。
- **失败缓存与手动重试**：
  - 默认加载器 `UnityWebRequestAssetLoader` 会把失败请求作为失败负缓存保留；滚动表格/行槽复用/视图重建等重复绑定同一 URL 时不会再次发起网络请求，避免反复失败导致的抖动。
  - 失败占位保持与加载中相同的尺寸（默认），`MarkdownImageView` 只在实际测量高度变化时才触发祖先段落/表格重排；同高度状态切换只更新视觉内容，不会抖动下方元素。
  - 失败图片可点击手动重试（提示文案由 `MarkdownImageTheme.retryHint` 配置，默认 `" (click to retry)"`）；也可代码调用 `imageView.Retry()`。重试会通过 `IMarkdownAssetRetryController.ClearFailed(url)` 清除该 URL 的失败缓存后重新请求；`UnityWebRequestAssetLoader.ClearCache()` 可清空全部成功/失败缓存。自定义加载器可实现 `IMarkdownAssetRetryController` 支持手动重试。
- 图片段由 `MarkdownImageView` 渲染；如需完全自定义图片元素，可替换 `ParagraphBlockView` / `MarkdownTableView` 或通过自定义主题/插件扩展。

自定义异步块视图在 `OnActivateAsync(CancellationToken ct)` 中调用基类 `RunAsync`：

```csharp
protected override void OnActivateAsync(CancellationToken ct)
{
    RunAsync(
        token => Context.Assets.LoadSpriteAsync(((MyBlock)Node).Url, token),
        sprite => { ApplySprite(sprite); RequestRelayout(); },
        error => { ShowError(error); RequestRelayout(); });
}
```

视图被重绑定/回收/销毁时令牌自动取消；异步完成后若视图已绑定到别的节点，结果会被丢弃。

## 表格与滑动窗口

- 表格是否进入**滑动窗口只由实际渲染尺寸决定**：行数/列数本身不会触发窗口。
  - 先按可用渲染宽度做内联排版；若整体高度超过 `maxHeight`，或表格宽度超过可渲染宽度（需要横向滚动），才切换为滑动窗口；
  - 能在 `maxHeight` 内且宽度放得下的表格始终内联渲染（不创建嵌套 `ScrollRect`，鼠标滚轮正常滚动外层文档）。
- 进入滑动窗口后：文档内占位高度不超过 `maxHeight`，表头吸顶（`stickyHeader`），横纵滚动条按需显示，正文行虚拟化（`virtualizationEnabled` / `virtualizationBufferRows`）；窗口宽度不超过可用宽度（可设 `maxWidth`）。仅横向溢出的窗口不预留垂直滚动条宽度，滚轮在无垂直滚动时交给外层文档滚动。
- `TableScrollWindowTheme` 字段：
  - 启用条件：`enabled`、`maxHeight`（默认 360，`<=0` 表示不限制高度）；可用渲染宽度由外层布局决定，也可用 `maxWidth` 进一步限制窗口最大宽度
  - 窗口：`maxHeight`、`maxWidth`、`marginTop/Bottom`、`padding`、`backgroundColor`、`borderColor`、`borderWidth`
  - 吸顶与滚动条：`stickyHeader`、`stickyHeaderDivider`；`verticalScrollbar` / `horizontalScrollbar`（`size`、`trackColor`、`handleColor`、`autoHide`、`spacing`）
  - 虚拟化与其他：`virtualizationEnabled`、`virtualizationBufferRows`、`wheelScrollEnabled`、`showSizeLabel`、`sizeLabelFormat`、`sizeLabelColor`、`sizeLabelFontSize`、`sizeLabelHeight`
- 单元格图片：`image.enabled`、`image.preferredWidth`、`image.marginTop/marginBottom`；支持异步加载后重算行高/列宽、内联表格与滑动窗口两种模式、以及行虚拟化。
- 表头 `header`（`backgroundColor`、`textColor`、`fontSize`、`fontStyle`、`horizontalAlignment`、`verticalAlignment`、`horizontalPadding`、`verticalPadding`、`lineSpacing`、`minHeight`）与表内容 `body`（`backgroundColor`、`useAlternatingRows`、`alternateRowBackgroundColor`、`textColor`、`fontSize`、`fontStyle`、`horizontalAlignment`、`verticalAlignment`、`horizontalPadding`、`verticalPadding`、`lineSpacing`）分别配置。
- 列宽：`widthMode`（Auto/Equal）、`expandToFillWidth`、`minColumnWidth`、`maxColumnWidth`、`respectMarkdownAlignment`（是否按 Markdown `:---:` 对齐覆盖主题对齐）、`borderColor/Width`、`columnDividerWidth`、`rowDividerWidth`。

## 流式管线说明

```
Push(delta) / Complete()                [任意线程]
  → MarkdownStreamController：入口缓冲、StreamPacer 平滑放出
  → MarkdownStreamController.Tick(now)  [主线程 Update]
  → MarkdownStreamDocument：后台单线程合并解析
       └ StreamTailHealer.Complete（未完成时修复尾部）
       └ MarkdigMarkdownParser → 不可变 MarkdownDocumentSnapshot
  → MarkdownView.Update 每帧最多应用一次最新快照
       └ MarkdownNodeDiff → BlockViewCollection 复用/新建/回收视图 → Measure → 手动布局
```

### 性能与首部冻结

流式追加时不会重新渲染或重新测量已经完成的块：

- **视图层冻结**：`MarkdownBlockView` 缓存上次测量宽度/高度；`BlockViewCollection` 对未变化的块直接复用缓存高度，并且只有布局位置/尺寸真正变化时才写入 `RectTransform`。正在流式增长的尾部块更新时，前面的段落、引用、列表、代码块、表格等已完成视图不会再次调用 `Measure`，也不会触发布局重建。
- **解析层前缀复用**：`MarkdigMarkdownParser` 在解析新快照时，对源码 span 未变化的顶层前缀块直接复用上一快照的模型对象，并跳过这些块的子节点映射与指纹计算；遇到链接引用定义（可能反向影响前缀）或自定义 pipeline/mapper 时自动关闭该优化，保证语义正确。
- **局部失效**：主题切换、宽度变化、异步图片加载完成等通过 `RequestRelayout` 向上标记祖先视图并只重新测量受影响的链路，前缀中无关的块继续保持冻结。
- **背景解析合并**：`MarkdownStreamDocument` 后台单线程合并解析版本，`StreamPacer` 负责把网络突发片段平滑成逐帧输出。

`MarkdownUGUI.Core` 可脱离 Unity 单独编译和测试，也可用于其他前端适配层。

## 演示与测试

- 演示场景：用编辑器菜单 `MarkdownUGUI > Create Demo Scene` 生成 `Assets/MarkdownUGUI.Demo/Scenes/MarkdownDemo.unity`，进入 Play 模式即可看到流式渲染、Callout 插件、代码块、小表格、大表格滑动窗口与异步图片。
- EditMode 测试：`Assets/MarkdownUGUI.Tests/EditMode`（Core 解析/尾修复/节奏器/流式/diff、主题、Registry、表格列宽算法）。
- PlayMode 测试：`Assets/MarkdownUGUI.Tests/PlayMode/RenderingTests.cs`（基础块渲染、流式、代码块复制、行内图片 NewLine/InPlace 与最大宽度、表格/滑动窗口单元格异步图片、表格内联/滑动窗口/溢出/虚拟化）。
