using System.Collections.Generic;
using MarkdownUGUI.Core.Model;
using UnityEngine;

namespace MarkdownUGUI.Rendering
{
    /// <summary>
    /// Renders multiple standalone images (for example consecutive ![alt](url) lines) as vertically stacked
    /// ImageBlock views, each participating in normal async loading and layout.
    /// </summary>
    public sealed class ImageGroupBlockView : MarkdownBlockView
    {
        private static readonly MarkdownBlock[] EmptyBlocks = new MarkdownBlock[0];
        private RectTransform _contentRoot;
        private BlockViewCollection _collection;

        private void EnsureObjects()
        {
            if (_collection != null)
            {
                return;
            }
            _contentRoot = MarkdownUi.CreateRect("ImageGroupContent", transform);
            _collection = new BlockViewCollection(_contentRoot, 0f);
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureObjects();
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            EnsureObjects();
            var group = Node as ImageGroupBlock;
            IReadOnlyList<MarkdownBlock> images = group != null ? (IReadOnlyList<MarkdownBlock>)group.Images : EmptyBlocks;
            var height = _collection.Apply(images, width, context, false);
            if (float.IsNaN(height) || height < 0f)
            {
                height = 0f;
            }
            MarkdownUi.PlaceTopLeft(_contentRoot, 0f, 0f, width, height);
            return height;
        }

        protected override void OnThemeChanged()
        {
            if (Node == null || Context == null)
            {
                return;
            }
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
