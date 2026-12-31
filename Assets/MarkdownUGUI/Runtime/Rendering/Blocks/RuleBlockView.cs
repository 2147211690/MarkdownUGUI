using MarkdownUGUI.Core.Model;
using UnityEngine;
using UnityEngine.UI;

namespace MarkdownUGUI.Rendering
{
    public sealed class RuleBlockView : MarkdownBlockView
    {
        private Image _line;

        private void EnsureLine()
        {
            if (_line == null)
            {
                _line = MarkdownUi.CreateImage("Line", transform, Color.gray);
            }
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureLine();
            _line.color = context.Theme.Rule.color;
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            EnsureLine();
            var theme = context.Theme.Rule;
            var thickness = Mathf.Max(0.5f, theme.thickness);
            MarkdownUi.PlaceTopLeft(_line.rectTransform, 0f, theme.marginTop, width, thickness);
            return theme.marginTop + thickness + theme.marginBottom;
        }

        protected override void OnThemeChanged()
        {
            if (Node == null || Context == null)
            {
                return;
            }
            if (_line != null)
            {
                _line.color = Context.Theme.Rule.color;
            }
            RequestRelayout();
        }
    }
}
