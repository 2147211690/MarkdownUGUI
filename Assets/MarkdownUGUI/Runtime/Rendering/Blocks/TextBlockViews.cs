using System.Collections.Generic;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;

namespace MarkdownUGUI.Rendering
{
    public sealed class ParagraphBlockView : MarkdownBlockView
    {
        private TextMeshProUGUI _text;
        private MarkdownLinkClickHandler _linkHandler;
        private Dictionary<string, MarkdownLinkTarget> _links;

        private void EnsureComponents()
        {
            if (_text == null)
            {
                _text = gameObject.GetComponent<TextMeshProUGUI>();
                if (_text == null)
                {
                    _text = gameObject.AddComponent<TextMeshProUGUI>();
                }
                _text.rectTransform.anchorMin = new Vector2(0f, 1f);
                _text.rectTransform.anchorMax = new Vector2(0f, 1f);
                _text.rectTransform.pivot = new Vector2(0f, 1f);
            }
            if (_linkHandler == null)
            {
                _linkHandler = gameObject.GetComponent<MarkdownLinkClickHandler>();
                if (_linkHandler == null)
                {
                    _linkHandler = gameObject.AddComponent<MarkdownLinkClickHandler>();
                }
            }
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureComponents();
            ApplyStyle(context);
            RenderContent(node, context);
        }

        private void ApplyStyle(MarkdownRenderContext context)
        {
            MarkdownUi.ApplyTextTheme(_text, context.Theme.Text, context.Logger);
        }

        private void RenderContent(MarkdownBlock node, MarkdownRenderContext context)
        {
            var paragraph = (ParagraphBlock)node;
            var content = MarkdownInlinePipeline.Render(paragraph.Inlines, context, paragraph, out _links);
            _text.text = content;
            var hasLinks = _links != null && _links.Count > 0;
            _text.raycastTarget = hasLinks;
            if (hasLinks)
            {
                _linkHandler.Configure(_text, context, _links);
            }
            else
            {
                _linkHandler.Clear();
            }
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            if (_text == null)
            {
                return 0f;
            }
            var height = MarkdownUi.MeasurePreferredHeight(_text, _text.text, width);
            if (float.IsNaN(height) || height < 0f)
            {
                height = 0f;
            }
            return height + context.Theme.Paragraph.spacingAfter;
        }

        protected override void OnThemeChanged()
        {
            if (_text == null || Node == null || Context == null)
            {
                return;
            }
            ApplyStyle(Context);
            RenderContent(Node, Context);
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            if (_linkHandler != null)
            {
                _linkHandler.Clear();
            }
            if (_text != null)
            {
                _text.text = string.Empty;
                _text.raycastTarget = false;
            }
            _links = null;
        }
    }

    public sealed class HeadingBlockView : MarkdownBlockView
    {
        private TextMeshProUGUI _text;
        private MarkdownLinkClickHandler _linkHandler;
        private Dictionary<string, MarkdownLinkTarget> _links;

        private void EnsureComponents()
        {
            if (_text == null)
            {
                _text = gameObject.GetComponent<TextMeshProUGUI>();
                if (_text == null)
                {
                    _text = gameObject.AddComponent<TextMeshProUGUI>();
                }
                _text.rectTransform.anchorMin = new Vector2(0f, 1f);
                _text.rectTransform.anchorMax = new Vector2(0f, 1f);
                _text.rectTransform.pivot = new Vector2(0f, 1f);
            }
            if (_linkHandler == null)
            {
                _linkHandler = gameObject.GetComponent<MarkdownLinkClickHandler>();
                if (_linkHandler == null)
                {
                    _linkHandler = gameObject.AddComponent<MarkdownLinkClickHandler>();
                }
            }
        }

        private HeadingLevelStyle GetStyle()
        {
            var level = Node is HeadingBlock heading ? Mathf.Clamp(heading.Level, 1, 6) : 1;
            return Context.Theme.Heading.GetLevelStyle(level);
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureComponents();
            ApplyStyle(context);
            RenderContent(node, context);
        }

        private void ApplyStyle(MarkdownRenderContext context)
        {
            var style = GetStyle();
            MarkdownUi.ApplyTextTheme(
                _text,
                context.Theme.Text,
                context.Logger,
                colorOverride: style.color,
                fontSizeOverride: style.fontSize,
                fontStyleOverride: style.fontStyle,
                alignmentOverride: style.alignment,
                lineSpacingOverride: style.lineSpacing,
                wrapOverride: true);
        }

        private void RenderContent(MarkdownBlock node, MarkdownRenderContext context)
        {
            var heading = (HeadingBlock)node;
            var content = MarkdownInlinePipeline.Render(heading.Inlines, context, heading, out _links);
            _text.text = content;
            var hasLinks = _links != null && _links.Count > 0;
            _text.raycastTarget = hasLinks;
            if (hasLinks)
            {
                _linkHandler.Configure(_text, context, _links);
            }
            else
            {
                _linkHandler.Clear();
            }
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            if (_text == null)
            {
                return 0f;
            }
            var style = GetStyle();
            var height = MarkdownUi.MeasurePreferredHeight(_text, _text.text, width);
            if (float.IsNaN(height) || height < 0f)
            {
                height = 0f;
            }
            return style.marginTop + height + style.marginBottom;
        }

        protected override void OnThemeChanged()
        {
            if (_text == null || Node == null || Context == null)
            {
                return;
            }
            ApplyStyle(Context);
            RenderContent(Node, Context);
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            if (_linkHandler != null)
            {
                _linkHandler.Clear();
            }
            if (_text != null)
            {
                _text.text = string.Empty;
                _text.raycastTarget = false;
            }
            _links = null;
        }
    }

