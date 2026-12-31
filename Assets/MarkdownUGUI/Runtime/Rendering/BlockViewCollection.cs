using System.Collections.Generic;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Core.Streaming;
using UnityEngine;

namespace MarkdownUGUI.Rendering
{
    /// <summary>
    /// Manages a vertical stack of block views inside a rect: diffs nodes, reuses views, measures and lays out.
    /// Used by the document root and by container views (quotes, list items, custom containers).
    /// </summary>
    public sealed class BlockViewCollection
    {
        private readonly RectTransform _container;
        private float _spacing;
        private readonly List<MarkdownBlock> _nodes = new List<MarkdownBlock>();
        private readonly List<MarkdownBlockView> _views = new List<MarkdownBlockView>();

        public BlockViewCollection(RectTransform container, float spacing = 0f)
        {
            _container = container;
            _spacing = spacing;
        }

        public RectTransform Container => _container;
        public float Spacing
        {
            get { return _spacing; }
            set { _spacing = value < 0f ? 0f : value; }
        }
        public int ViewCount => _views.Count;
        public IReadOnlyList<MarkdownBlockView> Views => _views;
        public IReadOnlyList<MarkdownBlock> Nodes => _nodes;
        public float LastHeight { get; private set; }

        public float Apply(IReadOnlyList<MarkdownBlock> blocks, float width, MarkdownRenderContext context, bool isStreamingTail)
        {
            blocks = blocks ?? System.Array.Empty<MarkdownBlock>();
            var ops = MarkdownNodeDiff.Compute(_nodes, blocks);
            for (var i = 0; i < ops.Count; i++)
            {
                var op = ops[i];
                switch (op.Kind)
                {
                    case DiffKind.Insert:
                    {
                        var view = CreateView(op.Block, context);
                        view.Bind(op.Block, context, false);
                        _nodes.Insert(op.Index, op.Block);
                        _views.Insert(op.Index, view);
                        break;
                    }
                    case DiffKind.Update:
                    {
                        var index = op.Index;
                        var oldView = _views[index];
                        var newRendererId = context.Registry.GetRendererId(op.Block);
                        if (oldView != null && oldView.RendererId == newRendererId && oldView.CanReuseFor(op.Block))
                        {
                            oldView.Bind(op.Block, context, oldView.IsStreamingTail);
                            _nodes[index] = op.Block;
                        }
                        else
                        {
                            ReleaseView(oldView, context);
                            var view = CreateView(op.Block, context);
                            view.Bind(op.Block, context, false);
                            _views[index] = view;
                            _nodes[index] = op.Block;
                        }
                        break;
                    }
                    case DiffKind.Remove:
                    {
                        var index = op.Index;
                        ReleaseView(_views[index], context);
                        _views.RemoveAt(index);
                        _nodes.RemoveAt(index);
                        break;
                    }
                }
            }

            var y = 0f;
            var count = _views.Count;
            for (var i = 0; i < count; i++)
            {
                var view = _views[i];
                if (view == null)
                {
                    continue;
                }
                view.SetStreamingTail(isStreamingTail && i == count - 1);
                var rect = view.Rect;
                if (rect.parent != _container)
                {
                    rect.SetParent(_container, false);
                }

                float height;
                if (view.NeedsMeasure(width))
                {
                    view.MeasureCount++;
                    height = view.Measure(width, context);
                    if (float.IsNaN(height) || height < 0f)
                    {
                        height = 0f;
                    }
                    view.CommitMeasure(width, height);
                }
                else
                {
                    height = view.CachedHeight;
                    if (float.IsNaN(height) || height < 0f)
                    {
                        height = 0f;
                    }
                }

                // Completed blocks keep their RectTransform untouched (no layout/canvas dirtying).
                var rectChanged = !view.HasLayoutRect
                    || !Mathf.Approximately(view.LayoutX, 0f)
                    || !Mathf.Approximately(view.LayoutY, y)
                    || !Mathf.Approximately(view.LayoutWidth, width)
                    || !Mathf.Approximately(view.LayoutHeight, height);
                if (rectChanged)
                {
                    MarkdownUi.PlaceTopLeft(rect, 0f, y, width, height);
                    view.LayoutX = 0f;
                    view.LayoutY = y;
                    view.LayoutWidth = width;
                    view.LayoutHeight = height;
                    view.HasLayoutRect = true;
                    view.LayoutWriteCount++;
                }

                y += height;
                if (i < count - 1)
                {
                    y += _spacing;
                }
            }
            LastHeight = y;
            return y;
        }

        public void Clear(MarkdownRenderContext context)
        {
            for (var i = 0; i < _views.Count; i++)
            {
                ReleaseView(_views[i], context);
            }
            _views.Clear();
            _nodes.Clear();
            LastHeight = 0f;
        }

        public void ApplyTheme(MarkdownRenderContext context)
        {
            for (var i = 0; i < _views.Count; i++)
            {
                if (_views[i] != null)
                {
                    _views[i].ApplyTheme(context);
                }
            }
        }

        public MarkdownBlockView FindView(MarkdownBlock node)
        {
            for (var i = 0; i < _nodes.Count && i < _views.Count; i++)
            {
                if (ReferenceEquals(_nodes[i], node) || (_nodes[i] != null && node != null && _nodes[i].StableKey == node.StableKey))
                {
                    return _views[i];
                }
            }
            return null;
        }

        private MarkdownBlockView CreateView(MarkdownBlock block, MarkdownRenderContext context)
        {
            return context.Registry.CreateBlockView(block, context, _container);
        }

        private static void ReleaseView(MarkdownBlockView view, MarkdownRenderContext context)
        {
            if (view == null)
            {
                return;
            }
            if (context != null && context.ViewPool != null)
            {
                context.ViewPool.Return(view);
            }
            else if (view != null)
            {
                if (Application.isPlaying)
                {
                    Object.Destroy(view.gameObject);
                }
                else
                {
                    Object.DestroyImmediate(view.gameObject);
                }
            }
        }
    }
}
