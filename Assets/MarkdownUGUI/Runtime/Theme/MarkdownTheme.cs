using System;
using System.Collections.Generic;
using UnityEngine;

namespace MarkdownUGUI.Theme
{
    /// <summary>
    /// ScriptableObject theme containing serializable element theme modules.
    /// Custom element themes can inherit a built-in module or MarkdownElementTheme and be registered in a derived theme
    /// (override EnsureDefaults + RegisterElement) or at runtime via Set&lt;T&gt;().
    /// </summary>
    [CreateAssetMenu(fileName = "MarkdownTheme", menuName = "MarkdownUGUI/Markdown Theme")]
    public class MarkdownTheme : ScriptableObject
    {
        [SerializeField] private MarkdownDocumentTheme document = new MarkdownDocumentTheme();
        [SerializeField] private MarkdownTextTheme text = new MarkdownTextTheme();
        [SerializeField] private MarkdownHeadingTheme heading = new MarkdownHeadingTheme();
        [SerializeField] private MarkdownInlineTheme inline = new MarkdownInlineTheme();
        [SerializeField] private MarkdownParagraphTheme paragraph = new MarkdownParagraphTheme();
        [SerializeField] private MarkdownQuoteTheme quote = new MarkdownQuoteTheme();
        [SerializeField] private MarkdownListTheme list = new MarkdownListTheme();
        [SerializeField] private MarkdownCodeBlockTheme codeBlock = new MarkdownCodeBlockTheme();
        [SerializeField] private MarkdownTableTheme table = new MarkdownTableTheme();
        [SerializeField] private MarkdownImageTheme image = new MarkdownImageTheme();
        [SerializeField] private MarkdownRuleTheme rule = new MarkdownRuleTheme();
        [SerializeField] private MarkdownHtmlTheme html = new MarkdownHtmlTheme();
        [SerializeField] private MarkdownStreamingTheme streaming = new MarkdownStreamingTheme();
        [SerializeField] private MarkdownSpacingTheme spacing = new MarkdownSpacingTheme();

        [NonSerialized] private List<MarkdownElementTheme> _elements;
        [NonSerialized] private bool _builtInsRegistered;

        private static MarkdownTheme _default;

        public event Action Changed;

        public static MarkdownTheme Default
        {
            get
            {
                if (_default == null)
                {
                    _default = CreateDefault();
                }
                return _default;
            }
        }

        /// <summary>Replace the process-wide default theme. Pass null to restore the generated default.</summary>
        public static void SetDefault(MarkdownTheme theme)
        {
            _default = theme;
        }

        /// <summary>Create a runtime default theme instance with all built-in modules populated.</summary>
        public static MarkdownTheme CreateDefault()
        {
            var theme = CreateInstance<MarkdownTheme>();
            theme.name = "MarkdownTheme (Default)";
            theme.hideFlags = HideFlags.DontSave;
            theme.EnsureDefaults();
            return theme;
        }

        public MarkdownDocumentTheme DocumentTheme { get { EnsureDefaultsInternal(); return document; } }
        public MarkdownTextTheme Text { get { EnsureDefaultsInternal(); return text; } }
        public MarkdownHeadingTheme Heading { get { EnsureDefaultsInternal(); return heading; } }
        public MarkdownInlineTheme Inline { get { EnsureDefaultsInternal(); return inline; } }
        public MarkdownParagraphTheme Paragraph { get { EnsureDefaultsInternal(); return paragraph; } }
        public MarkdownQuoteTheme Quote { get { EnsureDefaultsInternal(); return quote; } }
        public MarkdownListTheme List { get { EnsureDefaultsInternal(); return list; } }
        public MarkdownCodeBlockTheme CodeBlock { get { EnsureDefaultsInternal(); return codeBlock; } }
        public MarkdownTableTheme Table { get { EnsureDefaultsInternal(); return table; } }
        public MarkdownImageTheme Image { get { EnsureDefaultsInternal(); return image; } }
        public MarkdownRuleTheme Rule { get { EnsureDefaultsInternal(); return rule; } }
        public MarkdownHtmlTheme Html { get { EnsureDefaultsInternal(); return html; } }
        public MarkdownStreamingTheme Streaming { get { EnsureDefaultsInternal(); return streaming; } }
        public MarkdownSpacingTheme Spacing { get { EnsureDefaultsInternal(); return spacing; } }

