# MarkdownUGUI 流式渲染器实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在 Unity 2022.2+ 的 UGUI 中实现基于 Markdig 的高扩展、可换肤、支持流式输出的 Markdown 渲染库，含主题、可替换元素渲染器、表格滑动窗口与异步元素加载。

**Architecture:** 两层程序集：`MarkdownUGUI.Core`（纯 C#：模型/Markdig 解析、流式工作器、尾修复、节奏器、快照 diff，不引用 UnityEngine）与 `MarkdownUGUI.Runtime`（TextMeshPro + UGUI：主题、注册表、上下文服务、块/行内渲染器、手动布局、表格滑动窗口、异步加载）。`MarkdownView` 在 `Update` 驱动节奏器、拉取后台快照、做 diff/视图复用与布局。

**Tech Stack:** Unity 2022.3.62f3（兼容 2022.2+，C# 9）、UGUI 1.0.0、TextMeshPro 3.0.7（仅 TMP，不用旧版 Text）、Markdig 0.41.3 `netstandard2.1`、NUnit（Unity Test Framework / 本地 dotnet 验证）。

**Spec:** [docs/superpowers/specs/2026-12-31-markdown-ugui-renderer-design.md](../specs/2026-12-31-markdown-ugui-renderer-design.md)

## Global Constraints

- Core 程序集 `noEngineReferences: true`，不引用 UnityEngine；Runtime 不直接引用 Markdig（经 Core 的 `MarkdownParserOptions` 暴露扩展点）。
- 文本渲染只用 TextMeshPro（`TextMeshProUGUI`），不使用旧版 `UnityEngine.UI.Text`。
- 不使用 file-scoped namespace、collection expressions `[]`、`required`、非泛型 `TaskCompletionSource`、`record`/`init` 等 Unity 2022.2 C# 9 下可能缺运行库的特性；目标 C# 9。
- 表格“窗口”是文档内嵌的有界滚动视口（滑动窗口），不是弹窗/遮罩/悬浮层。
- 所有元素渲染器通过 `MarkdownRenderRegistry` 注册、可替换；所有样式来自 `MarkdownTheme`（ScriptableObject + 可序列化 `MarkdownElementTheme` 模块），不写死在视图里。
- 流式路径：任意线程 `Push`/`Complete`，后台单线程解析（合并脏版本），主线程每帧最多应用一次最新快照；视图按 key/指纹 diff 复用。
- 异步元素：通过 `IMarkdownAssetLoader` + 视图 CTS/版本校验 + 完成后 `RequestRelayout`；默认图片块异步加载。
- 默认字体回退 `TMP_Settings.defaultFontAsset`；项目需导入 TMP Essentials（实施时处理）。
- Core 逻辑须有 NUnit 测试；Unity 侧至少完成编译验证与可行的 EditMode/PlayMode 测试，最终如实报告实际跑过的验证。

## Review Focus

