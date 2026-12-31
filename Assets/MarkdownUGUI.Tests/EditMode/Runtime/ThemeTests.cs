using MarkdownUGUI.Theme;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace MarkdownUGUI.Tests.Runtime
{
    public class ThemeTests
    {
        [System.Serializable]
        private class CalloutTheme : MarkdownElementTheme
        {
            public Color accentColor = Color.cyan;
            public float padding = 8f;

            public override void ResetToDefaults()
            {
                accentColor = Color.cyan;
                padding = 8f;
            }
        }

        private class CustomMarkdownTheme : MarkdownTheme
        {
            [SerializeField] private CalloutTheme callout = new CalloutTheme();

            public CalloutTheme Callout
            {
                get { return callout; }
            }

            public override void EnsureDefaults()
            {
                base.EnsureDefaults();
                RegisterElement(callout);
            }
        }

        [Test]
        public void CreateDefaultPopulatesAllModules()
        {
            var theme = MarkdownTheme.CreateDefault();
            Assert.IsNotNull(theme.DocumentTheme);
            Assert.IsNotNull(theme.Text);
            Assert.IsNotNull(theme.Heading);
            Assert.IsNotNull(theme.Inline);
            Assert.IsNotNull(theme.Paragraph);
            Assert.IsNotNull(theme.Quote);
            Assert.IsNotNull(theme.List);
            Assert.IsNotNull(theme.CodeBlock);
            Assert.IsNotNull(theme.Table);
            Assert.IsNotNull(theme.Table.header);
            Assert.IsNotNull(theme.Table.body);
            Assert.IsNotNull(theme.Table.scrollWindow);
            Assert.IsNotNull(theme.Table.scrollWindow.verticalScrollbar);
            Assert.IsNotNull(theme.Image);
            Assert.IsNotNull(theme.Rule);
            Assert.IsNotNull(theme.Html);
            Assert.IsNotNull(theme.Streaming);
            Assert.IsNotNull(theme.Spacing);

            Assert.AreEqual(16f, theme.Text.fontSize);
            Assert.AreEqual(360f, theme.Table.scrollWindow.maxHeight);
            Assert.AreEqual(30f, theme.Heading.GetLevelStyle(1).fontSize);
        }

        [Test]
        public void GetReturnsBuiltInModulesAndSetOverrides()
        {
            var theme = MarkdownTheme.CreateDefault();
            Assert.IsNotNull(theme.Get<MarkdownTextTheme>());
            Assert.AreSame(theme.Text, theme.Get<MarkdownTextTheme>());

            var custom = new CalloutTheme { accentColor = Color.red, padding = 12f };
            theme.Set(custom);
            Assert.AreSame(custom, theme.Get<CalloutTheme>());
            Assert.AreEqual(Color.red, theme.Get<CalloutTheme>().accentColor);
        }

        [Test]
        public void GetMissingCustomModuleCreatesDefaultInstance()
        {
            var theme = MarkdownTheme.CreateDefault();
            var first = theme.Get<CalloutTheme>();
            Assert.IsNotNull(first);
            Assert.AreEqual(8f, first.padding);
            Assert.AreSame(first, theme.Get<CalloutTheme>());
        }

        [Test]
        public void DerivedThemeRegistersCustomModuleInEnsureDefaults()
        {
            var theme = ScriptableObject.CreateInstance<CustomMarkdownTheme>();
            theme.EnsureDefaults();
            var callout = theme.Get<CalloutTheme>();
            Assert.IsNotNull(callout);
            Assert.AreSame(theme.Callout, callout);
            Assert.AreEqual(Color.cyan, callout.accentColor);
            Assert.IsNotNull(theme.Text);
        }

        [Test]
        public void EnsureDefaultsIsIdempotentAndKeepsSet()
        {
            var theme = MarkdownTheme.CreateDefault();
            var custom = new CalloutTheme { padding = 42f };
            theme.Set(custom);
            theme.EnsureDefaults();
            theme.EnsureDefaults();
            Assert.AreSame(custom, theme.Get<CalloutTheme>());
            Assert.AreEqual(42f, custom.padding);
            Assert.AreSame(theme.Text, theme.Get<MarkdownTextTheme>());
        }

        [Test]
        public void ResetToDefaultsRestoresModuleValues()
        {
            var theme = MarkdownTheme.CreateDefault();
            var original = theme.Text.fontSize;
            theme.Text.fontSize = 99f;
            theme.Text.ResetToDefaults();
            Assert.AreEqual(original, theme.Text.fontSize);

            theme.Table.scrollWindow.maxHeight = 999f;
            theme.Table.ResetToDefaults();
            Assert.AreEqual(360f, theme.Table.scrollWindow.maxHeight);
        }

        [Test]
        public void TableThemeContainsRequiredLayoutFields()
        {
            var table = MarkdownTheme.CreateDefault().Table;
            Assert.IsNotNull(table.header);
            Assert.IsNotNull(table.body);
            Assert.IsTrue(table.header.verticalPadding >= 0f);
            Assert.IsTrue(table.body.verticalPadding >= 0f);
            var window = table.scrollWindow;
            Assert.IsTrue(window.enabled);
            Assert.IsTrue(window.stickyHeader);
            Assert.IsTrue(window.virtualizationEnabled);
            Assert.Greater(window.maxHeight, 0f);
            Assert.IsNotNull(table.image);
            Assert.IsTrue(table.image.enabled);
            Assert.Greater(table.image.preferredWidth, 0f);
        }

        [Test]
        public void TextThemeDefaultsToBundledTwemojiSpriteAsset()
        {
            var theme = MarkdownTheme.CreateDefault();
            Assert.IsNotNull(theme.Text.spriteAsset, "Text theme should default to bundled Twemoji sprite asset");
            Assert.AreSame(MarkdownDefaultAssets.DefaultSpriteAsset, theme.Text.spriteAsset);
            var totalSprites = 0;
            var chainLength = 0;
            var current = theme.Text.spriteAsset;
            while (current != null)
            {
                chainLength++;
                totalSprites += current.spriteCharacterTable.Count;
                current = current.fallbackSpriteAssets != null && current.fallbackSpriteAssets.Count > 0
                    ? current.fallbackSpriteAssets[0]
                    : null;
            }
            Assert.AreEqual(6, chainLength);
            Assert.AreEqual(4009, totalSprites);
            var smile = TMP_FontAssetUtilities.GetSpriteCharacterFromSpriteAsset(0x1F600u, theme.Text.spriteAsset, true);
            Assert.IsNotNull(smile);
            Assert.AreEqual("1f600", smile.name);

            theme.Text.spriteAsset = null;
            theme.Text.ResetToDefaults();
            Assert.IsNotNull(theme.Text.spriteAsset);
        }

        [Test]
        public void ImageThemeContainsInlineLayoutSettingsAndResetsThem()
        {
            var theme = MarkdownTheme.CreateDefault();
            Assert.AreEqual(InlineImageLayoutMode.Smart, theme.Image.inlineLayout);
            Assert.AreEqual(0f, theme.Image.inlineMaxWidth);
            Assert.AreEqual(InlineImageVerticalAlignment.Top, theme.Image.inlineVerticalAlignment);

            theme.Image.inlineLayout = InlineImageLayoutMode.InPlace;
            theme.Image.inlineMaxWidth = 120f;
            theme.Image.inlineVerticalAlignment = InlineImageVerticalAlignment.Bottom;
            theme.Image.ResetToDefaults();
            Assert.AreEqual(InlineImageLayoutMode.Smart, theme.Image.inlineLayout);
            Assert.AreEqual(0f, theme.Image.inlineMaxWidth);
            Assert.AreEqual(InlineImageVerticalAlignment.Top, theme.Image.inlineVerticalAlignment);

            theme.Table.image.preferredWidth = 999f;
            theme.Table.image.enabled = false;
            theme.Table.ResetToDefaults();
            Assert.IsTrue(theme.Table.image.enabled);
            Assert.Greater(theme.Table.image.preferredWidth, 0f);
        }
    }
}
