using MarkdownUGUI.Core.Model;
using UnityEngine;
using UnityEngine.UI;

namespace MarkdownUGUI.Rendering
{
    public sealed class QuoteBlockView : MarkdownBlockView
    {
        private Image _background;
        private Image _bar;
        private RectTransform _contentRoot;
        private BlockViewCollection _collection;

        private void EnsureObjects()
        {
            if (_background != null)
            {
                return;
            }
            _background = MarkdownUi.CreateImage("Background", transform, Color.gray);
            _background.rectTransform.SetAsFirstSibling();
            _bar = MarkdownUi.CreateImage("Bar", transform, Color.gray);
            _contentRoot = MarkdownUi.CreateRect("Content", transform);
            _collection = new BlockViewCollection(_contentRoot, 0f);
        }

        private void ApplyThemeToContent(MarkdownRenderContext context)
        {
            var theme = context.Theme.Quote;
            _background.color = theme.backgroundColor;
            _bar.color = theme.barColor;
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureObjects();
            ApplyThemeToContent(context);
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            EnsureObjects();
            var theme = context.Theme.Quote;
            var quote = (QuoteBlock)Node;
            var left = theme.marginLeft;
            var contentX = left + theme.barWidth + theme.paddingLeft;
            var contentWidth = Mathf.Max(0f, width - contentX - theme.paddingRight);

            var childHeight = _collection.Apply(quote.Children, contentWidth, context, false);
            if (childHeight < 0f)
            {
                childHeight = 0f;
            }
            var boxHeight = theme.paddingTop + childHeight + theme.paddingBottom;
            MarkdownUi.PlaceTopLeft(_background.rectTransform, left, theme.marginTop, Mathf.Max(0f, width - left), boxHeight);
            MarkdownUi.PlaceTopLeft(_bar.rectTransform, left, theme.marginTop, Mathf.Max(0f, theme.barWidth), boxHeight);
            MarkdownUi.PlaceTopLeft(_contentRoot, contentX, theme.marginTop + theme.paddingTop, contentWidth, childHeight);
            return theme.marginTop + boxHeight + theme.marginBottom;
        }

        protected override void OnThemeChanged()
        {
            if (Node == null || Context == null)
            {
                return;
            }
            ApplyThemeToContent(Context);
            if (_collection != null)
            {
                _collection.ApplyTheme(Context);
            }
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            if (_collection != null)
            {
                _collection.Clear(Context);
            }
        }
    }
}
