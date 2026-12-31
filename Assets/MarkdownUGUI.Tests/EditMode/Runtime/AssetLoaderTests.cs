using System.Threading;
using MarkdownUGUI.Services;
using NUnit.Framework;

namespace MarkdownUGUI.Tests.Runtime
{
    public class AssetLoaderTests
    {
        [Test]
        public void FailedRequestIsCachedUntilClearedForRetry()
        {
            var loader = new UnityWebRequestAssetLoader();
            var url = "resource:__markdownugui_missing_sprite_for_test__";

            var first = loader.LoadSpriteAsync(url, CancellationToken.None);
            var second = loader.LoadSpriteAsync(url, CancellationToken.None);
            Assert.IsTrue(first.IsFaulted);
            Assert.AreSame(first, second, "failed requests must not automatically reload");

            Assert.IsTrue(loader.ClearFailed(url));
            var third = loader.LoadSpriteAsync(url, CancellationToken.None);
            Assert.AreNotSame(first, third, "clearing the failure must allow a fresh retry");
            Assert.IsTrue(third.IsFaulted);
            Assert.IsFalse(loader.ClearFailed("resource:__not_cached__"));
        }
    }
}
