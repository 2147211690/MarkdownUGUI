using System.Collections;
using System.Text;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Plugins;
using MarkdownUGUI.Rendering;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MarkdownUGUI.Demo
{
    /// <summary>
    /// Builds the whole demo UI at runtime (Canvas, ScrollRect, MarkdownView) and streams a document.
    /// Attach to a single GameObject in an otherwise empty scene and press Play.
    /// </summary>
    public sealed class MarkdownDemoBootstrap : MonoBehaviour
    {
        [SerializeField] private float chunkDelaySeconds = 0.012f;
        [SerializeField] private int chunkCharacters = 6;

        private MarkdownView _view;
        private MarkdownTheme _theme;
        private Coroutine _streamRoutine;

        private void Start()
        {
            BuildUi();
            StartStream();
        }

        private void BuildUi()
        {
            if (FindObjectOfType<EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                eventSystem.transform.SetParent(transform, false);
            }

            var canvasGo = new GameObject("MarkdownDemoCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 800f);
            scaler.matchWidthOrHeight = 0.5f;

            var canvasRect = (RectTransform)canvasGo.transform;

            // Page background.
            var background = CreateRect("PageBackground", canvasRect);
            Stretch(background);
            var backgroundImage = background.gameObject.AddComponent<Image>();
            backgroundImage.color = new Color32(0xEE, 0xF1, 0xF5, 0xFF);
            backgroundImage.raycastTarget = false;

            // Title bar.
            var titleBar = CreateRect("TitleBar", canvasRect);
            titleBar.anchorMin = new Vector2(0f, 1f);
            titleBar.anchorMax = new Vector2(1f, 1f);
            titleBar.pivot = new Vector2(0.5f, 1f);
            titleBar.anchoredPosition = Vector2.zero;
            titleBar.sizeDelta = new Vector2(0f, 58f);
            var titleBg = titleBar.gameObject.AddComponent<Image>();
            titleBg.color = Color.white;
            titleBg.raycastTarget = false;

            var titleText = CreateText("Title", titleBar, "MarkdownUGUI  -  Streaming Markdown Demo");
            titleText.fontSize = 20f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = MarkdownPalette.Text;
            titleText.alignment = TextAlignmentOptions.MidlineLeft;
            var titleRect = titleText.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 0f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 0.5f);
            titleRect.offsetMin = new Vector2(24f, 0f);
            titleRect.offsetMax = new Vector2(-140f, 0f);

            var replayRect = CreateRect("ReplayButton", titleBar);
            replayRect.anchorMin = new Vector2(1f, 0.5f);
            replayRect.anchorMax = new Vector2(1f, 0.5f);
            replayRect.pivot = new Vector2(1f, 0.5f);
            replayRect.anchoredPosition = new Vector2(-18f, 0f);
            replayRect.sizeDelta = new Vector2(104f, 34f);
            var replayImage = replayRect.gameObject.AddComponent<Image>();
            replayImage.color = MarkdownPalette.Accent;
            var button = replayRect.gameObject.AddComponent<Button>();
            button.targetGraphic = replayImage;
            button.onClick.AddListener(OnReplayClicked);
            var replayLabel = CreateText("Label", replayRect, "Replay");
            replayLabel.fontSize = 15f;
            replayLabel.color = Color.white;
            replayLabel.alignment = TextAlignmentOptions.Center;
            Stretch(replayLabel.rectTransform);

            // Scroll view.
            var scrollRectTransform = CreateRect("DocumentScroll", canvasRect);
            scrollRectTransform.anchorMin = Vector2.zero;
            scrollRectTransform.anchorMax = Vector2.one;
            scrollRectTransform.pivot = new Vector2(0.5f, 0.5f);
            scrollRectTransform.offsetMin = new Vector2(24f, 24f);
            scrollRectTransform.offsetMax = new Vector2(-24f, -74f);
            var scrollBackground = scrollRectTransform.gameObject.AddComponent<Image>();
            scrollBackground.color = Color.white;
            scrollBackground.raycastTarget = true;
            var scrollRect = scrollRectTransform.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.inertia = true;
            scrollRect.scrollSensitivity = 30f;

            var viewport = CreateRect("Viewport", scrollRectTransform);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 600f);

            scrollRect.viewport = viewport;
            scrollRect.content = content;

            _view = content.gameObject.AddComponent<MarkdownView>();
            _theme = MarkdownTheme.CreateDefault();
            _theme.Text.fontSize = 16f;
            _theme.DocumentTheme.paddingLeft = 28f;
            _theme.DocumentTheme.paddingRight = 28f;
            _theme.DocumentTheme.paddingTop = 22f;
            _theme.DocumentTheme.paddingBottom = 32f;
            _theme.Table.scrollWindow.maxHeight = 320f;
            _view.Theme = _theme;
            _view.FollowTail = true;
            _view.InstallPlugin(new CalloutPlugin());
            _view.Context.Assets = new DemoDelayedSpriteLoader();
        }

        private void OnReplayClicked()
        {
            StartStream();
        }

        private void StartStream()
        {
            if (_view == null)
            {
                return;
            }
            if (_streamRoutine != null)
            {
                StopCoroutine(_streamRoutine);
                _streamRoutine = null;
            }
            _view.Clear();
            _streamRoutine = StartCoroutine(StreamRoutine());
        }

        private IEnumerator StreamRoutine()
        {
            yield return null;
            var markdown = BuildDemoMarkdown();
            var index = 0;
            var step = Mathf.Max(1, chunkCharacters);
            while (index < markdown.Length)
            {
                var length = Mathf.Min(step, markdown.Length - index);
                _view.Push(markdown.Substring(index, length));
                index += length;
                yield return new WaitForSecondsRealtime(Mathf.Max(0f, chunkDelaySeconds));
            }
            _view.Complete();
            _streamRoutine = null;
        }

        private static string BuildDemoMarkdown()
        {
            var sb = new StringBuilder(4096);
            sb.Append("# MarkdownUGUI Streaming Demo\n\n");
            sb.Append("This document is streamed in small chunks and rendered by **Markdig** + UGUI. ");
            sb.Append("It demonstrates **bold**, *italic*, ~~strikethrough~~, `inline code`, and a [clickable link](https://github.com/).\n\n");

            sb.Append(":::note\n");
            sb.Append("This callout is a **custom element** added by a plugin (`CalloutPlugin`): Markdig custom container syntax mapped to a keyed block renderer and a custom `CalloutTheme`.\n");
            sb.Append(":::\n\n");

            sb.Append("> Block quotes can contain **inline formatting** and multiple blocks.\n");
            sb.Append(">\n");
            sb.Append("> They are rendered by the replaceable `QuoteBlockRenderer`.\n\n");

            sb.Append("## Lists & tasks\n\n");
            sb.Append("- First bullet\n");
            sb.Append("- Second bullet\n");
            sb.Append("  - Nested bullet\n");
            sb.Append("- [x] Completed task\n");
            sb.Append("- [ ] Open task\n\n");

            sb.Append("## Code block\n\n");
            sb.Append("```csharp\n");
            sb.Append("public static string Greet(string name)\n");
            sb.Append("{\n");
            sb.Append("    return $\"Hello, {name}!\";\n");
            sb.Append("}\n");
            sb.Append("```\n\n");

            sb.Append("## Inline table\n\n");
            sb.Append("| Feature | Status | Score |\n");
            sb.Append("|:--------|:------:|------:|\n");
            sb.Append("| Streaming | Ready | 10 |\n");
            sb.Append("| Theme | Ready | 9 |\n");
            sb.Append("| Scroll window | Ready | 9 |\n\n");

            sb.Append("## Large table (scroll window)\n\n");
            sb.Append("This table has 14 rows and 6 columns, so it renders inside a bounded scroll window with a sticky header, scrollbars and row virtualization instead of stretching the document.\n\n");
            sb.Append("| # | Item | Category | Score | Trend | Notes |\n");
            sb.Append("|---:|:-----|:---------|------:|:-----:|:------|\n");
            string[] categories = { "Core", "Theme", "Table", "Streaming", "Async" };
            for (var i = 1; i <= 14; i++)
            {
                var category = categories[(i - 1) % categories.Length];
                var trend = i % 3 == 0 ? "Down" : "Up";
                sb.Append("| ").Append(i).Append(" | **Item ").Append(i).Append("** | ").Append(category)
                    .Append(" | ").Append(70 + (i * 7) % 30).Append(" | ").Append(trend)
                    .Append(" | Row ").Append(i).Append(" of a large virtualized table |\n");
            }
            sb.Append('\n');

            sb.Append("## Async image\n\n");
            sb.Append("The image below resolves asynchronously through `IMarkdownAssetLoader`; a placeholder is shown until it arrives.\n\n");
            sb.Append("![Async image loaded by DemoDelayedSpriteLoader](demo://gradient)\n\n");

            sb.Append("## Last paragraph\n\n");
            sb.Append("Streaming ends here. The caret disappears when the stream completes.\n");
            return sb.ToString();
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;
            return rect;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string text)
        {
            var rect = CreateRect(name, parent);
            var tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.font = MarkdownUi.ResolveFont(null, null);
            tmp.text = text;
            tmp.raycastTarget = false;
            tmp.richText = true;
            return tmp;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
