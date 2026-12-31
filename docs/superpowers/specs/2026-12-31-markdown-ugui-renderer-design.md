# MarkdownUGUI 流式渲染器架构设计

日期：2026-12-31  
项目：`D:\Projects\UnityProjects\MarkdownUGUIRender`（Unity 2022.3.62f3，URP，已包含 TextMeshPro 3.0.7 / UGUI 1.0.0）

## 1. 背景与意图

需要一个用于 Unity UGUI 的 Markdown 流式渲染库，典型场景是 LLM 对话：回答以网络分片的形式持续到达（可能 300+ TPS，也可能一次爆发一大段），界面要平滑、不卡顿地逐块显示，并且不能被半截的 Markdown 语法（未闭合的 `**`、代码围栏、链接等）破坏排版。同时库必须是“白盒”的：每种 Markdown 元素（段落、标题、引用、列表、代码块、表格、图片……）的解析结果 → 渲染组件都可替换、可扩展；颜色、字号、间距、表格表头/表内容、大表格滑动窗口等都由一个可继承的主题体系统一控制；图片等元素可以异步加载；整体高解耦，能让使用方按需只替换某一层。

参考对象：[AIDotNet/TKCode.Arc](https://github.com/AIDotNet/TKCode.Arc) 的 `TKCode.Arc.StreamMark` 与 `TKCode.Arc.StreamMark.*` 包（MIT）以及它移植的 vercel/streamdown `remend`（Apache-2.0）。从中学习并采用以下流式优化思想：

- 任意线程 `Push` 文本，入口先合并，后台单线程解析，解析期间新到的文本只标脏，跳过中间版本；
- 不可变文档快照 + 版本号，界面每帧最多取一次最新快照；
- 按稳定 key（源码起点）与内容指纹做块级 diff，复用已有视图，只更新变化的块；
- 未闭合 Markdown 尾部修复（remend 思想），避免半截语法闪烁；
- 纯算法节奏控制器 `StreamPacer`：把突发分片整理成平滑的显示节奏，按帧驱动、支持字素/词/短语边界、最大延迟与收尾排空；
- 渲染器注册 + 插件式扩展，主题集中管理。

**不照搬的部分：** TKCode.Arc.StreamMark 自己实现了一套增量 Block/Inline 解析器。本项目按要求以 **Markdig 作为唯一语法分析核心**，不重复造 Markdown 解析器；Markdig 全量解析很快，真正的开销在 UGUI 对象重建，因此把解析放到后台并做视图级复用即可，同时保证 100% 的 Markdig CommonMark/GFM 语义正确性。

## 2. 目标 / 非目标

### 目标

1. Markdig 作为语法分析核心（固定 0.41.3 的 `netstandard2.1` 程序集，兼容 Unity 2022.2+ 的 .NET Standard 2.1）。
2. 流式渲染：任意线程 `Push(string)` / `Complete()`，Unity `Update` 驱动节奏、后台解析、快照 diff、平滑显示、尾修复、可选跟随滚动与光标。
3. 每种块级与行内元素都是注册表里的可替换实现；新增元素类型只需实现模型映射 + 渲染器并注册，不改核心代码。
4. 主题：`MarkdownTheme`（ScriptableObject）+ 多个可序列化的元素主题组件；提供默认主题与默认实现；自定义元素主题可继承内置主题组件或 `MarkdownElementTheme`，并可注册进主题；支持运行时创建默认主题或基于主题资产。
5. 默认表格渲染组件：表头/表内容独立文字布局与配色主题；大表格自动放入**滑动窗口**（文档内的有界滚动视口，防止表格过大显示不下；阈值、窗口外观、边框/内边距、滚动条、吸顶表头、横向同步、行虚拟化等全部主题化/可配置）。
6. 异步加载：图片作为行内元素异步加载；提供异步视图生命周期与 `IMarkdownAssetLoader` 抽象，任何自定义块视图都可复用（例如图表、数学公式、代码高亮）。
7. 高解耦：`MarkdownUGUI.Core` 程序集不依赖 UnityEngine，可独立单测；Runtime 通过接口/注册表/上下文/服务协作，无全局单例依赖（默认主题、默认服务除外，且可覆盖）。
8. 支持 Unity 2022.2 及以上（代码限制在 C# 9 以内，不使用 Unity 2022.2 不存在的 API）。

### 非目标

- 不实现可视化 Markdown 编辑器、选区复制、LaTeX/Mermaid 渲染引擎本身（只提供扩展点与可选示例）。
- 不实现 Markdig 之外的语法分析器；不实现流式增量解析器（用后台全量解析 + 视图复用替代）。
- 不实现 UGUI 之外（UI Toolkit / TextMesh / NGUI）的适配，但 Core 与 Runtime 分层允许未来新增适配层。
- 首版不追求零 GC 的极致优化，但热路径（流式更新）避免明显分配与重复布局。

### 反目标（怎样算失败）

- 流式输出时每来一个字符就整篇重建 GameObject / LayoutGroup，导致掉帧；
- 扩展一种元素需要改库内部代码；
- 主题散落在各渲染器里、换肤需要改每个组件；
- 后台线程直接触碰 UnityEngine API。

## 3. 约束

- Unity 2022.3.62f3（目标 2022.2+），C# 9：**不使用** file-scoped namespace、collection expressions `[]`、`required`、非泛型 `TaskCompletionSource`；不使用需要额外 polyfill 的 `record`/`init`（保守起见用普通类与属性）。
- 文本渲染使用 **TextMeshPro（`Unity.TextMeshPro` 程序集）**，不使用旧版 `UnityEngine.UI.Text`。理由：TMP 富文本标签（`<link>`、`<mark>`、字距、行距、自动换行与 `GetPreferredValues` 度量）是行内富文本流水线的基础；项目已包含 TMP 3.0.7。TMP Essentials 需要在项目里导入（见 §10）。
- 布局使用**自研的垂直/嵌套手动布局**，不使用 `VerticalLayoutGroup` / `ContentSizeFitter` 驱动文档内容：避免每帧 Layout 重建和嵌套布局不确定性；滚动仍由标准 `ScrollRect` 提供。
- 输入事件依赖 EventSystem；链接点击通过 `IPointerClickHandler` + `TMP_TextUtilities.FindIntersectingLink`，不要求扩展包。
- Markdig 0.41.3 `lib/netstandard2.1/Markdig.dll` 放入 `Assets/MarkdownUGUI/Plugins/`，附第三方许可证声明。

## 4. 方案对比与选择

### 4.1 流式解析策略

| 方案 | 说明 | 取舍 |
|---|---|---|
| **A. 后台 Markdig 全量解析 + 快照 diff + 视图复用 + 尾修复 + 节奏器（采用）** | 工作线程单飞合并解析修复后的当前全文，产出不可变块快照；主线程按 key/指纹 diff，复用未变化块视图 | Markdig 语义完整、实现可靠；KB~几十 KB 文本解析 <1ms 且不占主线程；重建成本靠 diff 消除 |
| B. 在 Markdig 之上做“已稳定前缀冻结、只解析尾部” | 需要证明边界不受后续引用定义、列表/引用懒续行、setext、HTML 等影响 | 复杂度高、边界易错、收益仅限后台解析时间（本就不是瓶颈）；后续可作可选优化接入 |
| C. 主线程按帧解析 + 直接重建 | 无需线程与 diff | 大文档卡顿，无法满足流式目标 |

结论：选 A。Core 中把 `IMarkdownParser` 抽象出来，未来可替换为带前缀冻结的实现而不影响上层。

### 4.2 行内元素渲染方式

| 方案 | 说明 | 取舍 |
|---|---|---|
| **A. TMP 富文本 run 管线 + 行内流式图片（采用）** | 段落/标题/单元格的文本由 TMP 富文本管线渲染；图片保持为行内 `LinkInline` 节点，由 `MarkdownInlineFlow` 将行内内容拆分为文本段与图片段并统一布局；链接用 `<link>` 标签并在视图中维护点击映射表 | 排版（自动换行、行高、对齐）自然、对象少、性能好；图片与文本统一作为行内级别处理，支持 NewLine/InPlace 布局与异步图片视图 |
| B. 每个行内元素一个 GameObject，用布局组横排 | 可把任意控件嵌入行内 | 跨行内元素的文字换行极难做对，对象数量爆炸，性能差 |

结论：选 A。所有图片保持为行内 `LinkInline`，由 `MarkdownInlineFlow` 分段、`MarkdownImageView` 异步渲染；不再提升为独立 `ImageBlock`，`MarkdownImageTheme.inlineLayout` 控制换行或原地流式布局，`inlineMaxWidth` 限制图片宽度。

### 4.3 主题载体

| 方案 | 说明 | 取舍 |
|---|---|---|
| **A. ScriptableObject 主题 + 可序列化元素主题模块 + 代码默认值（采用）** | `MarkdownTheme : ScriptableObject` 持有内置主题组件字段；每个模块是 `[Serializable]` 的 `MarkdownElementTheme` 子类；`MarkdownTheme.CreateDefault()` 生成纯代码默认主题；自定义元素主题可继承内置模块，或自定义 `MarkdownTheme` 子类并在 `EnsureDefaults()` 中注册自己的模块；也支持运行时 `Set<T>()` | Inspector 可直接调；换肤、热改容易；扩展不需要改库 |
| B. 纯 POCO 主题 | 只写代码 | 不便于美术/策划在 Inspector 配主题 |
| C. 全部放 `[SerializeReference]` 列表 | 一个列表装所有模块 | Unity 默认 Inspector 对多态列表编辑不便，内置模块失去显式字段；自定义模块走继承 + 注册更稳 |

结论：选 A。内置模块用显式序列化字段保证开箱可调；自定义模块用继承 + `RegisterElement` / `Set<T>()` 扩展。

## 5. 总体架构

三层程序集，依赖方向严格向下：

```
MarkdownUGUI.Runtime  (UnityEngine / TMP / UGUI)
        │ 依赖
        ▼
MarkdownUGUI.Core     (纯 C#，仅依赖 System.* 与 Markdig)
        │ 依赖
        ▼
Markdig.dll (netstandard2.1)
```

- **Core**：不引用 UnityEngine，负责模型、解析、流式文档工作线程、尾修复、节奏控制器、快照 diff。可用 NUnit EditMode 测试。
- **Runtime**：主题、渲染器注册表、渲染上下文与服务接口、块/行内渲染器、布局、表格与滑动窗口、流式视图组件。所有渲染器只依赖 `MarkdownRenderContext` 及其服务接口，不互相硬引用。
- **Demo / Tests**：独立程序集，不属于库本体。

数据流：

```
Push(delta) / Complete()          [任意线程]
      │ 加锁写入 ingress 缓冲（入口合并）
      ▼
MarkdownView.Update()             [主线程]
      ├─ DrainIngress → StreamPacer.Push / 直接 Document.Append
      ├─ StreamPacer.Tick(now) → 得到本帧应显示的文本 → Document.Append
      └─ 文档已 Complete 且节奏排空 → Document.Complete()
      ▼
MarkdownStreamDocument            [后台单线程工作器，单飞 + 脏标记]
      ├─ 取全文（版本、代次、是否完成）
      ├─ StreamTailHealer.Complete(未完成时)   ← 尾修复
      ├─ MarkdigMarkdownParser.Parse          ← 不可变模型快照
      └─ Volatile.Write(Latest snapshot) + SnapshotReady（后台线程触发）
      ▼
MarkdownView.Update()             [主线程，每帧最多一次]
      └─ Latest.Version != applied → RecallSnapshotDiff → BlockViewCollection.Apply
            └─ 复用/新建/更新/回收块视图 → Measure → 手动布局 → FollowTail
```

## 6. Core 层设计（命名空间 `MarkdownUGUI.Core.*`）

### 6.1 模型（`Core.Model`）

所有节点不可变，字段只读；每个节点有：

- `SourceSpan Span`（`Start`、`Length`、`End`，1 起始行号/列号可选）；
- `long StableKey`：同一父节点内源码起点（有并列时附加序号），用于 diff 对齐；顶层块使用全局偏移；
- `int Fingerprint`：构造时计算的 32 位 FNV-1a 内容指纹（类型、关键属性、文本、子节点指纹），用于判断是否需要重新绑定视图；
- `string ElementKey`：用于按名字注册渲染器（内置如 `"paragraph"`、`"heading"`、`"table"`；自定义如 `"custom:callout"`）。

块级节点（`MarkdownBlock : MarkdownNode`）：

| 类 | 关键字段 |
|---|---|
| `ParagraphBlock` | `IReadOnlyList<MarkdownInline> Inlines` |
| `HeadingBlock` | `int Level`, `Inlines` |
| `QuoteBlock` | `IReadOnlyList<MarkdownBlock> Children` |
| `ListBlock` | `bool IsOrdered`, `int Start`, `bool IsTight`, `IReadOnlyList<ListItemBlock> Items` |
| `ListItemBlock` | `Children`, `bool IsTask`, `bool IsChecked` |
| `CodeBlock` | `string Language`, `string Info`, `string Code`, `bool IsFenced`, `bool IsOpen`（流式中围栏未闭合） |
| `TableBlock` | `IReadOnlyList<TableColumn> Columns`（`Alignment`：None/Left/Center/Right）、`IReadOnlyList<TableRow> Rows`（每行 `IsHeader`、`List<TableCell>`，单元格含 `Inlines`、`ColumnSpan`、`RowSpan`）、`int ColumnCount` |
| `ThematicBreakBlock` | — |
| `HtmlBlock` | `string RawHtml` |
| `LinkInline`（`IsImage == true`） | `string Url`, `string Title`, 子节点 Alt 文本（与文本统一作为行内节点） |
| `MathBlock` | `string Content`, `bool IsOpen` |
| `CustomBlock` | `string CustomKind`, `string RawSource`, `Children`, `object Payload`（自定义 Markdig 扩展的落点） |

行内节点（`MarkdownInline : MarkdownNode`）：
`TextInline(Text)`、`EmphasisInline(EmphasisKind：Italic/Bold/Strike，Children)`、`CodeInline(Code)`、`LinkInline(Url, Title, IsImage, IsAutoLink, Children)`、`LineBreakInline(Hard)`、`HtmlInline(Tag, IsClosing)`、`TaskCheckboxInline(IsChecked)`、`MathInline(Content)`、`CustomInline(CustomKind, RawSource)`。实体（`HtmlEntityInline`）在映射时转成文本。

`MarkdownDocumentSnapshot`：`Version`、`IsComplete`、`Source`（实际解析的文本，未完成时为修复后文本）、`OriginalSource`（用户提交的原始文本，用于复制/诊断）、`Blocks`、`FrozenCount`（与上一代共享引用的前缀块数）。`Empty` 为静态空快照。

### 6.2 Markdig 适配解析器（`Core.Parsing`）

接口：`IMarkdownParser`（`MarkdownDocumentSnapshot Parse(string source, string originalSource, long version, bool isComplete)`；`MarkdigMarkdownParser` 实例独占给一个后台文档使用，不是线程安全的）。

`MarkdownParserOptions`（可克隆/`with` 风格不可变构造）：

- 内置方言开关（默认 GFM 核心集）：`PipeTables = true`、`TaskLists = true`、`Strikethrough/EmphasisExtras = true`、`AutoLinks = true`、`Mathematics = true`；`UsePreciseSourceLocation()` 始终开启。
- `Action<MarkdownPipelineBuilder> ConfigurePipeline`：扩展点，plugin 可添加 Markdig 扩展（例如 CustomContainers、Footnotes、Abbreviations、自定义块解析器）；需要与之对应的 `IMarkdigNodeMapper` 把自定义 AST 节点映射为 `CustomBlock` / `CustomInline`。
- `IReadOnlyList<IMarkdigBlockMapper> BlockMappers` / `IMarkdigInlineMapper InlineMappers`：转换自定义 Markdig 节点。
- 图片不再提升为独立块；所有图片保留为行内 `LinkInline`，由运行时 `MarkdownInlineFlow` 统一分段渲染。
- 未知/未映射的块与行内不会崩：块降级为 `HtmlBlock` 风格原文文本（`CustomBlock`，`CustomKind = "unsupported"`），行内降级为文本。

映射规则：

- 使用 `Markdown.Parse(healedSource, pipeline)`；遍历 `MarkdownDocument` 顶层块（跳过 `LinkReferenceDefinitionGroup`）。
- 块：`HeadingBlock`、`ParagraphBlock`、`FencedCodeBlock`/`CodeBlock`、`HtmlBlock`、`ListBlock`/`ListItemBlock`、`QuoteBlock`、`ThematicBreakBlock`、`Table`（PipeTables）、`MathBlock`、`CustomContainer`（默认映射为 `CustomBlock(CustomKind: 容器名)`，配合示例插件渲染），其余走 mapper 或降级。
- 行内：`LiteralInline`、`EmphasisInline`（根据 `DelimiterChar`/`DelimiterCount` 映射 `EmphasisKind`）、`CodeInline`、`LineBreakInline`、`LinkInline`、`HtmlInline`、`AutolinkInline`、`HtmlEntityInline`、`TaskList`、`MathInline`、`ContainerInline` 递归。
- 列表项里的任务列表：Markdig 表现为首段中的 `TaskList` 行内节点 → 映射为 `TaskCheckboxInline` 并设置 `ListItemBlock.IsTask/IsChecked`。
- 表格：`Table.ColumnDefinitions` 对齐；单元格块内收集 `Inline`；表头行为 `TableRow.IsHeader = true`（首行）。
- 代码块 `IsOpen`：若原始源码中存在未闭合的围栏（`FencedCodeBlock` 的结束围栏信息或源码扫描尾部），标记 `IsOpen = true`；不受尾修复影响。
- 源码 span：优先用 Markdig `SourceSpan`（`UsePreciseSourceLocation`）；缺失时用行/列换算偏移。行内节点可用 span 缺失时给 `-1`。
- 快照优化：若传入上一代快照，可对连续相同 key+指纹+span 的顶层块复用上一代对象引用（`FrozenCount` 递增）。

### 6.3 流式文档与工作器（`Core.Streaming`）

`MarkdownStreamDocument` 与 StreamMark 的 `StreamingDocument` 同构：

- 状态：`_source`（StringBuilder）+ `_version` + `_sourceGeneration` + `_completeRequested`（源锁）；工作器状态机 `Idle / Running / RunningDirty`（门锁）。
- API：`Append(string/ReadOnlySpan<char>)`、`Complete()`、`Reset(string)`、`Load(string)`（清空+写入+完成一次锁内完成，避免中间未完成快照）、`LoadNow(string)`（调用线程同步解析已完成文档）、`Clear()`、`Latest`（`Volatile.Read`）、`Version`、`IsComplete`、`Length`、`GetText`、`WhenIdle()`（返回 `Task`）、`SnapshotReady`（后台线程事件，UI 层只置脏标志）。
- `Append` 在已完成后抛 `InvalidOperationException`（与 StreamMark 一致；`Reset` 后可继续）。
- 工作器：`Schedule()` 在空闲时 `Task.Run(Run)`，否则置 `RunningDirty` 合并；`Run` 循环取工作 → `Process` → 发布快照；异常吞并保留上一快照（通过可注入的 `Action<Exception> OnError` 上报）。
- `Process`：代次变化重置 parser；版本未变或已完成且无新文本返回 null；锁内取全文并记录 `_sentLength`；调用 parser（未完成时先做尾修复）。
- `LoadNow` 占用工作器同步处理，结束后如有新活再排队。
- 大文档替换为小文档时压缩 StringBuilder 容量（高水位阈值 64KB → 目标 4KB）。

`MarkdownNodeDiff.cs`：泛化的块列表 diff（供顶层与容器共用）：

- `DiffKind { Insert, Update, Remove }`、`DiffOp(Kind, Index, MarkdownBlock Block)`；`Index` 是应用到“正在变换的列表”时的位置，按序应用即可得到新列表。
- 算法：按 `StableKey` 双指针归并；相同 key 且（引用相同或指纹/类型/span 相同）跳过，不同则 `Update`；旧 key 小则 `Remove`，新 key 小则 `Insert`；尾部剩余分别 Remove/Insert。优先跳过共享前缀。

`MarkdownStreamController`（主线程门面，纯 Core，由 Unity `Update` 驱动）：

- 构造：`MarkdownStreamOptions { ParserOptions, HealingOptions, PacingOptions, bool Smooth = true }`。
- `Push(string)`（任意线程，写 ingress 缓冲，入口合并且超阈值压缩容量）、`Complete()`（任意线程，置完成标记）、`Flush()`（立即排空积压）、`Reset()`、`Tick(TimeSpan now)`（可重入测试，时间由调用方传入；返回本帧追加字符数、是否处于流式状态、是否全部完成）。
- `Tick` 流程：拉取 ingress → 未平滑则 `Document.Append`，否则 `Pacer.Push`；然后 `Pacer.Tick(now)` 放出文本 → `Document.Append`；若请求完成且 pacer 排空 → `Document.Complete()`。平滑模式下每帧最多放出一次。
- 平滑关闭时 `Tick` 直接将 ingress 追加给文档。

`StreamPacer`（`Core.Pacing`）：纯算法，移植自 StreamMark/自写等价实现，线程安全策略与 StreamMark 一致（非线程安全，由单线程调用）：

- `StreamPacerOptions`：`PacingPreset { Responsive(40ms), Balanced(120ms, 默认), Smooth(200ms) }`、`RevealUnit { Character(默认), Word, Phrase }`、`MaxLag = 400ms`、`MinDrain = 180ms`、`MaxDrain = 520ms`、`SkipCompletedBlocks = false`、`BypassThreshold = 4096`、`RevealHistory = 256`。
- 速率 = max(到达速率滑动平均，积压 / 目标落后时间)，保证任何字符等待不超过 `MaxLag`；积压超过阈值直接放出；流结束后在 MinDrain~MaxDrain 内排空；切分点保持在 UTF-16 代理对/CJK 字符边界及所选单位边界；使用字符环形缓冲（head/tail）避免每帧搬移；记录 reveal 历史（`(End, Time)`）供渐显/光标逻辑查询（`GetFadingTail(now)`）。
- 提供 `Arrived`、`Revealed`、`Backlog`、`IsFinished`、`IsDrained`、`ArrivalRate`、`GetFadingTail` 等只读状态。

### 6.4 流式尾部修复（`Core.Healing`）

`StreamTailHealer`：流式未完成时对当前全文做“补全/去掉未闭合语法”，使 Markdig 不把半截标记按普通文本渲染。设计为流水线：

- `StreamHealOptions`：各内置处理器开关（默认开启，除个别如行内数学默认关闭）、`IReadOnlyList<StreamHealHandler> CustomHandlers`。`StreamHealHandler(string Name, Func<string, string> Handle, int Priority = 100)`，按优先级升序执行（内置 0–100），每次 `Complete()` 缓存执行步骤。
- 内置处理器（参考 remend 行为，自己实现 C# 9 兼容版本）：
  1. 去掉尾部单个空格（保留硬换行双空格）；
  2. 未闭合 HTML 标签尾部清理；
  3. 未闭合链接/图片补全（`[text](url` → `[text](streammark:incomplete-link)` 风格占位；占位 URL 常量公开；可配置 `LinkMode.Protocol/TextOnly`）；
  4. 未闭合强调：`**`、`***`、`*`、`__`、`_`、`~~` 的补全（保守启发式，避免误伤算术符号）；
  5. 未闭合行内代码补反引号；
  6. 未闭合行内/块级数学（可选）；
  7. 未闭合围栏代码：Markdig 自身就能把未闭合围栏解析为代码块；healer 检测到尾部处于未闭合围栏内时**跳过行内修复**，避免污染代码内容。
- 返回结果只会在尾部追加闭合符或删去无法补全的尾部片段，因此前面所有节点的源码偏移保持稳定，不影响 diff key。
- 可单独测试（输入任意前缀，幂等性：对结果再次调用结果不变）。

## 7. Runtime 层设计（命名空间 `MarkdownUGUI.*`）

### 7.1 主题（`Runtime/Theme`）

```
MarkdownTheme : ScriptableObject                      [CreateAssetMenu]
  [SerializeField] MarkdownTextTheme        text
  [SerializeField] MarkdownHeadingTheme     heading
  [SerializeField] MarkdownInlineTheme      inline
  [SerializeField] MarkdownQuoteTheme       quote
  [SerializeField] MarkdownListTheme        list
  [SerializeField] MarkdownCodeBlockTheme   codeBlock
  [SerializeField] MarkdownTableTheme       table
  [SerializeField] MarkdownImageTheme       image
  [SerializeField] MarkdownRuleTheme        rule
  [SerializeField] MarkdownHtmlTheme        html
  [SerializeField] MarkdownStreamingTheme   streaming
  [SerializeField] MarkdownSpacingTheme     spacing
  [SerializeField] MarkdownDocumentTheme    document

  public static MarkdownTheme CreateDefault()          // 运行时创建并 EnsureDefaults
  public static MarkdownTheme Default { get; }         // 懒加载默认主题（可被 SetDefault 覆盖）
  public virtual void EnsureDefaults()                 // 补空字段 + 注册内置模块
  public T Get<T>() where T : MarkdownElementTheme     // 查已注册模块，缺失则创建默认实例并注册
  public void Set<T>(T module)                         // 替换/注册自定义模块
  protected void RegisterElement<T>(T module)          // 派生主题在 EnsureDefaults 中注册子类模块
  public event Action Changed; public void NotifyChanged()
```

- 所有主题组件继承 `[Serializable] public abstract class MarkdownElementTheme`，带 `public virtual void ResetToDefaults()`；内置组件在代码里定义默认值（颜色、字号、间距、字体等）。`OnEnable`/首次使用时调用 `EnsureDefaults()`。主题资产在 Inspector 修改后（编辑器 `OnValidate` 或运行时 `NotifyChanged`）视图可 `ApplyTheme()` 重新套用。
- **自定义组件主题的继承扩展**：用户可继承内置主题（如 `class CalloutTheme : MarkdownTextTheme`）或 `MarkdownElementTheme`；两种注册方式：
  1. 代码/运行时：`theme.Set(new CalloutTheme { ... })`，渲染器用 `context.Theme.Get<CalloutTheme>()` 取回；
  2. 自定义主题资产：`class MyMarkdownTheme : MarkdownTheme { [SerializeField] CalloutTheme callout; protected override void EnsureDefaults() { base.EnsureDefaults(); RegisterElement(callout); } }`。
- 字体：`TMP_FontAsset` 由各文本主题指定（`null` 时回退到 `TMP_Settings.defaultFontAsset`）。颜色均用 `Color`；长度用 Unity 单位（Canvas 像素与 Reference Pixels Per Unit 一致）。

内置模块字段概要（字段名在设计层面固定，实现可按需增补）：

| 模块 | 主要内容 |
|---|---|
| `MarkdownDocumentTheme` | 内容内边距（上/下/左/右）、默认最大宽度（0=不限）、块间距、背景色（可选）、跟随尾部平滑 |
| `MarkdownTextTheme` | `TMP_FontAsset font`、`float fontSize`、`Color color`、`FontStyles fontStyle`、`TextAlignmentOptions alignment`、`float lineSpacing`、`float paragraphSpacing`、`bool richText`、`bool enableWordWrapping`、`float characterSpacing`、`float wordSpacing` |
| `MarkdownHeadingTheme` | 6 个 `HeadingLevelStyle`（字号、颜色、`FontStyles`、上/下间距、对齐），默认 H1 2em、H2 1.6em……或绝对字号；可含 H1/H2 装饰线 |
| `MarkdownInlineTheme` | `MarkdownTextTheme strong`（加粗颜色/字体样式）、`em`、`strikethrough`（颜色、删除线样式）、`inlineCode`（字体、字号、文字色、背景色、是否用 `<mark>`）、`link`（普通/按下颜色、下划线、是否开启链接点击）、`taskCheckbox`（勾选框颜色/字符/尺寸）、`mathInline`（颜色/字体） |
| `MarkdownParagraphTheme` | 继承/包含文本样式；段后间距（可覆盖 `MarkdownSpacingTheme`） |
| `MarkdownQuoteTheme` | 左侧竖条颜色/宽度、背景色、左右内边距、文字色覆盖、嵌套缩进、圆角/无 |
| `MarkdownListTheme` | 每级缩进、无序符号（`•`/`◦`/`▪` 或字符串模板）、有序格式（`{0}.`）、符号颜色/字体/字号、项间距、任务勾选框样式 |
| `MarkdownCodeBlockTheme` | 背景色、边框色/宽、内边距、圆角（可选）、头部栏（背景、高度、语言文字样式、复制按钮颜色/文字/大小）、代码文字样式（字体、字号、行距、颜色）、最大行数/折叠、语法高亮配色（可选） |
| `MarkdownTableTheme` | 表头 `TableHeaderTheme`、表内容 `TableCellTheme`、边框色/宽、列宽模式（`TableWidthMode.Auto/Equal`）、最小/最大列宽、是否交替行色与交替色、是否遵循 Markdown 列对齐、单元格水平/垂直内边距、行间距、表头是否吸顶、大表格滑动窗口 `TableScrollWindowTheme`（阈值、最大高度、窗口外观、滚动条、虚拟化等，详见 §7.7） |
| `MarkdownImageTheme` | 最大宽度/高度、水平对齐、占位背景色/文字、加载中/失败文案、默认宽高比、圆角、标题文字样式 |
| `MarkdownRuleTheme` | 分割线颜色、粗细、上下间距 |
| `MarkdownHtmlTheme` | 原始 HTML 文本的字体/颜色/字号（默认作为文本显示，可替换渲染器） |
| `MarkdownStreamingTheme` | 光标颜色/宽高/闪烁周期/是否显示、渐显时长、新块淡入时长、是否默认跟随尾部 |
| `MarkdownSpacingTheme` | 段落间距、块间距、嵌套容器间距 |

### 7.2 渲染上下文、注册表与插件（`Runtime/Rendering`）

`MarkdownRenderContext`：一次视图实例的依赖容器，传给所有渲染器与视图：

- `MarkdownTheme Theme`；`MarkdownRendererRegistry Renderers`；`MarkdownView View`；
- 服务（均可替换）：
  - `IMarkdownAssetLoader Assets`（异步资源加载，默认 `UnityWebRequestAssetLoader`）；
  - `IMarkdownLinkHandler Links`（默认 http/https 用 `Application.OpenURL`，并触发 `MarkdownView.LinkClicked`）；
  - `IMarkdownClipboard Clipboard`（代码块复制）；
  - `IMarkdownSyntaxHighlighter Highlighter`（可选，默认 null=单色）；
  - `IMarkdownTextMeasurer TextMeasurer`（测量富文本所需宽高，内部复用隐藏 TMP 文本对象）；
  - `IMarkdownLogger Logger`（默认 `Debug.unityLogger` 包装）；
  - `MarkdownBlockViewPool ViewPool`；`MarkdownBlockViewFactory ViewFactory`；
- 解析侧扩展被 `MarkdownView` 的 `MarkdownParserOptions` 持有（插件可改）。

`MarkdownRendererRegistry`：

- 块渲染器：按节点类型注册 `IMarkdownBlockRenderer<TBlock>`（`CreateView` 返回 `MarkdownBlockView`），也支持按 `ElementKey` 注册（`RegisterKeyed("custom:callout", renderer)`）；解析顺序：`ElementKey` 精确注册 → 节点运行时类型的精确注册 → 基类逐级查找 → `FallbackRenderer`（默认纯文本块渲染器）。
- 行内渲染器：按行内节点类型注册 `IMarkdownInlineRenderer<TInline>`，同样支持基类查找与回退（默认回退为转义文本）。`Replace` 覆盖同类已注册项；`Register` 可带优先级，默认内置注册在 `DefaultRenderers.Register(registry)`。
- 围栏渲染器：`RegisterFence(language, factory, bool whileStreaming = false)`，代码块闭合后按语言替换视图（例如 `diff`/`mermaid` 插件），与 StreamMark 的 fence view 设计一致。
- 注册新渲染器后调用 `MarkdownView.Rebuild()` 使现有视图按新规则重建。

块视图契约（`MarkdownBlockView`，MonoBehaviour）：

```csharp
public abstract class MarkdownBlockView : MonoBehaviour {
    public MarkdownBlock Node { get; protected set; }
    public int Fingerprint { get; protected set; }
    public RectTransform Rect { get; }
    public string RendererId { get; protected set; }
    public bool IsStreamingTail { get; protected set; }

    // 由视图池/工厂调用；子类覆盖 OnBind 做内容更新，并在其中创建/更新子对象
    public void Bind(MarkdownBlock node, MarkdownRenderContext ctx, bool isStreamingTail);
    // 返回自身高度（width 为可用宽度）；子类据此完成内部排版
    public abstract float Measure(float width, MarkdownRenderContext ctx);
    protected virtual void OnBind(MarkdownBlock node, MarkdownRenderContext ctx, bool isStreamingTail) {}
    protected virtual void OnThemeChanged() {}
    protected virtual void OnRecycled() {}     // 回到池/销毁前：取消异步，清空引用
    protected virtual void OnActivateAsync(CancellationToken ct) {} // 异步加载入口
    protected void RequestRelayout();          // 异步完成/展开收起后请求 MarkdownView 重新布局
    protected void RunAsync<T>(Func<CancellationToken, Task<T>> load, Action<T> apply); // 版本/取消校验后回主线程套用
}
```

- `Bind` 内部管理异步 CTS（每次绑定/回收取消上一轮），并调用 `OnBind`，随后触发 `OnActivateAsync`（fire-and-forget，异常交 logger）；`Measure` 由文档布局调用。
- `IMarkdownBlockRenderer` / `IMarkdownBlockRenderer<TBlock>` 负责创建视图（通过 `ctx.ViewPool.Get<TView>(parent)` 或自定义工厂/预制体），注册在 `MarkdownRendererRegistry`。视图可在代码中构建层级（默认），自定义渲染器也可以实例化自带预制体。
- `MarkdownBlockViewPool` 按视图类型缓存停用的 GameObject（默认每种最多 16 个）；`Get(type, parent)` 取出并 SetParent，`Release(view)` 取消异步、停用、入池。回收后再次 `Bind` 前会重置状态。
- `BlockViewCollection`（复用的辅助类，既是根文档也是嵌套容器的子视图管理器）：持有 `RectTransform container`、当前 `List<MarkdownBlock>` 模型与 `List<MarkdownBlockView>` 视图；`Apply(nextBlocks, width, ctx, isStreamingTail)`：
  1. `MarkdownNodeDiff.Compute(prev, next)`；
  2. 依序应用操作：Insert → `ctx.ViewFactory.CreateView(newBlock, parent, renderer?)` 并 `Bind`；Update → 若旧视图渲染器与类型可复用则原位 `Bind` 更新，否则 `Release` 旧视图后新建；Remove → `Release`；
  3. 布局：逐块 `Measure(width - indent)`，按 `y` 从上到下摆放，返回总高度。宽度变化时重新 `Measure` 即可（模型未变不重新 Bind）。
- 容器视图（引用框、列表项、自定义容器）各自持有内部 `BlockViewCollection`，共享同一套 diff/复用/布局逻辑；这里的 diff 用同一 `MarkdownNodeDiff` 算法。

### 7.3 行内渲染管线（`Runtime/Rendering/Inline`）

`InlineRenderContext`：`Theme`、`MarkdownRenderContext`、`StringBuilder Output`、`Dictionary<string, IMarkdownLinkTarget> Links`、`RenderChildren(MarkdownInline container)` / `RenderChild(MarkdownInline)`、`RegisterLink(MarkdownInline link)`（生成唯一 id 并返回）、`EscapeText(string)`（用 `<noparse>` 包裹原文）。

默认行内渲染器：

- `TextInlineRenderer`：输出 `<noparse>原文</noparse>`，空白/换行保持原样。
- `EmphasisRenderer`：处理 `EmphasisInline`；按 `EmphasisKind` 叠加 `MarkdownInlineTheme` 的 strong/em/strike 样式（颜色、`<b>`/`<i>`/`<s>`、字号）；递归渲染子节点。
- `CodeInlineRenderer`：`<mark=#RRGGBB>` + 行内代码字体/颜色 + `<noparse>`；无背景则仅颜色/字体。
- `LinkRenderer`：`<link="id">子节点</link>` + 颜色/下划线；`RegisterLink` 记录 URL 与节点；图片型链接（`LinkInline.IsImage`）在混排中输出 alt 文本/占位（可替换）。自动链接同样处理。
- `LineBreakInlineRenderer`：软换行输出空格/换行，硬换行输出 `\n`（TMP 的富文本用 `\n` 或 `<br>`）。
- `TaskCheckboxInlineRenderer`：交由列表视图处理勾选框（渲染为占位或 Unicode 字符；默认列表视图不通过文本渲染勾选框，而是独立子对象）。
- `HtmlInlineRenderer`：按 `MarkdownHtmlTheme` 用 `<noparse>` 输出原始标签文本（默认不执行 HTML；可替换）。
- `MathInlineRenderer`：默认按文本/等宽显示原始 LaTeX；可替换为自定义。
- `FallbackInlineRenderer`：转义后的纯文本。

段落/标题/表格单元格/列表项共用 `MarkdownInlinePipeline.Render(inlines, context, out links)`，返回 TMP 富文本字符串和链接映射。挂载 TMP 的组件同时挂 `MarkdownLinkClickHandler`（`IPointerClickHandler`，用 `TMP_TextUtilities.FindIntersectingLink` 找到 link id，查询映射后调用 `ctx.Links.Handle(...)` / 触发视图事件）。

### 7.4 布局与滚动

- `MarkdownView`（MonoBehaviour）自身是文档根 `RectTransform`（通常作为 `ScrollRect` 的 content）。属性：`Theme`、`Renderers`、`Context`、`FollowTail`、`ContentPadding`、`StreamOptions`、`IsStreaming`、`ContentHeight`。方法：`Push`/`Complete`/`SetMarkdown`/`Flush`/`Clear`/`Reset`/`InstallPlugin`/`Rebuild`/`Relayout`；事件：`LinkClicked`、`SnapshotApplied`、`StreamCompleted`。
- `Update()`（主线程）：
  1. `_streamController.Tick(now)`；`now` 用 `Stopwatch` 单调时钟（`Time.realtimeSinceStartupAsDouble` 亦可，取其一封装 `StreamClock.Now`）。
  2. 读取 `Document.Latest`；若 `Version != _appliedVersion`，对该快照 `ApplySnapshot`：`Diff` → 根 `BlockViewCollection` 应用操作（最后一个块为流式尾块则 `isStreamingTail = !snapshot.IsComplete`）→ `RelayoutIfNeeded`。
  3. `FollowTail` 时把父级 `ScrollRect.verticalNormalizedPosition` 设为 0（或滚动到内容底部）；用户手动上滚时暂停跟随（检测滚动变化/可选）。
  4. 更新流式光标位置与闪烁。
- 尺寸变化：`OnRectTransformDimensionsChange` 或检测到宽度变化 → 重新测量与布局（不重建视图）。初始宽度为 0 时延迟到有效宽度。
- 背景/内边距：文档背景可选 `Image`；布局从 `padding` 开始；容器自身 `RectTransform` 锚点拉满上方，高度由 `BlockViewCollection` 计算后通过 `SetSizeWithCurrentAnchors` 设置，保证 `ScrollRect` 能滚动。
- 流式光标：`StreamingCaret`（Image + 闪烁）定位到最后一个块视图提供的尾部锚点（文本类视图实现 `IMarkdownTextTailProvider`，给出 TMP 最后一个可见字符的右下角局部坐标；无文本则放在块底部）。`IsStreaming` 状态由 controller 决定（推送中/积压未排空），`ShowCaret` 由主题控制。

### 7.5 内置块渲染器（默认注册表）

| 元素 | 视图 | 要点 |
|---|---|---|
| Paragraph | `ParagraphBlockView` | 单个 TMP（富文本）；`MarkdownParagraphTheme`；链接点击；空段处理；`Measure` 用 `GetPreferredValues` |
| Heading | `HeadingBlockView` | 单个 TMP；按 level 取 `HeadingLevelStyle`；支持行内富文本；上下间距 |
| Quote | `QuoteBlockView` | 背景 Image + 左侧竖条 Image + 内嵌 `BlockViewCollection`；支持嵌套引用 |
| List | `ListBlockView` | 每个 `ListItemBlock` 一行：符号列 TMP + 内容 `BlockViewCollection`；有序/无序/嵌套/紧凑与宽松；任务列表勾选框（Image + 勾选标记，主题配置字符/颜色，默认勾选框用主题配置的 Sprite，无则用文本字符） |
| CodeBlock | `CodeBlockView` | 背景 Image、可选头部（语言标签 + 复制按钮）、代码 TMP（`<noparse>`）；支持 `IMarkdownSyntaxHighlighter` 同步/异步着色（默认单色）；`IsOpen` 时头部操作禁用/淡显；等宽字体取主题；可按主题设置最大高度 + 内部滚动（默认不限制） |
| Table | `MarkdownTableView` | 见 §7.7 |
| 行内图片（`LinkInline.IsImage`） | `MarkdownImageView`（由 `MarkdownInlineFlow` 管理） | 异步加载（见 §7.8）；占位/加载中/失败状态；按 max-width / inlineMaxWidth 与图片宽高比布局；支持 NewLine/InPlace；请求重布局 |
| ThematicBreak | `ThematicBreakView` | Image 细线 + 上下间距 |
| HtmlBlock | `HtmlBlockView` | 默认纯文本显示原始 HTML（`<noparse>` + html 主题）；可被自定义渲染器替换 |
| MathBlock | `MathBlockView` | 默认等宽/文本显示原始公式 + 可选异步扩展点；示例插件可替换为真实渲染 |
| CustomBlock / Unsupported | `FallbackBlockView` | 显示原始文本；`CustomBlock` 可按 `ElementKey` 被插件替换（例如 callout） |

### 7.6 流式与快照应用细节

- `MarkdownView` 只使用 `Latest` 的不可变快照；`SnapshotReady` 事件仅设 `_hasPending = true`（`Volatile`），主线程 `Update` 统一拉取，保证每帧最多一次 UI 更新。
- 流未结束时，最后一个块视为 tail：新块插入/更新时复用视图（`Update` 而非先删后建），段落/代码块等视图内部更新 TMP 文本即可；代码块等闭合后一次性套用围栏渲染器（如按语言替换）。
- 分块渲染器发现 `block` 指纹未变（同一视图被重复绑定）时直接跳过内部重建，只处理主题变化。
- 删除块不销毁对象，进入 `ViewPool`；被取消的异步加载通过 CTS 取消，完成后若视图已绑定别的节点则丢弃结果。
- 主题变化：`MarkdownView` 调用 `Context.RefreshTheme()` → 所有存活块视图 `OnThemeChanged` + 重新 Measure/布局（表格及滑动窗口同步刷新）。

### 7.7 表格渲染与大表格滑动窗口（`Runtime/Rendering/Table`）

**“窗口”定义（按用户澄清）：** 大表格的“窗口”是**嵌入文档内部的滑动窗口（有界滚动视口）**，用于防止表格过大（行数多、列数多、整体过高或过宽）导致显示不下；不是弹窗/遮罩/可拖动悬浮层。表格仍在文档流中，占位高度受 `MaxHeight` 限制，超出部分通过垂直/水平滚动查看。

**表格视图组件划分：**

1. `MarkdownTableView : MarkdownBlockView`：决策者。绑定 `TableBlock` 后判断“直接内联”还是“滑动窗口”：
   - `!TableTheme.ScrollWindow.Enabled` 且不强制 → 直接内联；
   - 否则满足任一条件进入滑动窗口：`RowCount > RowThreshold`（默认 8）、`ColumnCount > ColumnThreshold`（默认 5）、预估整表高度 > `MaxInlineHeight`（默认取 `ScrollWindow.MaxHeight`）、`AlwaysUseScrollWindow = true`；
   - 视图在流式更新中可从小表格的“内联模式”切换为“滑动窗口模式”（同一视图重建内部结构，节点和视图对象复用）；
   - 两种模式共用 `TableViewCore` 的测量、列宽、行高与单元格构建逻辑。
2. `TableViewCore`（普通 C# 辅助类，不继承 MonoBehaviour）：可复用的表格布局/构建核心：
   - **测量**：用 `IMarkdownTextMeasurer` 对表头/单元格富文本按主题字号样式测量自然宽度（单行）与给定列宽下的换行高度；列宽计算：先取每列自然宽度并 clamp 到 `[MinColumnWidth, MaxColumnWidth]`；若总宽 < 可用宽，按 `TableWidthMode.Auto` 比例/余量分配或 `Equal` 均分（`ExpandToFillWidth` 控制是否撑满）；若总宽 > 可用宽，按比例压缩到至少 `MinColumnWidth`，仍超出则保持列宽并启用水平滚动；再测量换行行高；行高 = 该行各单元格换行高度最大值 + 上下 padding。支持 `ColumnSpan/RowSpan` 基础（首版至少正确处理 ColumnSpan 简单情况；复杂跨越可降级）。
   - **构建**：在给定父 `RectTransform` 中创建：行背景 Image（交替行色）、单元格 TMP（内联管线渲染富文本 + 链接点击组件）、表头行独立样式、网格线 Image（水平/垂直，颜色/宽度来自主题）、外边框。展示 `TableHeaderTheme` / `TableCellTheme` 的字体、字号、颜色、字体样式、水平对齐（`RespectMarkdownAlignment` 时按列 `:---:` 覆盖；否则用主题默认对齐）、垂直对齐、水平/垂直内边距、行距。
   - **内联模式**：无滚动视口，整表按内容高度撑开，宽度 = 可用宽度，返回总高度。
   - **滑动窗口模式**：`MarkdownTableView` 构建一个尺寸有界的窗口容器：
     - 窗口外观：背景 Image、边框、内边距（主题 `ScrollWindow` 字段）；宽度 = min(可用宽度, `MaxWidth` 若 >0)，高度 = min(表头高 + 正文内容高 + 水平滚动条高 + padding, `MaxHeight`)；整个窗口作为块参与文档垂直布局并返回窗口高度；
     - 表头固定在顶部（`StickyHeader` 默认 true），正文在 `ScrollRect` 中垂直滚动；水平方向表头与正文同步（二者放进同一个水平滚动内容，或表头跟随正文 `horizontalNormalizedPosition`）；
     - 滚动条：垂直滚动条 + 水平滚动条（按需显示，主题可配自动隐藏、宽度、滑块/轨道颜色）；鼠标滚轮与拖拽由正文 `ScrollRect` 处理，必要时加 `MarkdownScrollWheelForwarder` 让滚轮在表头/空白处也驱动垂直滚动；
     - 行虚拟化：正文内容高度 = Σ行高；按视口 + 缓冲行（`VirtualizationBufferRows`，默认 2）池化创建/复用行视图（行对象按需 `SetActive`、重新定位），滚动时只回收/创建可见行；表头不参与虚拟化；
     - 流式更新：新行追加只更新正文内容高度与可见行；表格从小变大的跨越阈值时切到滑动窗口模式。
3. 表格内链接：单元格 TMP 挂 `MarkdownLinkClickHandler`；虚拟化回收行时随行对象一同复用/清理。

**`TableTheme` 完整主题项（显式覆盖需求）：**

- 表头 `TableHeaderTheme`：背景色、文字颜色、字号、字体样式（默认加粗）、水平对齐、垂直对齐、水平/垂直内边距、行高、是否吸顶（滑动窗口）。
- 表内容 `TableCellTheme`：背景色、文字颜色、字号、字体样式、行距、水平对齐、垂直对齐、水平/垂直内边距、交替行背景色与开关、行分隔线。
- 表格外观：`borderColor`、`borderWidth`、`columnDividerWidth`、`rowDividerWidth`、`outerPadding`、`marginBefore/After`、`widthMode`（Auto/Equal）、`expandToFillWidth`、`minColumnWidth`、`maxColumnWidth`、`respectMarkdownAlignment`、空单元格占位、单元格最大行数（可选）。
- 大表格滑动窗口 `TableScrollWindowTheme`：`enabled`（默认 true）、`rowThreshold`（默认 8）、`columnThreshold`（默认 5）、`maxInlineHeight`（默认 0 表示取 `maxHeight`）、`alwaysUseScrollWindow`（默认 false）；`maxHeight`（默认 360）、`maxWidth`（0=不超过可用宽度）、窗口背景色、边框颜色/宽度、`padding`、`marginBefore/After`；`stickyHeader`（默认 true）、表头与正文分隔线；垂直滚动条（宽度、轨道色、滑块色、`autoHide`）、水平滚动条（高度、轨道色、滑块色、`autoHide`）、滚动条与内容间距；`virtualizationEnabled`（默认 true）、`virtualizationBufferRows`（默认 2）；`wheelScrollEnabled`（默认 true）；可选 `showSizeLabel` 与 `sizeLabelFormat`（如 `{rows} 行 × {cols} 列`，显示在窗口角落/底部，默认关闭）与其文字样式。所有字段有默认值；`ResetToDefaults()` 恢复。

### 7.8 异步加载（`Runtime/Services`）

- `IMarkdownAssetLoader`：
  - `Task<Sprite> LoadSpriteAsync(string url, CancellationToken ct)`；
  - `Task<Texture2D>` 等可按需扩展；默认 `UnityWebRequestAssetLoader` 支持 `http(s)://`、`file://`、`resource:`（`Resources.Load<Sprite>` 在主线程完成）；内部按 URL 缓存 in-flight/completed 任务，取消仅取消该调用方等待，不取消共享加载（或按引用计数）；带超时与错误包装。
  - 用户可整体替换（例如 Addressables、自定义 CDN、本地缓存、模拟延迟）。
- 异步视图生命周期（`MarkdownBlockView.RunAsync`）：
  1. `Bind` 时为该视图创建新的 CTS（取消上次）；`OnBind` 先显示占位；
  2. `OnActivateAsync(ct)` 中调用服务并 `await`；回调在 Unity 主线程执行（默认使用 Unity 的 SynchronizationContext；若 loader 在线程池完成，`RunAsync` 内部切回主线程：默认由 loader 保证或通过 `ctx.View` 的同步上下文调度，实现用 `TaskCompletionSource` + `MarkdownView` 每帧泵，避免依赖 SynchronizationContext 的平台差异）；
  3. 成功且 CTS 未取消、视图仍是同一节点指纹时应用结果（设置 Sprite/文本/高度）并 `RequestRelayout()`；失败显示主题化错误状态；取消/丢弃不报错。
  4. `OnRecycled`/新 `Bind` 取消旧 CTS。
- 默认真实用例：`MarkdownImageView` 异步加载行内图片 → 占位（按 `DefaultAspectRatio` 或缓存宽高比预留高度）→ 加载中（背景/文案）→ 成功显示（`Image` 按 maxWidth / inlineMaxWidth 与 Sprite 比例计算尺寸）或失败（显示错误文案）；段落、标题与表格单元格（含滑动窗口单元格）均可渲染行内图片。`CodeBlockView` 的高亮通过可选 `IMarkdownSyntaxHighlighter`（可异步返回着色文本）；数学/图表等自定义视图直接复用 `RunAsync` 与 `RequestRelayout`。

### 7.9 插件（`Runtime/Plugins`）

轻量插件接口，便于把语法扩展 + 渲染器 + 服务打包：

```csharp
public interface IMarkdownPlugin {
    string Name { get; }
    void Configure(MarkdownPluginBuilder builder);
}
public sealed class MarkdownPluginBuilder {
    public MarkdownRendererRegistry Renderers { get; }
    public MarkdownParserOptions ParserOptions { get; }      // 可添加 ConfigurePipeline / NodeMapper
    public MarkdownTheme Theme { get; }
    public MarkdownRenderContext Context { get; }            // 可替换服务
    public MarkdownPluginBuilder AddFenceRenderer(string language, Func<CodeBlock, MarkdownBlockView> ...);
    // + 便捷方法 RegisterBlock/RegisterInline/SetService/...
}
```

`MarkdownView.InstallPlugin(plugin)` → `plugin.Configure(builder)` → 若 parser 选项变化标记重新解析/重载；渲染器变化调用 `Rebuild()`。示例（放 Demo 或文档）：`CalloutPlugin`（Markdig CustomContainers `::: note` → `CustomBlock` + callout 渲染器 + `CalloutTheme` 继承 `MarkdownElementTheme`）；展示“新增一种元素不改库代码”。

## 8. 公开 API 使用示例

```csharp
// 1) 流式
var view = GetComponent<MarkdownView>();     // 可挂在 ScrollRect.content 上
view.Theme = myTheme;                        // ScriptableObject 主题，null 用默认
view.FollowTail = true;
view.Push("## Hello\n\n这是 **流式** 输出，包含一个表格：\n\n");
view.Push("| A | B |\n|---|---|\n| 1 | 2 |\n");
view.Complete();                             // 任意线程可调用 Push/Complete

// 2) 一次性设置
view.SetMarkdown("# 完整文档\n\n...");

// 3) 自定义主题组件
[Serializable] public class CalloutTheme : MarkdownElementTheme { public Color accentColor = ...; }
class MyTheme : MarkdownTheme {
    [SerializeField] CalloutTheme callout = new CalloutTheme();
    public override void EnsureDefaults() { base.EnsureDefaults(); RegisterElement(callout); }
}
// 或运行时：theme.Set(new CalloutTheme { accentColor = Color.cyan });

// 4) 替换某个元素的渲染器
view.Renderers.Replace<TableBlock>(new MyTableRenderer());
// 5) 新增元素（通过插件或直接注册）
view.Renderers.Register<CalloutBlock>(new CalloutRenderer());
view.Renderers.RegisterInline<MathInline>(new MyMathInlineRenderer());
```

## 9. 目录与程序集布局

```
Assets/
  MarkdownUGUI/
    Plugins/
      Markdig.dll                     (0.41.3 netstandard2.1)
      THIRD-PARTY-NOTICES.md          (Markdig BSD-2-Clause / remend Apache-2.0 等)
    Core/
      MarkdownUGUI.Core.asmdef        (noEngineReferences: true)
      Model/ ...
      Parsing/ ...
      Streaming/ ...
      Healing/ ...
      Pacing/ ...
    Runtime/
      MarkdownUGUI.Runtime.asmdef     (refs: MarkdownUGUI.Core, Unity.TextMeshPro, UnityEngine.UI)
      Theme/ ...
      Rendering/ ... (Registry, Context, Inline, Blocks, Table, Table/ScrollWindow)
      Services/ ...
      Plugins/ ...
      MarkdownView.cs
  MarkdownUGUI.Demo/
    MarkdownUGUI.Demo.asmdef
    Demo/MarkdownDemoBootstrap.cs, Demo/DemoAssetLoader.cs ...
    Scenes/MarkdownDemo.unity
  MarkdownUGUI.Tests/
    EditMode/ MarkdownUGUI.Tests.EditMode.asmdef + Core & Theme tests
    PlayMode/ MarkdownUGUI.Tests.PlayMode.asmdef + rendering/streaming integration tests
docs/superpowers/specs/2026-12-31-markdown-ugui-renderer-design.md
```

- 预编译的 `Markdig.dll` 放在 `Plugins` 下，Core asmdef 自动引用；Runtime 不直接引用 Markdig，只通过 Core 的选项 API 暴露扩展。
- `MarkdownUGUI.Core.asmdef` 设置 `noEngineReferences: true`，从编译层面禁止 Core 引用 Unity。

## 10. 测试与验证

- **Core EditMode 单测**：模型/解析（标题、段落、强调、代码块未闭合、表格对齐、任务列表、图片提升、链接、HTML 降级、自定义 mapper）；尾修复（各语法开关、围栏内外、幂等）；`StreamPacer`（速率/最大延迟/单位边界/排空/Bypass/记录历史）；`MarkdownStreamDocument`（后台合并、版本递增、完成、Reset、Load、LoadNow、WhenIdle、异常保留旧快照）；`MarkdownNodeDiff`（增删改、key 对齐、共享前缀）；`MarkdownStreamController`（Push/Tick/Complete/Flush 状态机）。
- **Unity EditMode/PlayMode 测试**：默认主题与自定义模块继承/注册；表格列宽/行高/滑动窗口阈值决策；视图 diff 应用后块数量/高度正确；流式 Push→Update→最终段落文本正确；异步图片占位→加载完成→重布局；大表格进入滑动窗口模式后窗口高度受限、滚动条存在、表头吸顶、行虚拟化按视口创建行、横向滚动表头同步、删除块后清理。PlayMode 测试用程序化创建 Canvas + ScrollRect + MarkdownView（无需场景资源）。
- **TMP Essentials**：库运行依赖 TMP Essentials 资源；实施时把 TMP 包内 `TMP Essential Resources.unitypackage` 导入项目（或文档明确说明导入步骤），并在默认主题字体为空时回退 `TMP_Settings.defaultFontAsset`。
- **Demo**：`MarkdownDemo` 场景用程序化 UI 创建 Canvas/ScrollRect/MarkdownView/EventSystem，展示流式输出（含代码块、引用、列表、任务列表、小表格、大表格滑动窗口、异步图片占位加载）与主题效果；用于人工验收与截图。
- **编译/测试环境**：项目当前在 Unity 编辑器中打开（存在 `Temp/UnityLockfile`）。实施时优先通过已打开编辑器/Unity CLI 验证编译与测试；若无法批处理运行，则至少通过日志检查编译错误并用独立 `dotnet` 工程验证 Core（把 Core 源文件以 netstandard2.1 目标 + Markdig 0.41.3 编译）与 NUnit 等价测试。最终报告实际执行的验证与结果，不夸大。

## 11. 实施顺序

1. 引入 Markdig 0.41.3 DLL + 第三方声明；创建 Core asmdef 与目录；实现模型、Markdig 解析器、Diff。
2. 实现尾修复、`StreamPacer`、`MarkdownStreamDocument`、`MarkdownStreamController`；编写 Core 单测并验证（dotnet 或 Unity）。
3. 创建 Runtime asmdef；实现主题基类、全部内置主题模块、默认主题、`MarkdownRenderContext`、注册表、服务接口与默认实现、视图池、`BlockViewCollection`、布局与 `MarkdownView` 流式骨架。
4. 实现行内管线与全部默认块渲染器（段落、标题、引用、列表、代码块、分割线、HTML、数学块、图片异步、占位 fallback）。
5. 实现表格核心（测量/列宽/行高/单元格/表头/分隔线）、大表格滑动窗口（有界视口、吸顶表头、横纵滚动条、行虚拟化）、完整表格主题。
6. 实现插件接口、示例插件（Callout）、演示场景与 Demo 引导脚本；导入 TMP Essentials。
7. 编写并运行 EditMode/PlayMode 测试，修复编译与运行时问题，输出 README（架构、快速开始、扩展指南、主题字段说明）。

## 12. 已做的决定（供审阅）

- 文本后端固定 TMP（项目已带 TMP 3.0.7）；不实现旧版 UGUI Text 后端。
- 流式优化采用“后台 Markdig 全量解析 + 不可变快照 + 块级 diff/视图复用 + 尾修复 + StreamPacer”，不做 Markdig 前缀增量解析。
- 行内用 TMP 富文本 run 管线；独占段落的图片提升为块级异步图片视图；混排图片默认为占位/alt 文本（可替换）。
- 主题为 ScriptableObject + 可序列化元素主题模块；自定义模块通过继承 `MarkdownElementTheme`/内置主题 + `RegisterElement`/`Set<T>` 扩展；提供代码默认主题。
- 表格采用自研手动布局 + 可选行虚拟化；大表格（超过行/列/高度阈值）在文档内自动切换为**滑动窗口**（有界滚动视口，带横纵滚动条与吸顶表头，防止表格过大显示不下），不是弹窗/遮罩/悬浮层；所有窗口与表头/表内容/滚动条样式在 `TableTheme` 中配置。
- 用户已确认：不使用旧版 UGUI `Text`，文本后端固定为 TextMeshPro。
- Markdig 版本固定 0.41.3 netstandard2.1；默认启用 GFM 核心扩展（PipeTables、TaskLists、EmphasisExtras/Strikethrough、AutoLinks、Mathematics），其他扩展通过 `ConfigurePipeline` + mapper 接入。
- 默认 `MarkdownTheme.Default` 懒加载运行时默认主题；主题资产由用户创建或编辑器菜单生成（可选）。
- 第三方归属：参考 TKCode.Arc.StreamMark（MIT）的流式架构思想；尾修复参考 vercel/streamdown remend（Apache-2.0）行为但自行实现 C# 9 兼容版本，并在 `THIRD-PARTY-NOTICES.md` 注明。
