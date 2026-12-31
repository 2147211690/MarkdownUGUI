using System.Collections;
using System.IO;
using System.Reflection;
using MarkdownUGUI.Demo;
using MarkdownUGUI.Rendering;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace MarkdownUGUI.Tests.PlayMode
{
    public class DemoSmokeTests
    {
        private static void SetField(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null)
            {
                field.SetValue(target, value);
            }
        }

        [UnityTest]
        public IEnumerator DemoBootstrapStreamsFullDocument()
        {
            var go = new GameObject("DemoSmoke");
            var bootstrap = go.AddComponent<MarkdownDemoBootstrap>();
            SetField(bootstrap, "chunkDelaySeconds", 0.001f);
            SetField(bootstrap, "chunkCharacters", 60);

            yield return null;
            var view = Object.FindObjectOfType<MarkdownView>();
            Assert.IsNotNull(view, "demo MarkdownView was created");

            yield return new WaitForSecondsRealtime(0.7f);
            yield return new WaitUntil(() => !view.IsStreaming && view.AppliedBlocks.Count > 6);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return null;
            yield return null;

            Assert.IsFalse(view.IsStreaming);
            Assert.Greater(view.BlockViews.Count, 5);
            Assert.Greater(view.ContentHeight, 200f);

            var texts = new System.Text.StringBuilder();
            var allTexts = go.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (var i = 0; i < allTexts.Length; i++)
            {
                texts.Append(allTexts[i].text).Append('\n');
            }
            StringAssert.Contains("MarkdownUGUI Streaming Demo", texts.ToString());
            StringAssert.Contains("Large table", texts.ToString());
            StringAssert.Contains("Async image", texts.ToString());

            // Optional screenshot for manual inspection (works when the host has a graphics device).
            var screenshotPath = Path.Combine(Directory.GetCurrentDirectory(), "demo-screenshot.png");
            ScreenCapture.CaptureScreenshot(screenshotPath);
            yield return null;
            yield return null;
            if (File.Exists(screenshotPath))
            {
                Debug.Log("MarkdownUGUI demo screenshot: " + screenshotPath);
            }
        }
    }
}
