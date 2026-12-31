using System;
using System.Collections.Generic;
using MarkdownUGUI.Core.Model;
using UnityEngine;

namespace MarkdownUGUI.Rendering
{
    public interface IMarkdownBlockRenderer<TBlock> where TBlock : MarkdownBlock
    {
        string Id { get; }
        MarkdownBlockView CreateView(TBlock block, MarkdownRenderContext context, RectTransform parent);
    }

    public interface IMarkdownInlineRenderer<TInline> where TInline : MarkdownInline
    {
        string Id { get; }
        void Render(TInline inline, MarkdownInlineRenderContext context);
    }

    internal sealed class BlockRendererEntry
    {
        public string Id;
        public Type NodeType;
        public Func<MarkdownBlock, MarkdownRenderContext, RectTransform, MarkdownBlockView> Factory;
    }

    internal sealed class InlineRendererEntry
    {
        public string Id;
        public Type NodeType;
        public Action<MarkdownInline, MarkdownInlineRenderContext> Render;
    }

    internal sealed class FenceRendererEntry
    {
        public string Language;
        public bool WhileStreaming;
        public BlockRendererEntry Entry;
    }

    /// <summary>
    /// Registry of replaceable block / inline / fence renderers. Resolution order: fence (for code blocks),
    /// ElementKey registration, exact node type, base types, fallback.
    /// </summary>
    public sealed class MarkdownRendererRegistry
    {
        private readonly Dictionary<Type, BlockRendererEntry> _blockByType = new Dictionary<Type, BlockRendererEntry>();
        private readonly Dictionary<string, BlockRendererEntry> _blockByKey = new Dictionary<string, BlockRendererEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, FenceRendererEntry> _fences = new Dictionary<string, FenceRendererEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Type, InlineRendererEntry> _inlineByType = new Dictionary<Type, InlineRendererEntry>();
        private readonly Dictionary<string, InlineRendererEntry> _inlineByKey = new Dictionary<string, InlineRendererEntry>(StringComparer.OrdinalIgnoreCase);
        private BlockRendererEntry _fallbackBlock;
        private InlineRendererEntry _fallbackInline;

        /// <summary>Create a registry with all built-in block, inline and fence renderers registered.</summary>
        public static MarkdownRendererRegistry CreateDefault()
        {
            var registry = new MarkdownRendererRegistry();
            DefaultRenderers.Register(registry);
            return registry;
        }

        public void Register<TBlock>(IMarkdownBlockRenderer<TBlock> renderer) where TBlock : MarkdownBlock
        {
            if (renderer == null)
            {
                throw new ArgumentNullException("renderer");
            }
            _blockByType[typeof(TBlock)] = new BlockRendererEntry
            {
                Id = string.IsNullOrEmpty(renderer.Id) ? typeof(TBlock).Name : renderer.Id,
                NodeType = typeof(TBlock),
                Factory = (block, context, parent) => renderer.CreateView((TBlock)block, context, parent),
            };
        }

        public void Replace<TBlock>(IMarkdownBlockRenderer<TBlock> renderer) where TBlock : MarkdownBlock
        {
            Register(renderer);
        }

        public void RegisterLowLevelBlock(Type nodeType, string id, Func<MarkdownBlock, MarkdownRenderContext, RectTransform, MarkdownBlockView> factory)
        {
            if (nodeType == null || factory == null)
            {
                throw new ArgumentNullException(nodeType == null ? "nodeType" : "factory");
            }
            _blockByType[nodeType] = new BlockRendererEntry
            {
                Id = string.IsNullOrEmpty(id) ? nodeType.Name : id,
                NodeType = nodeType,
                Factory = factory,
            };
        }

        public void RegisterKeyed(string elementKey, string id, Func<MarkdownBlock, MarkdownRenderContext, RectTransform, MarkdownBlockView> factory)
        {
            if (string.IsNullOrEmpty(elementKey) || factory == null)
            {
                throw new ArgumentException("elementKey and factory are required");
            }
            _blockByKey[elementKey] = new BlockRendererEntry
            {
                Id = string.IsNullOrEmpty(id) ? elementKey : id,
                NodeType = null,
                Factory = factory,
            };
        }

        public void RegisterKeyed<TBlock>(string elementKey, IMarkdownBlockRenderer<TBlock> renderer) where TBlock : MarkdownBlock
        {
            if (renderer == null)
            {
                throw new ArgumentNullException("renderer");
            }
            RegisterKeyed(elementKey, string.IsNullOrEmpty(renderer.Id) ? elementKey : renderer.Id,
                (block, context, parent) => renderer.CreateView((TBlock)block, context, parent));
        }

        public void UnregisterKeyed(string elementKey)
        {
            if (!string.IsNullOrEmpty(elementKey))
            {
                _blockByKey.Remove(elementKey);
            }
        }

        public void SetFallbackBlock(string id, Func<MarkdownBlock, MarkdownRenderContext, RectTransform, MarkdownBlockView> factory)
        {
            _fallbackBlock = new BlockRendererEntry
            {
                Id = string.IsNullOrEmpty(id) ? "block:fallback" : id,
                Factory = factory,
            };
        }

        public void RegisterFence(string language, IMarkdownBlockRenderer<CodeBlock> renderer, bool whileStreaming = false)
        {
            if (renderer == null)
            {
                throw new ArgumentNullException("renderer");
            }
            RegisterFence(language, string.IsNullOrEmpty(renderer.Id) ? "fence:" + language : renderer.Id,
                (code, context, parent) => renderer.CreateView(code, context, parent), whileStreaming);
        }