- 流式文本在未闭合语法（`**bold`、`` `code ``、`[t](url`、未闭合围栏、表格只到达表头分隔行）时的显示与闭合后的转变。
- 相邻块在流式追加时只更新尾部块、不重建整篇；块 key 变化（如段落被解析为表格/列表）时正确替换视图。
- 大表格/宽表格在滑动窗口内：高度受限、表头吸顶、横纵滚动、缩放宽度变化后重新测量、虚拟化行复用与链接点击。
- 异步图片取消/重绑定/失败/回退字体为空时不崩、不写入已回收视图。
- 主题为空、自定义主题模块、运行时换主题、字体资源缺失、TMP Essentials 未导入时的健壮性。

---

### Task 1: 引入 Markdig 与程序集骨架

**Files:**
- Create: `Assets/MarkdownUGUI/Plugins/Markdig.dll`（从 0.41.3 nupkg 提取 `lib/netstandard2.1/Markdig.dll`）
- Create: `Assets/MarkdownUGUI/Plugins/THIRD-PARTY-NOTICES.md`
- Create: `Assets/MarkdownUGUI/Core/MarkdownUGUI.Core.asmdef`
- Create: `Assets/MarkdownUGUI/Runtime/MarkdownUGUI.Runtime.asmdef`
- Create: `Assets/MarkdownUGUI.Tests/EditMode/MarkdownUGUI.EditModeTests.asmdef`
- Create: `Assets/MarkdownUGUI.Tests/PlayMode/MarkdownUGUI.PlayModeTests.asmdef`

**Interfaces:**
- Produces: asmdef 名称 `MarkdownUGUI.Core`、`MarkdownUGUI.Runtime`、`MarkdownUGUI.EditModeTests`、`MarkdownUGUI.PlayModeTests`；Runtime 引用 `MarkdownUGUI.Core`、`Unity.TextMeshPro`、`UnityEngine.UI`。

- [ ] 提取 Markdig 0.41.3 netstandard2.1 DLL 到 Plugins，并写许可证声明（Markdig BSD-2-Clause；流式思想参考 TKCode.Arc MIT；尾修复参考 vercel/streamdown remend Apache-2.0）。
- [ ] 创建 asmdef：Core `noEngineReferences: true`；Runtime 按上述引用；测试 asmdef 引用 Core/Runtime 并设置 `optionalUnityReferences: ["TestAssemblies"]`、`includePlatforms: ["Editor"]`（PlayMode 为空平台）。
- [ ] 验证：Core 用临时/本地 dotnet 编译引用 Markdig 通过；Unity 打开/刷新后无编译错误。

### Task 2: Core 模型与 Markdig 映射解析器

**Files:**
- Create: `Core/Model/MarkdownNode.cs`（`SourceSpan`、`MarkdownNode`、`MarkdownBlock`、`MarkdownInline` 及全部节点类型）
- Create: `Core/Model/MarkdownDocumentSnapshot.cs`
- Create: `Core/Parsing/IMarkdownParser.cs`
- Create: `Core/Parsing/MarkdownParserOptions.cs`
- Create: `Core/Parsing/MarkdigMarkdownParser.cs`
- Test: `Tests/EditMode/Core/MarkdigParserTests.cs`

**Interfaces:**
- Produces: `SourceSpan(int start,int length,int line,int column)`（`End` 为 exclusive）、`MarkdownNode { SourceSpan Span; long StableKey; int Fingerprint; string ElementKey; }`、`MarkdownDocumentSnapshot { Version; IsComplete; Source; OriginalSource; IReadOnlyList<MarkdownBlock> Blocks; int FrozenCount; }`、`SourceSpan? RawSpan`（供尾修复/高亮用）、节点类见设计 §6.1、`IMarkdownParser.Parse(string source, string originalSource, long version, bool isComplete, MarkdownDocumentSnapshot previous = null)`、`MarkdownParserOptions`（`PipeTables/TaskLists/EmphasisExtras/AutoLinks/Mathematics/PromoteStandaloneImage/ConfigurePipeline/BlockMappers/InlineMappers`）。
- StableKey：顶层块 `((long)Span.Start << 16)`，同快照内相同 start 用递增序号低 16 位消歧；指纹 FNV-1a 含类型/关键字段/文本/子指纹。

- [ ] 写解析单测（标题/段落/强调/删除线/行内代码/链接/图片/HTML/未闭合围栏 `IsOpen`/代码文本/引用/列表嵌套/任务列表/表格对齐与单元格富文本/独占段落图片提升/数学块/未知降级），运行确认失败（未实现）。
- [ ] 实现模型与解析器：用 `MarkdownPipelineBuilder().UsePreciseSourceLocation().UsePipeTables().UseTaskLists().UseEmphasisExtras().UseAutoLinks().UseMathematics()` + `ConfigurePipeline`；代码块文本取 `codeBlock.Lines.ToString()` 去尾换行；`FencedCodeBlock.ClosingFencedCharCount == 0` 判定 `IsOpen`；表格从 `TableColumnDefinition.Alignment` 与 `TableRow/TableCell`（取 cell 内 Paragraph/Inline）映射；`SourceSpan` 转 0 起始 `SourceSpan`（End=markdig.End+1）。
- [ ] 运行单测全部通过。

### Task 3: Core 快照 Diff

**Files:**
- Create: `Core/Streaming/MarkdownNodeDiff.cs`
- Test: `Tests/EditMode/Core/NodeDiffTests.cs`

**Interfaces:**
- Produces: `enum DiffKind { Insert, Update, Remove }`、`struct DiffOp(DiffKind kind, int index, MarkdownBlock block)`、`static List<DiffOp> MarkdownNodeDiff.Compute(IReadOnlyList<MarkdownBlock> previous, IReadOnlyList<MarkdownBlock> next)`。

- [ ] 写单测：相等返回空；纯插入/删除；同 key 指纹变化为 Update；中间块替换；key 乱序/双指针归并。
- [ ] 实现双指针 diff（相同 key 且引用相同或指纹/类型/span 相同跳过，否则 Update；旧 key 小 Remove，新 key 小 Insert；尾部剩余处理）。
- [ ] 运行单测通过。

### Task 4: Core 尾修复 `StreamTailHealer`

**Files:**
- Create: `Core/Healing/StreamHealOptions.cs`
- Create: `Core/Healing/StreamTailHealer.cs`
- Create: `Core/Healing/HealHandlers.cs`
- Test: `Tests/EditMode/Core/TailHealerTests.cs`

**Interfaces:**
- Produces: `StreamHealOptions`（各开关、`LinkMode`、`CustomHandlers`、`Complete(string)` 入口缓存步骤）、`StreamTailHealer.Complete(string text)`、占位常量 `IncompleteLinkUrl = "markdownugui:incomplete-link"`、`IncompleteImageUrl = "markdownugui:incomplete-image"`。

- [ ] 写单测：未闭合 `**`/`*`/`__`/`_`/`~~` 补全且幂等；未闭合行内代码/多反引号；未闭合链接与图片占位；未闭合 `[text`；尾 HTML 标签清理；未闭合围栏内不修复行内语法；硬换行双空格保留、单个尾空格去除；`LinkMode.TextOnly`；自定义 handler 优先级。
- [ ] 实现：扫描开放围栏（行首 ≤3 空格 + 3 个以上 `` ` ``/`~`，闭合匹配）→ 若在围栏内跳过行内修复；实现链接/图片、强调、行内代码、HTML 尾清理、数学（可选）处理器，按优先级执行，缓存步骤。
- [ ] 运行单测通过。

### Task 5: Core 节奏器 `StreamPacer`

**Files:**
- Create: `Core/Pacing/StreamPacer.cs`
- Create: `Core/Pacing/StreamPacerOptions.cs`
- Test: `Tests/EditMode/Core/StreamPacerTests.cs`

**Interfaces:**
- Produces: `PacingPreset`、`RevealUnit`、`StreamPacerOptions`（字段见设计 §6.3）、`StreamPacer.Push(ReadOnlySpan<char>, TimeSpan)`、`ReadOnlySpan<char> Tick(TimeSpan)`（或返回 string/追加到 StringBuilder）、`Flush`、`Backlog/IsFinished/IsDrained/Arrived/Revealed`、`GetFadingTail(TimeSpan)`；测试注入单调 `TimeSpan`。

- [ ] 写单测：突发 100 字在 0 时刻 Push 后 Tick 不会一次全放出；MaxLag 内全部放出；流结束后 MinDrain~MaxDrain 内排空；BypassThreshold 一次放出；surrogate pair/CJK 不拆半；Word/Phrase 单位边界；空闲后不按空闲时长突放；Reveal 历史。
- [ ] 实现环形字符缓冲、滑动平均到达速率、目标落后时间、carry 小数速率、maxLag 强制放出、字素/单位边界回退、drain 速率、flush。
- [ ] 运行单测通过。

### Task 6: Core 流式文档与控制器

**Files:**
- Create: `Core/Streaming/MarkdownStreamDocument.cs`
- Create: `Core/Streaming/MarkdownStreamOptions.cs`
- Create: `Core/Streaming/MarkdownStreamController.cs`
- Test: `Tests/EditMode/Core/StreamDocumentTests.cs`、`StreamControllerTests.cs`

**Interfaces:**
- Produces: `MarkdownStreamDocument(MarkdownParserOptions, StreamHealOptions)` 的 `Append/Complete/Reset/Load/LoadNow/Clear/Latest/Version/IsComplete/WhenIdle/SnapshotReady`；`MarkdownStreamOptions`；`MarkdownStreamController(options)` 的 `Push(string)`（线程安全）/`Complete()`/`Flush()`/`Reset(string)`/`Tick(TimeSpan now)` 返回 `StreamTickResult { int AppendedChars; bool IsStreaming; bool IsCompleted; }`、`Document`、`Pacer`、`IsStreaming`。
- 工作器状态机 `Idle/Running/RunningDirty`；解析异常保留旧快照并触发 `OnError`；完成后 Append 抛 `InvalidOperationException`。

- [ ] 写单测：Append 后 WhenIdle 得到快照且版本一致；连续 Append 合并且最终包含全部文本；未完成时快照经过尾修复；Complete 后 `IsComplete`；Reset/Load；LoadNow 同步；异常保留旧快照；Worker 并发安全（循环 Append + 等空闲）。
- [ ] 写控制器单测：非平滑模式 Tick 直接追加；平滑模式 Push→按 Tick 逐步放出；Complete 后 Tick 最终 Document.Complete；Flush 一次排空；Reset。
- [ ] 实现并跑通。

### Task 7: Runtime 主题体系

**Files:**
- Create: `Runtime/Theme/MarkdownElementTheme.cs`
- Create: `Runtime/Theme/MarkdownTheme.cs`
- Create: `Runtime/Theme/ThemeModules.cs`（Text/Heading/Inline/Quote/List/CodeBlock/Table/Image/Rule/Html/Streaming/Spacing/Document 模块与嵌套类）
- Test: `Tests/EditMode/Runtime/ThemeTests.cs`

**Interfaces:**
- Produces: `MarkdownElementTheme { virtual void ResetToDefaults() }`；`MarkdownTheme` 字段与 API `CreateDefault()/Default/EnsureDefaults()/Get<T>()/Set<T>()/RegisterElement<T>()/NotifyChanged/Changed`；所有表格主题字段（含 `TableScrollWindowTheme` 完整字段）。
- 默认颜色/字号示例：文本 16px、主文字色 `#E6E6E6`、强调色 `#4DA3FF`、代码背景 `#1E1E1E`、表头背景 `#2D2D30`、表体交替 `#252526`、边框 `#3F3F46`、窗口最大高度 360、行阈值 8、列阈值 5。

- [ ] 写单测：`CreateDefault` 所有模块非空且值合理；`Get<T>()` 返回内置模块；`Set<T>(new CalloutTheme())` 可取回；派生 `MarkdownTheme` 在 `EnsureDefaults` 注册自定义模块且取回同一实例；重复 `EnsureDefaults` 不重复注册；`ResetToDefaults` 恢复；`Get` 缺失的自定义模块创建默认实例。
- [ ] 实现全部主题模块（`MarkdownTableTheme` 字段：`Header`、`Body`、`BorderColor`、`BorderWidth`、`WidthMode`、`ExpandToFillWidth`、`MinColumnWidth`、`MaxColumnWidth`、`RespectMarkdownAlignment`、`AlternatingRowColors`、`AlternateRowBackground`、`ColumnDividerWidth`、`RowDividerWidth`、`OuterPadding`、`MarginBefore/After`、`ScrollWindow = new TableScrollWindowTheme()`）。
- [ ] 运行测试通过。

### Task 8: Runtime 上下文、注册表、视图基类与池

**Files:**
- Create: `Runtime/Rendering/MarkdownRenderContext.cs`
- Create: `Runtime/Rendering/MarkdownRendererRegistry.cs`
- Create: `Runtime/Rendering/MarkdownBlockView.cs`
- Create: `Runtime/Rendering/MarkdownBlockViewPool.cs`
- Create: `Runtime/Rendering/BlockViewCollection.cs`
- Create: `Runtime/Rendering/Inline/InlineRenderContext.cs`（骨架）
- Create: `Runtime/Services/ServiceInterfaces.cs`、`Runtime/Services/DefaultServices.cs`（Link/Clipboard/Logger/TextMeasurer）
- Test: `Tests/EditMode/Runtime/RegistryTests.cs`

**Interfaces:**
- Produces: `IMarkdownBlockRenderer`、`IMarkdownBlockRenderer<T>`、`IMarkdownInlineRenderer`、`IMarkdownInlineRenderer<T>`、`MarkdownRendererRegistry.Register/Replace/RegisterKeyed/RegisterInline/ReplaceInline/CreateView/CreateInline`；`MarkdownBlockView` 生命周期 `Bind/Measure/OnBind/OnThemeChanged/OnRecycled/OnActivateAsync/RunAsync/RequestRelayout/Rect/Node/Fingerprint`；`BlockViewCollection.Apply(IReadOnlyList<MarkdownBlock>, float width, MarkdownRenderContext, bool isStreamingTail)` 返回高度；`MarkdownBlockViewFactory`。
- 解析顺序：ElementKey 注册 → 运行时类型精确 → 基类逐级 → fallback。
- `BlockViewCollection.Apply` 用 `MarkdownNodeDiff` 应用操作，可复用条件 `same RendererId && renderer.CanReuseView`（或 view 节点类型一致）。

- [ ] 写单测（不依赖 UI 的部分）：注册/替换/按基类查找/ElementKey/fallback 解析；池 Get/Release 复用与容量。
- [ ] 实现接口、注册表、池、BlockViewCollection（Measure/布局逻辑依赖 RectTransform，用 PlayMode 验证）。
- [ ] 运行注册表/池单测通过。

### Task 9: 行内渲染管线与基础块视图

**Files:**
- Create: `Runtime/Rendering/Inline/DefaultInlineRenderers.cs`（Text/Emphasis/Code/Link/LineBreak/Html/Math/Fallback）
- Create: `Runtime/Rendering/MarkdownInlinePipeline.cs`
- Create: `Runtime/Rendering/MarkdownLinkClickHandler.cs`
- Create: `Runtime/Rendering/UiFactory.cs`（创建 RectTransform/Image/TMP 的辅助）
- Create: `Runtime/Rendering/Blocks/ParagraphBlockView.cs`、`HeadingBlockView.cs`、`QuoteBlockView.cs`、`ListBlockView.cs`、`RuleBlockView.cs`、`HtmlBlockView.cs`、`MathBlockView.cs`、`FallbackBlockView.cs`
- Create: `Runtime/Rendering/DefaultRenderers.cs`
- Test: `Tests/PlayMode/RenderingBasicsTests.cs`

**Interfaces:**
- Produces: `MarkdownInlinePipeline.Render(IReadOnlyList<MarkdownInline> inlines, InlineRenderContext ctx, Dictionary<string, MarkdownLinkTarget> links)` 返回富文本；文本用 `<noparse>`，链接用 `<link="id">`；`MarkdownLinkClickHandler : IPointerClickHandler`。
- 默认块视图按设计 §7.5 实现；`Measure` 用 TMP `GetPreferredValues(richText, width, 0).y`（设置 `enableWordWrapping=true`、`richText=true`、字体/字号/行距后再测）。

- [ ] PlayMode 测试：创建 Canvas + MarkdownView（最小实现）设置 `# 标题\n\n**粗体**与[链接](https://x)\n\n- 项目\n- [x] 任务\n\n> 引用\n\n---`，Update 后子块数、文本内容、链接点击事件、每块高度 > 0。
- [ ] 实现行内与上述视图及布局。
- [ ] 运行/编译验证通过。

### Task 10: 代码块视图（复制/语言/高亮扩展点）

**Files:**
- Create: `Runtime/Rendering/Blocks/CodeBlockView.cs`
- Test: `Tests/PlayMode/CodeBlockTests.cs`

**Interfaces:**
- Produces: `IMarkdownSyntaxHighlighter { string Highlight(string code, string language, MarkdownRenderContext ctx) }`（返回 TMP 富文本或 null）；复制按钮调用 `IMarkdownClipboard.SetText`；`IsOpen` 时隐藏/禁用头部操作。

- [ ] 测试：代码块有语言标签与复制按钮；点击复制写入 clipboard 服务；未闭合围栏 `IsOpen` 时按代码样式显示无崩溃；自定义高亮器替换文本颜色标签生效。
- [ ] 实现背景、头部（语言/复制）、等宽代码 TMP（`<noparse>`）、换行、内边距、测量；主题控制。
- [ ] 运行通过。

### Task 11: 异步图片与资源加载

**Files:**
- Create: `Runtime/Services/IMarkdownAssetLoader.cs`、`Runtime/Services/UnityWebRequestAssetLoader.cs`
- Create: `Runtime/Rendering/Blocks/ImageBlockView.cs`
- Test: `Tests/PlayMode/ImageBlockAsyncTests.cs`

**Interfaces:**
- Produces: `Task<Sprite> LoadSpriteAsync(string url, CancellationToken ct)`；默认加载器支持 `http(s)://`、`file://`、`resource:`、`builtin:`?（`resource:` 用 Resources.Load；其余用 UnityWebRequest）；`ImageBlockView` 占位/加载中/成功/失败状态与尺寸计算，完成后 `RequestRelayout()`。
- 测试加载器为可控 `TaskCompletionSource` 的 mock，验证占位高度→完成→请求重布局、失败显示 alt、取消/重绑定丢弃结果。

- [ ] 写 PlayMode 测试。
- [ ] 实现加载器、视图、主线程回调守卫（`RunAsync` 在 Update 泵回调或保证主线程）。
- [ ] 验证通过。

### Task 12: 表格核心与内联表格

**Files:**
- Create: `Runtime/Rendering/Table/TableMeasure.cs`
- Create: `Runtime/Rendering/Table/TableViewCore.cs`
- Create: `Runtime/Rendering/Table/MarkdownTableView.cs`
- Test: `Tests/EditMode/Runtime/TableLayoutTests.cs`（纯算法部分）、`Tests/PlayMode/TableInlineTests.cs`

**Interfaces:**
- Produces: 列宽/行高计算（可测纯函数输入自然宽度/最小最大/可用宽度/模式，输出列宽与是否水平溢出）；`TableViewCore.BuildInline(parent, table, width, ctx)` 返回高度；`MarkdownTableView` 决策内联 vs 滑动窗口（阈值判断函数可单测）。

- [ ] 单测列宽：total < avail 扩展/均分；total > avail 压缩到 min，仍超出标记 horizontalOverflow；maxColumnWidth 钳制；空单元格/长词。
- [ ] 实现 `TableMeasure`、`TableViewCore`（背景/分隔线/单元格富文本/对齐/边距/链接点击）、`MarkdownTableView` 内联分支。
- [ ] PlayMode 测试：3×3 表格内联渲染高度 > 0、表头/表体文字正确、列对齐与主题颜色生效、单元格内 **粗体**/`code` 渲染。
- [ ] 验证通过。

### Task 13: 大表格滑动窗口（有界滚动视口 + 吸顶表头 + 行虚拟化）

**Files:**
- Create: `Runtime/Rendering/Table/TableScrollWindow.cs`
- Create: `Runtime/Rendering/Table/MarkdownScrollWheelForwarder.cs`
- Modify: `Runtime/Rendering/Table/MarkdownTableView.cs`（模式切换）
- Test: `Tests/PlayMode/TableScrollWindowTests.cs`

**Interfaces:**
- 滑动窗口结构：外框 RectTransform（背景+边框+padding）→ 水平滚动内容（宽度=表总宽）→ 顶部吸顶表头行 + 垂直 ScrollRect（正文内容高度=Σ行高，viewport 高度=maxHeight-表头高）+ 垂直滚动条 + 水平滚动条；水平滚动时表头与正文同步；垂直滚动时按 `firstVisibleRow/lastVisibleRow ± buffer` 激活池化行；`TableScrollWindow.Measure` 返回受限高度；表格行/列数或宽度、主题变化时重建。
- `TableScrollWindow` 继承/持有视图引用，回收时取消滚动监听、清空行池。

- [ ] PlayMode 测试：12 行表格（阈值 8）渲染为滑动窗口且块高度 ≤ `MaxHeight`；5 列 + 窄宽触发水平溢出与横向滚动条；滚动到中部后可见行对象数量 ≤ 可视行数 + 2*buffer；表头始终可见（sticky）；横向 normalizedPosition 变化后表头 x 同步；流式追加让 7 行表增长到 9 行时从内联切换为滑动窗口；主题修改 `MaxHeight` 后重布局。
- [ ] 实现并运行通过。

### Task 14: 插件、示例、演示场景、文档

**Files:**
- Create: `Runtime/Plugins/IMarkdownPlugin.cs`、`Runtime/Plugins/MarkdownPluginBuilder.cs`
- Create: `Assets/MarkdownUGUI.Demo/Demo/MarkdownDemoBootstrap.cs`、`DemoPlugins.cs`（CalloutPlugin + 自定义主题/自定义加载器）、`MarkdownUGUI.Demo.asmdef`
- Create: `Assets/MarkdownUGUI.Demo/Scenes/MarkdownDemo.unity`（可由 Editor 脚本/批处理生成）
- Create: `Assets/MarkdownUGUI/README.md`（中文：快速开始、架构、扩展指南、主题字段、表格滑动窗口说明）
- Modify: 导入 TMP Essentials（从包内 unitypackage 解压/导入到 `Assets/TextMesh Pro`）

**Interfaces:**
- Produces: `IMarkdownPlugin.Configure(MarkdownPluginBuilder)`；builder 暴露 Registry/ParserOptions/Theme/Context 与便捷 `RegisterBlock/RegisterInline/AddFenceRenderer/SetService`；`MarkdownView.InstallPlugin`；`MarkdownView` 完整公开 API（`Push/Complete/SetMarkdown/Clear/Reset/InstallPlugin/Rebuild/Relayout/Theme/Registry/Context/FollowTail/Events`）。

- [ ] 实现 `MarkdownView` 完整（Update 驱动 controller、快照应用、跟随尾部、流式光标、宽度变化重布局、主题刷新、事件转发、主线程回调泵）。
- [ ] 示例插件 `CalloutPlugin`：`UseCustomContainers()` + `CustomContainer` → `CustomBlock("callout")` + `CalloutBlockView`（使用继承 `MarkdownElementTheme` 的 `CalloutTheme`）+ 注册。
- [ ] Demo 引导程序程序化创建 Canvas/ScrollRect/Viewport/Content(MarkdownView)/EventSystem，Mock 异步图片加载器，定时分片 Push 富文本示例（标题、强调、链接、引用、列表/任务、代码块、小表格、12 行大表格（滑动窗口）、异步图片），提供重置按钮/自动重播。
- [ ] 导入 TMP Essentials（解压 unitypackage 或 Editor 导入），确认真实运行。
- [ ] 写 README（含表格滑动窗口所有主题字段说明、扩展渲染器/主题/插件示例、异步加载器替换示例）。

### Task 15: 完整验证与修复

**Files:**
- Modify: 修复测试/编译暴露的问题。

- [ ] 本地 dotnet 编译 Core + Runtime（引用 Unity 2022.3 DLL、TMP/UGUI DLL、Markdig）无错误。
- [ ] 运行 Core NUnit 测试（本地 dotnet 或 Unity EditMode）全部通过。
- [ ] 检查 Unity Editor.log 编译结果（打开中的编辑器自动刷新），修复所有错误/警告（必要时生成报告）。
- [ ] 运行 Unity PlayMode/Demo 验证（如果批处理可行则跑 NUnit PlayMode；否则用可用的编辑器/复制项目批处理方式）；记录实际执行的命令与结果，不夸大。
- [ ] 最终对照 Spec 检查：Markdig 核心、流式优化、可替换渲染器、主题继承、表格滑动窗口主题与表头/表内容布局、异步加载、解耦、TMP-only、2022.2+ 兼容。
