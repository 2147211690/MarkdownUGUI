# Changelog

## 1.0.0 (2027-01-01)

### Added

- Markdig 0.41.3 based Core (`MarkdownUGUI.Core`, no UnityEngine dependency):
  - Immutable document model, snapshot diff, streaming document with background single-flight parse worker.
  - `StreamTailHealer` for incomplete streaming Markdown syntax and `StreamPacer` reveal pacing.
  - Top-level prefix model reuse for frozen blocks (disabled around unclosed fences, reference definitions and custom pipelines).
- Unity Runtime (`MarkdownUGUI.Runtime`, TextMeshPro / UGUI only):
  - `MarkdownView` with background snapshot application, diffed block views and manual layout.
  - View-level frozen-prefix layout cache (unchanged blocks skip `Measure` and `RectTransform` writes).
  - Replaceable block / inline / fence renderers, keyed renderers and fallback renderer.
  - `MarkdownTheme` ScriptableObject with inherit-able `MarkdownElementTheme` modules and runtime default theme.
  - Default renderers for heading, paragraph, quote, list/task list, code block (copy button/highlighter hook), table, image, rule, HTML, math, fallback and custom plugin blocks.
  - Table scroll window based on actual rendered size (`maxHeight`, horizontal width overflow), sticky header, virtualized rows, themed scrollbars, wheel forwarding and borders.
  - Async element loading via `IMarkdownAssetLoader` with cancellation/version guarding; default `UnityWebRequestAssetLoader` with plain HTTP fallback.
  - Plugin API (`IMarkdownPlugin` / `MarkdownPluginBuilder`).
- Demo, tests and packaging:
  - `MarkdownDemo` scene, `CalloutPlugin` sample, `Test.cs` runtime input/confirm streaming script.
  - EditMode and PlayMode test suites, local dotnet Core test harness.
  - `.unitypackage` export menu and batch-mode script, UPM Git URL package layout (`package.json`).