        public void RegisterFence(string language, string id, Func<CodeBlock, MarkdownRenderContext, RectTransform, MarkdownBlockView> factory, bool whileStreaming = false)
        {
            if (string.IsNullOrEmpty(language) || factory == null)
            {
                throw new ArgumentException("language and factory are required");
            }
            _fences[language] = new FenceRendererEntry
            {
                Language = language,
                WhileStreaming = whileStreaming,
                Entry = new BlockRendererEntry
                {
                    Id = string.IsNullOrEmpty(id) ? "fence:" + language : id,
                    NodeType = typeof(CodeBlock),
                    Factory = (block, context, parent) => factory((CodeBlock)block, context, parent),
                },
            };
        }

        public void RegisterInline<TInline>(IMarkdownInlineRenderer<TInline> renderer) where TInline : MarkdownInline
        {
            if (renderer == null)
            {
                throw new ArgumentNullException("renderer");
            }
            _inlineByType[typeof(TInline)] = new InlineRendererEntry
            {
                Id = string.IsNullOrEmpty(renderer.Id) ? typeof(TInline).Name : renderer.Id,
                NodeType = typeof(TInline),
                Render = (inline, context) => renderer.Render((TInline)inline, context),
            };
        }

        public void ReplaceInline<TInline>(IMarkdownInlineRenderer<TInline> renderer) where TInline : MarkdownInline
        {
            RegisterInline(renderer);
        }

        public void RegisterInlineKeyed<TInline>(string elementKey, IMarkdownInlineRenderer<TInline> renderer) where TInline : MarkdownInline
        {
            if (string.IsNullOrEmpty(elementKey) || renderer == null)
            {
                throw new ArgumentException("elementKey and renderer are required");
            }
            _inlineByKey[elementKey] = new InlineRendererEntry
            {
                Id = string.IsNullOrEmpty(renderer.Id) ? elementKey : renderer.Id,
                NodeType = typeof(TInline),
                Render = (inline, context) => renderer.Render((TInline)inline, context),
            };
        }

        public void UnregisterInlineKeyed(string elementKey)
        {
            if (!string.IsNullOrEmpty(elementKey))
            {
                _inlineByKey.Remove(elementKey);
            }
        }

        public void SetFallbackInline(string id, Action<MarkdownInline, MarkdownInlineRenderContext> render)
        {
            _fallbackInline = new InlineRendererEntry
            {
                Id = string.IsNullOrEmpty(id) ? "inline:fallback" : id,
                Render = render ?? ((inline, context) => { }),
            };
        }

        internal BlockRendererEntry ResolveBlock(MarkdownBlock block)
        {
            if (block == null)
            {
                return _fallbackBlock;
            }

            if (block is CodeBlock code && !string.IsNullOrEmpty(code.Language)
                && _fences.TryGetValue(code.Language, out var fence)
                && (!code.IsOpen || fence.WhileStreaming))
            {
                return fence.Entry;
            }

            if (!string.IsNullOrEmpty(block.ElementKey) && _blockByKey.TryGetValue(block.ElementKey, out var keyed))
            {
                return keyed;
            }

            var type = block.GetType();
            while (type != null && type != typeof(object))
            {
                if (_blockByType.TryGetValue(type, out var entry))
                {
                    return entry;
                }
                type = type.BaseType;
            }
            return _fallbackBlock;
        }

        /// <summary>Resolve the renderer id for a block (used for view reuse checks).</summary>
        public string GetRendererId(MarkdownBlock block)
        {
            var entry = ResolveBlock(block);
            return entry != null ? entry.Id : string.Empty;
        }

        public MarkdownBlockView CreateBlockView(MarkdownBlock block, MarkdownRenderContext context, RectTransform parent)
        {
            var entry = ResolveBlock(block);
            if (entry == null || entry.Factory == null)
            {
                throw new InvalidOperationException("No block renderer registered and no fallback renderer is set.");
            }

            var poolKey = entry.Id + "|" + (block != null ? block.GetType().FullName : "null");
            MarkdownBlockView view = context.ViewPool != null ? context.ViewPool.Rent(poolKey, parent) : null;
            if (view == null)
            {
                view = entry.Factory(block, context, parent);
            }
            if (view == null)
            {
                throw new InvalidOperationException("Renderer '" + entry.Id + "' returned a null view.");
            }
            view.RendererId = entry.Id;
            view.PoolKey = poolKey;
            return view;
        }

        internal InlineRendererEntry ResolveInline(MarkdownInline inline)
        {
            if (inline == null)
            {
                return _fallbackInline;
            }
            if (!string.IsNullOrEmpty(inline.ElementKey) && _inlineByKey.TryGetValue(inline.ElementKey, out var keyed))
            {
                return keyed;
            }
            var type = inline.GetType();
            while (type != null && type != typeof(object))
            {
                if (_inlineByType.TryGetValue(type, out var entry))
                {
                    return entry;
                }
                type = type.BaseType;
            }
            return _fallbackInline;
        }

        public void RenderInline(MarkdownInline inline, MarkdownInlineRenderContext context)
        {
            var entry = ResolveInline(inline);
            if (entry != null && entry.Render != null)
            {
                entry.Render(inline, context);
            }
        }
    }
}
