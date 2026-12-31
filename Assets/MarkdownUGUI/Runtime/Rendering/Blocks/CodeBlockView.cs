using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MarkdownUGUI.Rendering
{
    public sealed class MarkdownClickable : MonoBehaviour, IPointerClickHandler
    {
        public System.Action OnClick;
        public bool Interactable = true;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!Interactable)
            {
                return;
            }
            var handler = OnClick;
            if (handler != null)
            {
                handler();
            }
        }
    }

    public sealed class CodeBlockView : MarkdownBlockView
    {
        private Image _background;
        private Image _borderTop;
        private Image _borderBottom;
        private Image _borderLeft;
        private Image _borderRight;
        private Image _header;
        private TextMeshProUGUI _languageText;
        private Image _copyButton;
        private TextMeshProUGUI _copyLabel;
        private MarkdownClickable _copyClickable;
        private TextMeshProUGUI _codeText;
        private float _copiedUntil;

        private void EnsureComponents()
        {
            if (_background != null)
            {
                return;
            }
            _background = MarkdownUi.CreateImage("Background", transform, Color.gray);
            _borderTop = MarkdownUi.CreateImage("BorderTop", transform, Color.gray);
            _borderBottom = MarkdownUi.CreateImage("BorderBottom", transform, Color.gray);
            _borderLeft = MarkdownUi.CreateImage("BorderLeft", transform, Color.gray);
            _borderRight = MarkdownUi.CreateImage("BorderRight", transform, Color.gray);

            _header = MarkdownUi.CreateImage("Header", transform, Color.gray);
            _languageText = MarkdownUi.CreateText("Language", _header.transform);
            _copyButton = MarkdownUi.CreateImage("CopyButton", _header.transform, Color.white);
            _copyButton.raycastTarget = true;
            _copyClickable = _copyButton.gameObject.AddComponent<MarkdownClickable>();
            _copyClickable.OnClick = OnCopyClicked;
            _copyLabel = MarkdownUi.CreateText("CopyLabel", _copyButton.transform);

            _codeText = MarkdownUi.CreateText("Code", transform);
        }

        private void ApplyThemeToContent(MarkdownRenderContext context)
        {
            var theme = context.Theme.CodeBlock;
            var baseStyle = context.Theme.Text;
            _background.color = theme.backgroundColor;
            _header.color = theme.headerBackgroundColor;

            var border = theme.borderColor;
            _borderTop.color = border;
            _borderBottom.color = border;
            _borderLeft.color = border;
            _borderRight.color = border;

            MarkdownUi.ApplyTextTheme(
                _languageText,
                baseStyle,
                context.Logger,
                colorOverride: theme.headerTextColor,
                fontSizeOverride: theme.headerFontSize,
                fontStyleOverride: FontStyles.Normal,
                alignmentOverride: TextAlignmentOptions.MidlineLeft,
                lineSpacingOverride: 0f,
                wrapOverride: false);

            MarkdownUi.ApplyTextTheme(
                _copyLabel,
                baseStyle,
                context.Logger,
                colorOverride: theme.copyButtonTextColor,
                fontSizeOverride: theme.copyButtonFontSize,
                fontStyleOverride: FontStyles.Normal,
                alignmentOverride: TextAlignmentOptions.Center,
                lineSpacingOverride: 0f,
                wrapOverride: false);

            MarkdownUi.ApplyTextTheme(
                _codeText,
                baseStyle,
                context.Logger,
                colorOverride: theme.codeTextColor,
                fontSizeOverride: theme.codeFontSize,
                fontStyleOverride: FontStyles.Normal,
                alignmentOverride: TextAlignmentOptions.TopLeft,
                lineSpacingOverride: theme.codeLineSpacing,
                wrapOverride: theme.wordWrap);
            _codeText.font = MarkdownUi.ResolveFont(theme.codeFont != null ? theme.codeFont : baseStyle.font, context.Logger);
            _codeText.spriteAsset = MarkdownUi.ResolveSpriteAsset(baseStyle.spriteAsset);
            _codeText.raycastTarget = false;

            var code = Node as CodeBlock;
            var isOpen = code != null && code.IsOpen;
            _copyButton.color = isOpen ? FadeAlpha(theme.copyButtonColor, 0.5f) : theme.copyButtonColor;
            _copyClickable.Interactable = !isOpen;
            if (_copiedUntil <= 0f || Time.unscaledTime >= _copiedUntil)
            {
                _copiedUntil = 0f;
                _copyLabel.text = theme.copyButtonText;
            }
        }

        private static Color FadeAlpha(Color color, float alpha)
        {
            color.a *= alpha;
            return color;
        }

        private void RenderCode(MarkdownRenderContext context)
        {
            var code = (CodeBlock)Node;
            _codeText.text = HighlightOrPlain(code, context);
            var language = code.Language ?? string.Empty;
            _languageText.text = language;
            var theme = context.Theme.CodeBlock;
            var showLanguage = !string.IsNullOrEmpty(language);
            var headerVisible = theme.showHeader && (showLanguage || theme.showCopyButton);
            _header.gameObject.SetActive(headerVisible);
            _languageText.gameObject.SetActive(showLanguage);
            _copyButton.gameObject.SetActive(theme.showCopyButton);
            _languageText.text = language;
        }

        private static string HighlightOrPlain(CodeBlock code, MarkdownRenderContext context)
        {
            var highlighter = context.Highlighter;
            if (highlighter != null && !string.IsNullOrEmpty(code.Language))
            {
                string highlighted = null;
                try
                {
                    highlighted = highlighter.Highlight(code.Code, code.Language, context);
                }
                catch (System.Exception ex)
                {
                    if (context.Logger != null)
                    {
                        context.Logger.LogError("Highlighter failed: " + ex);
                    }
                }
                if (!string.IsNullOrEmpty(highlighted))
                {
                    return highlighted;
                }
            }
            return MarkdownUi.Noparse(code.Code);
        }

        private void OnCopyClicked()
        {
            if (Context == null || !(Node is CodeBlock code))
            {
                return;
            }
            if (code.IsOpen)
            {
                return;
            }
            var clipboard = Context.Clipboard;
            if (clipboard != null)
            {
                clipboard.SetText(code.Code);
            }
            var theme = Context.Theme.CodeBlock;
            _copyLabel.text = theme.copiedButtonText;
            _copiedUntil = Time.unscaledTime + Mathf.Max(0.1f, theme.copiedFeedbackSeconds);
        }

        private void Update()
        {
            if (_copiedUntil > 0f && Time.unscaledTime >= _copiedUntil)
            {
                _copiedUntil = 0f;
                if (_copyLabel != null && Context != null && Node != null)
                {
                    _copyLabel.text = Context.Theme.CodeBlock.copyButtonText;
                }
            }
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureComponents();
            _copiedUntil = 0f;
            ApplyThemeToContent(context);
            RenderCode(context);
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            EnsureComponents();
            var theme = context.Theme.CodeBlock;
            var headerVisible = _header.gameObject.activeSelf;
            var headerHeight = headerVisible ? Mathf.Max(0f, theme.headerHeight) : 0f;
            var contentX = theme.paddingLeft;
            var contentWidth = Mathf.Max(0f, width - theme.paddingLeft - theme.paddingRight);

            var codeHeight = MarkdownUi.MeasurePreferredHeight(_codeText, _codeText.text, contentWidth);
            if (float.IsNaN(codeHeight) || codeHeight < 0f)
            {
                codeHeight = 0f;
            }
            var boxHeight = headerHeight + theme.paddingTop + codeHeight + theme.paddingBottom;

            MarkdownUi.PlaceTopLeft(_background.rectTransform, 0f, theme.marginTop, width, boxHeight);
            var borderWidth = Mathf.Max(0f, theme.borderWidth);
            var showBorder = borderWidth > 0f;
            _borderTop.gameObject.SetActive(showBorder);
            _borderBottom.gameObject.SetActive(showBorder);
            _borderLeft.gameObject.SetActive(showBorder);
            _borderRight.gameObject.SetActive(showBorder);
            if (showBorder)
            {
                MarkdownUi.PlaceTopLeft(_borderTop.rectTransform, 0f, theme.marginTop, width, borderWidth);
                MarkdownUi.PlaceTopLeft(_borderBottom.rectTransform, 0f, theme.marginTop + boxHeight - borderWidth, width, borderWidth);
                MarkdownUi.PlaceTopLeft(_borderLeft.rectTransform, 0f, theme.marginTop, borderWidth, boxHeight);
                MarkdownUi.PlaceTopLeft(_borderRight.rectTransform, Mathf.Max(0f, width - borderWidth), theme.marginTop, borderWidth, boxHeight);
            }

            MarkdownUi.PlaceTopLeft(_header.rectTransform, 0f, theme.marginTop, width, headerHeight);
            if (headerVisible)
            {
                var copyWidth = _copyButton.gameObject.activeSelf ? Mathf.Max(0f, theme.copyButtonWidth) : 0f;
                var langWidth = Mathf.Max(0f, width - theme.headerPaddingLeft - theme.headerPaddingRight - copyWidth - 4f);
                MarkdownUi.PlaceTopLeft(_languageText.rectTransform, theme.headerPaddingLeft, 0f, langWidth, headerHeight);
                if (_copyButton.gameObject.activeSelf)
                {
                    var copyHeight = Mathf.Max(0f, theme.copyButtonHeight);
                    var copyX = Mathf.Max(0f, width - theme.headerPaddingRight - copyWidth);
                    var copyY = Mathf.Max(0f, (headerHeight - copyHeight) * 0.5f);
                    MarkdownUi.PlaceTopLeft(_copyButton.rectTransform, copyX, copyY, copyWidth, copyHeight);
                    MarkdownUi.Stretch(_copyLabel.rectTransform);
                }
            }

            MarkdownUi.PlaceTopLeft(_codeText.rectTransform, contentX, theme.marginTop + headerHeight + theme.paddingTop, contentWidth, codeHeight);
            return theme.marginTop + boxHeight + theme.marginBottom;
        }

        protected override void OnThemeChanged()
        {
            if (Node == null || Context == null)
            {
                return;
            }
            ApplyThemeToContent(Context);
            RenderCode(Context);
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            _copiedUntil = 0f;
            if (_copyClickable != null)
            {
                _copyClickable.Interactable = false;
            }
            if (_codeText != null)
            {
                _codeText.text = string.Empty;
            }
            if (_languageText != null)
            {
                _languageText.text = string.Empty;
            }
        }
    }
}
