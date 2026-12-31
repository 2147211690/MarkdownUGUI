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
        private MarkdownInlineFlow _flow;
        private bool _useFlow;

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

        private void EnsureFlow()
        {
            if (_flow == null)
            {
                _flow = new MarkdownInlineFlow(Rect, "ParagraphFlow");
            }
            _flow.Root.gameObject.SetActive(true);
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureComponents();
            var paragraph = (ParagraphBlock)node;
            var segments = InlineFlowSegmenter.Split(paragraph.Inlines);
            var hasImages = false;
            for (var i = 0; i < segments.Count; i++)
            {
                if (segments[i].IsImage)
                {
                    hasImages = true;
                    break;
                }
            }
            if (hasImages)
            {
                _useFlow = true;
                _text.enabled = false;
                _text.text = string.Empty;
                _text.raycastTarget = false;
                _linkHandler.Clear();
                _links = null;
                EnsureFlow();
                InlineFlowSegmenter.Prepare(segments, context, paragraph);
                _flow.SetContent(segments, context, MarkdownInlineFlowStyle.FromTextTheme(context, context.Theme.Text));
            }
            else
            {
                _useFlow = false;
                if (_flow != null)
                {
                    _flow.Clear();
                    _flow.Root.gameObject.SetActive(false);
                }
                _text.enabled = true;
                ApplyStyle(context);
                RenderContent(paragraph, context);
            }
        }

        private void ApplyStyle(MarkdownRenderContext context)
        {
            MarkdownUi.ApplyTextTheme(_text, context.Theme.Text, context.Logger);
        }

        private void RenderContent(ParagraphBlock paragraph, MarkdownRenderContext context)
        {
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
            if (_useFlow)
            {
                var flowHeight = 0f;
                if (_flow != null)
                {
                    flowHeight = _flow.Measure(width, context);
                    if (float.IsNaN(flowHeight) || flowHeight < 0f)
                    {
                        flowHeight = 0f;
                    }
                    MarkdownUi.PlaceTopLeft(_flow.Root, 0f, 0f, width, flowHeight);
                }
                return flowHeight + context.Theme.Paragraph.spacingAfter;
            }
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
            if (Node == null || Context == null)
            {
                return;
            }
            if (_useFlow)
            {
                if (_text != null)
                {
                    _text.enabled = false;
                }
                if (_flow != null && Node is ParagraphBlock paragraph)
                {
                    var segments = InlineFlowSegmenter.Split(paragraph.Inlines);
                    InlineFlowSegmenter.Prepare(segments, Context, paragraph);
                    _flow.SetContent(segments, Context, MarkdownInlineFlowStyle.FromTextTheme(Context, Context.Theme.Text));
                }
                RequestRelayout();
                return;
            }
            if (_text == null)
            {
                return;
            }
            ApplyStyle(Context);
            RenderContent((ParagraphBlock)Node, Context);
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            _useFlow = false;
            if (_flow != null)
            {
                _flow.Clear();
                _flow.Root.gameObject.SetActive(false);
            }
            if (_linkHandler != null)
            {
                _linkHandler.Clear();
            }
            if (_text != null)
            {
                _text.enabled = true;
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
        private MarkdownInlineFlow _flow;
        private bool _useFlow;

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

        private void EnsureFlow()
        {
            if (_flow == null)
            {
                _flow = new MarkdownInlineFlow(Rect, "HeadingFlow");
            }
            _flow.Root.gameObject.SetActive(true);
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

        private void RenderContent(HeadingBlock heading, MarkdownRenderContext context)
        {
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

        private MarkdownInlineFlowStyle CreateFlowStyle(MarkdownRenderContext context)
        {
            var style = GetStyle();
            return MarkdownInlineFlowStyle.FromTextTheme(
                context,
                context.Theme.Text,
                colorOverride: style.color,
                fontSizeOverride: style.fontSize,
                fontStyleOverride: style.fontStyle,
                alignmentOverride: style.alignment,
                lineSpacingOverride: style.lineSpacing);
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureComponents();
            var heading = (HeadingBlock)node;
            var segments = InlineFlowSegmenter.Split(heading.Inlines);
            var hasImages = false;
            for (var i = 0; i < segments.Count; i++)
            {
                if (segments[i].IsImage)
                {
                    hasImages = true;
                    break;
                }
            }
            if (hasImages)
            {
                _useFlow = true;
                _text.enabled = false;
                _text.text = string.Empty;
                _text.raycastTarget = false;
                _linkHandler.Clear();
                _links = null;
                EnsureFlow();
                InlineFlowSegmenter.Prepare(segments, context, heading);
                _flow.SetContent(segments, context, CreateFlowStyle(context));
            }
            else
            {
                _useFlow = false;
                if (_flow != null)
                {
                    _flow.Clear();
                    _flow.Root.gameObject.SetActive(false);
                }
                _text.enabled = true;
                ApplyStyle(context);
                RenderContent(heading, context);
            }
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            var style = GetStyle();
            if (_useFlow)
            {
                var flowHeight = 0f;
                if (_flow != null)
                {
                    flowHeight = _flow.Measure(width, context);
                    if (float.IsNaN(flowHeight) || flowHeight < 0f)
                    {
                        flowHeight = 0f;
                    }
                    MarkdownUi.PlaceTopLeft(_flow.Root, 0f, 0f, width, flowHeight);
                }
                return style.marginTop + flowHeight + style.marginBottom;
            }
            if (_text == null)
            {
                return 0f;
            }
            var height = MarkdownUi.MeasurePreferredHeight(_text, _text.text, width);
            if (float.IsNaN(height) || height < 0f)
            {
                height = 0f;
            }
            return style.marginTop + height + style.marginBottom;
        }

        protected override void OnThemeChanged()
        {
            if (Node == null || Context == null)
            {
                return;
            }
            if (_useFlow)
            {
                if (_text != null)
                {
                    _text.enabled = false;
                }
                if (_flow != null && Node is HeadingBlock heading)
                {
                    var segments = InlineFlowSegmenter.Split(heading.Inlines);
                    InlineFlowSegmenter.Prepare(segments, Context, heading);
                    _flow.SetContent(segments, Context, CreateFlowStyle(Context));
                }
                RequestRelayout();
                return;
            }
            if (_text == null)
            {
                return;
            }
            ApplyStyle(Context);
            RenderContent((HeadingBlock)Node, Context);
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            _useFlow = false;
            if (_flow != null)
            {
                _flow.Clear();
                _flow.Root.gameObject.SetActive(false);
            }
            if (_linkHandler != null)
            {
                _linkHandler.Clear();
            }
            if (_text != null)
            {
                _text.enabled = true;
                _text.text = string.Empty;
                _text.raycastTarget = false;
            }
            _links = null;
        }

        private HeadingLevelStyle GetStyle()
        {
            var level = Node is HeadingBlock heading ? Mathf.Clamp(heading.Level, 1, 6) : 1;
            return Context.Theme.Heading.GetLevelStyle(level);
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
                spriteAsset = baseStyle.spriteAsset,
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
                spriteAsset = baseStyle.spriteAsset,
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
                spriteAsset = baseStyle.spriteAsset,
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