        protected virtual void OnEnable()
        {
            EnsureDefaults();
        }

        public virtual void EnsureDefaults()
        {
            EnsureDefaultsInternal();
        }

        private void EnsureDefaultsInternal()
        {
            if (_elements == null)
            {
                _elements = new List<MarkdownElementTheme>();
            }
            if (document == null) document = new MarkdownDocumentTheme();
            if (text == null) text = new MarkdownTextTheme();
            if (text.spriteAsset == null) text.spriteAsset = MarkdownDefaultAssets.DefaultSpriteAsset;
            if (heading == null) heading = new MarkdownHeadingTheme();
            if (inline == null) inline = new MarkdownInlineTheme();
            if (paragraph == null) paragraph = new MarkdownParagraphTheme();
            if (quote == null) quote = new MarkdownQuoteTheme();
            if (list == null) list = new MarkdownListTheme();
            if (codeBlock == null) codeBlock = new MarkdownCodeBlockTheme();
            if (table == null) table = new MarkdownTableTheme();
            if (table.image == null) table.image = new MarkdownTableImageTheme();
            if (image == null) image = new MarkdownImageTheme();
            if (rule == null) rule = new MarkdownRuleTheme();
            if (html == null) html = new MarkdownHtmlTheme();
            if (streaming == null) streaming = new MarkdownStreamingTheme();
            if (spacing == null) spacing = new MarkdownSpacingTheme();

            if (!_builtInsRegistered)
            {
                _builtInsRegistered = true;
                RegisterElementInternal(document);
                RegisterElementInternal(text);
                RegisterElementInternal(heading);
                RegisterElementInternal(inline);
                RegisterElementInternal(paragraph);
                RegisterElementInternal(quote);
                RegisterElementInternal(list);
                RegisterElementInternal(codeBlock);
                RegisterElementInternal(table);
                RegisterElementInternal(image);
                RegisterElementInternal(rule);
                RegisterElementInternal(html);
                RegisterElementInternal(streaming);
                RegisterElementInternal(spacing);
            }
        }

        /// <summary>Get a registered theme module assignable to T; creates and registers a default instance when missing.</summary>
        public T Get<T>() where T : MarkdownElementTheme, new()
        {
            EnsureDefaultsInternal();
            for (var i = 0; i < _elements.Count; i++)
            {
                if (_elements[i] is T typed)
                {
                    return typed;
                }
            }
            var created = new T();
            created.ResetToDefaults();
            _elements.Add(created);
            return created;
        }

        /// <summary>Replace/register a custom theme module for T (and its subclasses).</summary>
        public void Set<T>(T module) where T : MarkdownElementTheme
        {
            if (module == null)
            {
                return;
            }
            EnsureDefaultsInternal();
            RemoveElementsAssignableTo(typeof(T));
            _elements.Add(module);
        }

        /// <summary>Register a custom theme module; called from a derived theme's EnsureDefaults override.</summary>
        protected void RegisterElement<T>(T module) where T : MarkdownElementTheme
        {
            if (module == null)
            {
                return;
            }
            EnsureDefaultsInternal();
            RemoveElementsAssignableTo(typeof(T));
            _elements.Add(module);
        }

        public void NotifyChanged()
        {
            var handler = Changed;
            if (handler != null)
            {
                handler();
            }
        }

        private void RegisterElementInternal(MarkdownElementTheme module)
        {
            if (module == null)
            {
                return;
            }
            RemoveElementsAssignableTo(module.GetType());
            _elements.Add(module);
        }

        private void RemoveElementsAssignableTo(Type type)
        {
            for (var i = _elements.Count - 1; i >= 0; i--)
            {
                var element = _elements[i];
                if (element != null && type.IsAssignableFrom(element.GetType()))
                {
                    _elements.RemoveAt(i);
                }
            }
        }
    }
}