    public sealed class HtmlBlockView : MarkdownBlockView
    {
        private TextMeshProUGUI _text;

        private void EnsureText()
        {
            if (_text == null)
            {
                _text = gameObject.GetComponent<TextMeshProUGUI>();
                if (_text == null)
                {
                    _text = gameObject.AddComponent<TextMeshProUGUI>();
                }
            }
        }

        private void ApplyStyle(MarkdownRenderContext context)
        {
            var html = context.Theme.Html;
            var baseStyle = context.Theme.Text;
            var style = new MarkdownTextTheme
            {
                font = html.font != null ? html.font : baseStyle.font,
                fontSize = html.fontSize,
                color = html.color,
                fontStyle = FontStyles.Normal,
                alignment = baseStyle.alignment,
                lineSpacing = html.lineSpacing,
                paragraphSpacing = 0f,
                characterSpacing = 0f,
                wordSpacing = 0f,
                enableWordWrapping = true,
                richText = true,
            };
            MarkdownUi.ApplyTextTheme(_text, style, context.Logger);
            _text.text = MarkdownUi.Noparse(((HtmlBlock)Node).RawHtml);
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureText();
            ApplyStyle(context);
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            if (_text == null)
            {
                return 0f;
            }
            var height = MarkdownUi.MeasurePreferredHeight(_text, _text.text, width);
            return (float.IsNaN(height) || height < 0f ? 0f : height) + context.Theme.Paragraph.spacingAfter;
        }

        protected override void OnThemeChanged()
        {
            if (_text == null || Node == null || Context == null)
            {
                return;
            }
            ApplyStyle(Context);
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            if (_text != null)
            {
                _text.text = string.Empty;
            }
        }
    }

    public sealed class MathBlockView : MarkdownBlockView
    {
        private TextMeshProUGUI _text;

        private void EnsureText()
        {
            if (_text == null)
            {
                _text = gameObject.GetComponent<TextMeshProUGUI>();
                if (_text == null)
                {
                    _text = gameObject.AddComponent<TextMeshProUGUI>();
                }
            }
        }

        private void ApplyStyle(MarkdownRenderContext context)
        {
            var code = context.Theme.CodeBlock;
            var baseStyle = context.Theme.Text;
            var style = new MarkdownTextTheme
            {
                font = code.codeFont != null ? code.codeFont : baseStyle.font,
                fontSize = code.codeFontSize,
                color = code.codeTextColor,
                fontStyle = FontStyles.Normal,
                alignment = TextAlignmentOptions.TopLeft,
                lineSpacing = code.codeLineSpacing,
                paragraphSpacing = 0f,
                characterSpacing = 0f,
                wordSpacing = 0f,
                enableWordWrapping = true,
                richText = true,
            };
            MarkdownUi.ApplyTextTheme(_text, style, context.Logger);
            _text.text = MarkdownUi.Noparse(((MathBlock)Node).Content);
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureText();
            ApplyStyle(context);
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            if (_text == null)
            {
                return 0f;
            }
            var code = context.Theme.CodeBlock;
            var height = MarkdownUi.MeasurePreferredHeight(_text, _text.text, width);
            return code.marginTop + (float.IsNaN(height) || height < 0f ? 0f : height) + code.marginBottom;
        }

        protected override void OnThemeChanged()
        {
            if (_text == null || Node == null || Context == null)
            {
                return;
            }
            ApplyStyle(Context);
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            if (_text != null)
            {
                _text.text = string.Empty;
            }
        }
    }

    public sealed class FallbackBlockView : MarkdownBlockView
    {
        private TextMeshProUGUI _text;

        private void EnsureText()
        {
            if (_text == null)
            {
                _text = gameObject.GetComponent<TextMeshProUGUI>();
                if (_text == null)
                {
                    _text = gameObject.AddComponent<TextMeshProUGUI>();
                }
            }
        }

        private void ApplyStyle(MarkdownRenderContext context)
        {
            var html = context.Theme.Html;
            var baseStyle = context.Theme.Text;
            var style = new MarkdownTextTheme
            {
                font = html.font != null ? html.font : baseStyle.font,
                fontSize = html.fontSize,
                color = html.color,
                fontStyle = FontStyles.Normal,
                alignment = baseStyle.alignment,
                lineSpacing = html.lineSpacing,
                paragraphSpacing = 0f,
                characterSpacing = 0f,
                wordSpacing = 0f,
                enableWordWrapping = true,
                richText = true,
            };
            MarkdownUi.ApplyTextTheme(_text, style, context.Logger);
            string raw;
            if (Node is CustomBlock custom)
            {
                raw = custom.RawSource;
            }
            else
            {
                raw = "[" + Node.ElementKey + "]";
            }
            _text.text = MarkdownUi.Noparse(raw);
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureText();
            ApplyStyle(context);
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            if (_text == null)
            {
                return 0f;
            }
            var height = MarkdownUi.MeasurePreferredHeight(_text, _text.text, width);
            return (float.IsNaN(height) || height < 0f ? 0f : height) + context.Theme.Paragraph.spacingAfter;
        }

        protected override void OnThemeChanged()
        {
            if (_text == null || Node == null || Context == null)
            {
                return;
            }
            ApplyStyle(Context);
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            if (_text != null)
            {
                _text.text = string.Empty;
            }
        }
    }
}
