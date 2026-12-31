# Changelog

## 1.2.1 (2027-01-01)

### Fixed

- Failed image requests are cached as a negative cache in `UnityWebRequestAssetLoader`;
  scrolling virtualized table rows or rebinding the same image no longer resends the failed request.
- `MarkdownImageView` only requests ancestor/document relayout when its measured height actually changes;
  same-size failure/loading transitions update visuals without causing layout jitter in table cells or below blocks.
- Failed image placeholders keep the same reserved size as the loading placeholder and can be clicked to retry.

### Added

- Manual retry: click a failed image placeholder or call `MarkdownImageView.Retry()`. Retry clears the failed cache
  entry via `IMarkdownAssetRetryController.ClearFailed(url)` and starts a fresh load.
- `MarkdownImageTheme.retryHint` (default `" (click to retry)"`), `UnityWebRequestAssetLoader.ClearFailed(url)`.

## 1.2.0 (2027-01-01)

### Added

- `MarkdownTextTheme.spriteAsset` (`TMP_SpriteAsset`) applied to all theme-driven TMP text (paragraphs, headings,
  lists, quotes, table cells, inline flows, code labels, placeholders, etc.).
- Bundled comprehensive free emoji sprite asset set: full Twemoji set (4009 sprites, CC-BY 4.0) packed into six
  2048x2048 TMP sprite atlases (`Resources/MarkdownSprites/Twemoji_0..5.asset`) chained through
  `fallbackSpriteAssets`. `MarkdownDefaultAssets.DefaultSpriteAsset` loads `Twemoji_0` as the theme default; setting
  `theme.Text.spriteAsset` to null falls back to the bundled set, and `ResetToDefaults()` restores it.

## 1.1.2 (2027-01-01)

### Added

- `InlineImageLayoutMode.Smart` (new default) adaptive image layout:
  - Images inside continuous visible text flow use inline rendering at their original position, respecting
    `inlineMaxWidth` and `inlineVerticalAlignment`.
  - Standalone image lines and table cells with available space fill the available width (ignoring
    `inlineMaxWidth`, still bounded by `maxWidth` / `maxHeight`).
- Whitespace-only text runs between images (for example soft line breaks between consecutive image lines) are no
  longer laid out as empty rows.

## 1.1.1 (2027-01-01)

### Added

- `InlineImageVerticalAlignment` (`Top` default, `Center`, `Bottom`) and
  `MarkdownImageTheme.inlineVerticalAlignment` to control the vertical position of inline images and text within
  an `InPlace` line. `Top` preserves the previous behavior; `Center`/`Bottom` align shorter items against the
  tallest item in the line.

## 1.1.0 (2027-01-01)

### Added

- Unified inline image rendering: every image stays an inline `LinkInline` node; paragraphs, headings, list items,
  quotes and table cells use `MarkdownInlineFlow` to split text runs and image runs in original order. Each image is
  loaded asynchronously by `MarkdownImageView` and participates in per-image measurement and relayout.
- `MarkdownImageTheme.inlineLayout` (`InlineImageLayoutMode.NewLine` default: break line and render image on its own
  row; `InPlace`: render at the original position flowing with text) and `MarkdownImageTheme.inlineMaxWidth` to cap
  inline image width/area.
- Table cell image rendering via `MarkdownTableTheme.image` (`enabled`, `preferredWidth`, `marginTop/marginBottom`),
  for both inline tables and row-virtualized scroll-window tables, including async row-height/column-width updates.
- `MarkdownInputField` demo input keeps newlines when pasting CRLF/CR clipboard text.

### Changed

- Removed the `ImageBlock` model, parser promotion (`PromoteStandaloneImage`) and `ImageBlockView`; images are now
  treated uniformly as inline-level content. Mixed text/image content no longer falls back to `[image: alt]`
  placeholders unless table image rendering is disabled.
- `ImageBlockView` replaced by inline `MarkdownImageView` based on shared `MarkdownImageMetrics` aspect cache and
  measurement logic.

## 1.0.1 (2027-01-01)

### Fixed

- Image loader now downloads bytes and decodes images itself, adding WebP support (Unity 2022.2/2022.3
  `DownloadHandlerTexture` / `ImageConversion.LoadImage` cannot decode WebP). Windows x64 uses bundled
  `Plugins/x86_64/libwebp.dll` (+ `libsharpyuv.dll`), Android uses `BitmapFactory`; PNG/JPEG still go through
  Unity's `Texture2D.LoadImage`.
- Reject unsupported/relative image URLs with a clear error instead of sending them to UnityWebRequest
  (which surfaced as `Curl error 3: URL rejected`).
- Plain `http://` image URLs fall back to `HttpClient` when UnityWebRequest is blocked by the project's
  insecure HTTP setting; the fetched bytes are decoded with the same WebP/PNG/JPEG path.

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
