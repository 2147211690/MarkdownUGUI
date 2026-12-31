using TMPro;
using UnityEngine;

namespace MarkdownUGUI.Theme
{
    /// <summary>
    /// Built-in default assets bundled with the package. Twemoji_0 lives under Resources/MarkdownSprites and
    /// chains the remaining Twemoji atlases as fallback sprite assets.
    /// </summary>
    public static class MarkdownDefaultAssets
    {
        public const string TwemojiResourcePath = "MarkdownSprites/Twemoji_0";

        private static bool _loaded;
        private static TMP_SpriteAsset _defaultSpriteAsset;

        /// <summary>Default comprehensive free emoji sprite asset (Twemoji atlas chain), or null if Resources are missing.</summary>
        public static TMP_SpriteAsset DefaultSpriteAsset
        {
            get
            {
                if (!_loaded)
                {
                    _loaded = true;
                    _defaultSpriteAsset = Resources.Load<TMP_SpriteAsset>(TwemojiResourcePath);
                }
                return _defaultSpriteAsset;
            }
        }

        public static void ResetCache()
        {
            _loaded = false;
            _defaultSpriteAsset = null;
        }
    }
}
