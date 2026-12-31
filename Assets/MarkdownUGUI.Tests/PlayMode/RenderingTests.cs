using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Rendering;
using MarkdownUGUI.Services;
using MarkdownUGUI.Theme;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MarkdownUGUI.Tests.PlayMode
{
    public class RenderingTests
    {
        private sealed class MockClipboard : IMarkdownClipboard
        {
            public string Text;
            public void SetText(string text) { Text = text; }
            public string GetText() { return Text; }
        }

        private sealed class MockLoader : IMarkdownAssetLoader, IMarkdownAssetRetryController
        {
            public readonly Dictionary<string, TaskCompletionSource<Sprite>> Pending = new Dictionary<string, TaskCompletionSource<Sprite>>();
            public readonly Dictionary<string, int> NewRequestCounts = new Dictionary<string, int>();

            public Task<Sprite> LoadSpriteAsync(string url, CancellationToken cancellationToken)
            {
                if (!Pending.TryGetValue(url, out var tcs))
                {
                    tcs = new TaskCompletionSource<Sprite>();
                    Pending[url] = tcs;
                    NewRequestCounts[url] = GetRequestCount(url) + 1;
                }
                return tcs.Task;
            }

            public int GetRequestCount(string url)
            {
                return NewRequestCounts.TryGetValue(url, out var count) ? count : 0;
            }

            public bool ClearFailed(string url)
            {
                if (Pending.TryGetValue(url, out var tcs) && (tcs.Task.IsFaulted || tcs.Task.IsCanceled))
                {
                    Pending.Remove(url);
                    return true;
                }
                return false;
            }

            public void Complete(string url, Sprite sprite)
            {
                Pending[url].TrySetResult(sprite);
            }

            public void Fail(string url, Exception error)
            {
                Pending[url].TrySetException(error);
            }
        }

        private static MarkdownView CreateView(MarkdownTheme theme = null)
        {
            var canvasGo = new GameObject("TestCanvas", typeof(Canvas));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var canvasRect = (RectTransform)canvasGo.transform;
            canvasRect.sizeDelta = new Vector2(1000f, 800f);
            canvasRect.localScale = Vector3.one;

            var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            var scrollRectTransform = (RectTransform)scrollGo.transform;
            scrollRectTransform.SetParent(canvasRect, false);
            scrollRectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            scrollRectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            scrollRectTransform.pivot = new Vector2(0.5f, 0.5f);
            scrollRectTransform.sizeDelta = new Vector2(960f, 760f);
            var scrollRect = scrollGo.GetComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;

            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            var viewportRect = (RectTransform)viewport.transform;
            viewportRect.SetParent(scrollRectTransform, false);
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;

            var content = new GameObject("Content", typeof(RectTransform));
            var contentRect = (RectTransform)content.transform;
            contentRect.SetParent(viewportRect, false);
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 600f);

            scrollRect.viewport = viewportRect;
            scrollRect.content = contentRect;

            Canvas.ForceUpdateCanvases();
            var view = content.AddComponent<MarkdownView>();
            if (theme != null)
            {
                view.Theme = theme;
            }
            view.StreamOptions.PacingOptions.BypassThreshold = 1;
            return view;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, int maxFrames = 300, string message = null)
        {
            for (var i = 0; i < maxFrames; i++)
            {
                if (condition())
                {
                    yield return null;
                    yield break;
                }
                yield return null;
            }
            Assert.Fail("Condition not met: " + (message ?? "timeout"));
        }

        private static string FindAllText(GameObject root)
        {
            var builder = new StringBuilder();
            var texts = root.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (var i = 0; i < texts.Length; i++)
            {
                builder.Append(texts[i].text).Append('\n');
            }
            return builder.ToString();
        }

        private static string RepeatTable(int rows, int columns)
        {
            var sb = new StringBuilder();
            for (var c = 0; c < columns; c++)
            {
                if (c > 0) sb.Append("| ");
                sb.Append("H").Append(c).Append(' ');
            }
            sb.Append('\n');
            for (var c = 0; c < columns; c++)
            {
                if (c > 0) sb.Append("| ");
                sb.Append("---");
            }
            sb.Append('\n');
            for (var r = 0; r < rows - 1; r++)
            {
                for (var c = 0; c < columns; c++)
                {
                    if (c > 0) sb.Append("| ");
                    sb.Append("R").Append(r).Append('C').Append(c).Append(' ');
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }

        [UnityTest]
        public IEnumerator BasicBlocksRenderAndLayout()
        {
            var view = CreateView();
            view.SetMarkdown("# Heading\n\nParagraph **bold** and [link](https://example.com)\n\n> quote text\n\n- item one\n- [x] task two\n\n---\n\n```csharp\nvar x = 1;\n```\n\n<div>raw</div>");

            yield return WaitUntil(() => view.AppliedBlocks.Count == 7 && view.BlockViews.Count == 7 && view.ContentHeight > 0f, 300, "blocks/layout");
            yield return null;

            Assert.AreEqual(7, view.BlockViews.Count);
            Assert.Greater(view.ContentHeight, 0f);
            for (var i = 0; i < view.BlockViews.Count; i++)
            {
                var rect = view.BlockViews[i].Rect;
                Assert.Greater(rect.sizeDelta.y, 0f, "block " + i + " height");
                Assert.Greater(rect.sizeDelta.x, 0f, "block " + i + " width");
            }

            Assert.IsInstanceOf<HeadingBlockView>(view.BlockViews[0]);
            var headingText = view.BlockViews[0].GetComponent<TextMeshProUGUI>();
            Assert.IsNotNull(headingText);
            StringAssert.Contains("Heading", headingText.text);
            Assert.AreEqual(30f, headingText.fontSize, 0.01f);

            Assert.IsInstanceOf<ParagraphBlockView>(view.BlockViews[1]);
            var paragraphText = view.BlockViews[1].GetComponent<TextMeshProUGUI>();
            StringAssert.Contains("Paragraph", paragraphText.text);
            StringAssert.Contains("<link=", paragraphText.text);
            StringAssert.Contains("<b>", paragraphText.text);
            Assert.IsNotNull(view.BlockViews[1].GetComponent<MarkdownLinkClickHandler>());

            Assert.IsInstanceOf<QuoteBlockView>(view.BlockViews[2]);
            StringAssert.Contains("quote text", FindAllText(view.BlockViews[2].gameObject));

            Assert.IsInstanceOf<ListBlockView>(view.BlockViews[3]);
            var listText = FindAllText(view.BlockViews[3].gameObject);
            StringAssert.Contains("item one", listText);
            StringAssert.Contains("task two", listText);
            StringAssert.Contains("\u2022", listText);

            Assert.IsInstanceOf<RuleBlockView>(view.BlockViews[4]);

            Assert.IsInstanceOf<CodeBlockView>(view.BlockViews[5]);
            StringAssert.Contains("var x = 1;", FindAllText(view.BlockViews[5].gameObject));

            Assert.IsInstanceOf<HtmlBlockView>(view.BlockViews[6]);
            StringAssert.Contains("raw", FindAllText(view.BlockViews[6].gameObject));
        }

        [UnityTest]
        public IEnumerator StreamingHealsTailAndCompletes()
        {
            var view = CreateView();
            view.Push("Hello ");
            view.Push("**strea");
            yield return WaitUntil(() => view.BlockViews.Count >= 1, 120, "first streaming snapshot");

            var paragraphText = view.BlockViews[0].GetComponent<TextMeshProUGUI>();
            Assert.IsNotNull(paragraphText);
            StringAssert.Contains("strea", paragraphText.text);
            StringAssert.Contains("<b>", paragraphText.text);

            view.Push("ming** world");
            view.Complete();
            yield return WaitUntil(() =>
                !view.IsStreaming && view.BlockViews.Count >= 1
                && view.BlockViews[0].GetComponent<TextMeshProUGUI>() != null
                && view.BlockViews[0].GetComponent<TextMeshProUGUI>().text.Contains("world"), 240, "stream complete");
            yield return null;

            var finalText = view.BlockViews[0].GetComponent<TextMeshProUGUI>().text;
            StringAssert.Contains("streaming", finalText);
            StringAssert.Contains("<b>", finalText);
            Assert.IsFalse(view.IsStreaming);

            view.Clear();
            yield return null;
            Assert.AreEqual(0, view.BlockViews.Count);
        }

        [UnityTest]
        public IEnumerator CompletedPrefixIsFrozenWhileTailStreams()
        {
            var view = CreateView();
            view.Push("# Title\n\n> Quote text\n\n- item one\n- item two\n\nFirst paragraph **bold**.");
            yield return WaitUntil(() => view.BlockViews.Count >= 4 && view.ContentHeight > 0f, 180, "initial blocks");
            yield return null;
            yield return null;

            var headingView = view.BlockViews[0];
            var quoteView = view.BlockViews[1];
            var listView = view.BlockViews[2];
            var paragraphView = view.BlockViews[3];
            var headingMeasures = headingView.MeasureCount;
            var quoteMeasures = quoteView.MeasureCount;
            var listMeasures = listView.MeasureCount;
            var paragraphMeasures = paragraphView.MeasureCount;
            var headingWrites = headingView.LayoutWriteCount;
            var quoteWrites = quoteView.LayoutWriteCount;
            var listWrites = listView.LayoutWriteCount;
            var paragraphWrites = paragraphView.LayoutWriteCount;

            view.Push("\n\nSecond paragraph starts streaming");
            yield return WaitUntil(() => view.AppliedBlocks.Count >= 5 && view.BlockViews.Count >= 5, 180, "second paragraph");
            yield return null;
            view.Push(" and keeps growing with **emphasis**.");
            yield return WaitUntil(() =>
            {
                if (view.AppliedBlocks.Count < 5) return false;
                var last = view.BlockViews[view.BlockViews.Count - 1];
                var tmp = last.GetComponent<TextMeshProUGUI>();
                return tmp != null && tmp.text.Contains("keeps growing");
            }, 180, "tail update");
            yield return null;
            yield return null;

            // The completed prefix must not be re-measured or re-positioned while the tail streams.
            Assert.AreEqual(headingMeasures, headingView.MeasureCount, "heading should stay frozen");
            Assert.AreEqual(quoteMeasures, quoteView.MeasureCount, "quote should stay frozen");
            Assert.AreEqual(listMeasures, listView.MeasureCount, "list should stay frozen");
            Assert.AreEqual(paragraphMeasures, paragraphView.MeasureCount, "first paragraph should stay frozen");
            Assert.AreEqual(headingWrites, headingView.LayoutWriteCount);
            Assert.AreEqual(quoteWrites, quoteView.LayoutWriteCount);
            Assert.AreEqual(listWrites, listView.LayoutWriteCount);
            Assert.AreEqual(paragraphWrites, paragraphView.LayoutWriteCount);

            var tailView = view.BlockViews[view.BlockViews.Count - 1];
            Assert.Greater(tailView.MeasureCount, 1, "streaming tail view should be re-measured");
        }

        [UnityTest]
        public IEnumerator CodeBlockStreamsBeforeClosingFence()
        {
            var view = CreateView();
            view.Push("```csharp\nvar a = 1;");
            yield return WaitUntil(() => view.BlockViews.Count == 1 && view.BlockViews[0] is CodeBlockView
                && FindAllText(view.BlockViews[0].gameObject).Contains("var a = 1;"), 180, "open code stream first line");

            view.Push("\nvar b = 2;");
            yield return WaitUntil(() => view.BlockViews.Count == 1
                && FindAllText(view.BlockViews[0].gameObject).Contains("var b = 2;"), 180, "open code stream second line");

            var clickable = view.BlockViews[0].GetComponentInChildren<MarkdownClickable>(true);
            Assert.IsNotNull(clickable);
            Assert.IsFalse(clickable.Interactable, "copy disabled while fence is open");

            view.Push("\n```");
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1) return false;
                var c = view.BlockViews[0].GetComponentInChildren<MarkdownClickable>(true);
                return c != null && c.Interactable && FindAllText(view.BlockViews[0].gameObject).Contains("var b = 2;");
            }, 180, "closed fence");
            yield return null;
            StringAssert.Contains("var a = 1;", FindAllText(view.BlockViews[0].gameObject));
        }

        [UnityTest]
        public IEnumerator CodeBlockCopyAndOpenFenceState()
        {
            var view = CreateView();
            var clipboard = new MockClipboard();
            view.Context.Clipboard = clipboard;
            view.SetMarkdown("```js\nlet a = 1;\n```");
            yield return WaitUntil(() => view.BlockViews.Count == 1 && view.BlockViews[0] is CodeBlockView, 120, "code view");

            var clickable = view.GetComponentInChildren<MarkdownClickable>(true);
            Assert.IsNotNull(clickable);
            Assert.IsTrue(clickable.Interactable);
            clickable.OnClick.Invoke();
            Assert.AreEqual("let a = 1;", clipboard.Text);
            StringAssert.Contains("Copied", FindAllText(view.gameObject));

            view.SetMarkdown("```js\npartial code");
            yield return WaitUntil(() => view.BlockViews.Count == 1 && view.BlockViews[0] is CodeBlockView && view.AppliedBlocks.Count == 1
                && view.AppliedBlocks[0] is CodeBlock code && code.IsOpen, 120, "open fence view");
            yield return null;
            var clickable2 = view.GetComponentInChildren<MarkdownClickable>(false);
            Assert.IsNotNull(clickable2);
            Assert.IsFalse(clickable2.Interactable);
        }

        [UnityTest]
        public IEnumerator AsyncImageLoadsPlaceholderThenSprite()
        {
            var view = CreateView();
            var loader = new MockLoader();
            view.Context.Assets = loader;
            view.SetMarkdown("before\n\n![alt text](mock://img)\n\nafter");
            MarkdownImageView imageView = null;
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 3 || !(view.BlockViews[1] is ParagraphBlockView paragraph)) return false;
                imageView = paragraph.GetComponentInChildren<MarkdownImageView>(true);
                return imageView != null;
            }, 120, "paragraph inline image");
            yield return WaitUntil(() => imageView.Rect.sizeDelta.y > 0f, 120, "placeholder height");
            var placeholderHeight = imageView.Rect.sizeDelta.y;
            Assert.Greater(placeholderHeight, 40f);
            Assert.IsTrue(loader.Pending.ContainsKey("mock://img"));

            var texture = new Texture2D(200, 100, TextureFormat.RGBA32, false);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 200f, 100f), new Vector2(0.5f, 0.5f), 100f);
            loader.Complete("mock://img", sprite);
            yield return WaitUntil(() => imageView.Rect.sizeDelta.y > 0f && Mathf.Abs(imageView.Rect.sizeDelta.y - placeholderHeight) > 1f, 180, "image relayout");
            yield return null;

            var loadedHeight = imageView.Rect.sizeDelta.y;
            Assert.Less(loadedHeight, placeholderHeight);
            var images = imageView.GetComponentsInChildren<Image>(true);
            var foundSprite = false;
            for (var i = 0; i < images.Length; i++)
            {
                if (images[i].enabled && images[i].sprite == sprite)
                {
                    foundSprite = true;
                }
            }
            Assert.IsTrue(foundSprite, "loaded sprite assigned to image");
        }

        [UnityTest]
        public IEnumerator InlineParagraphImageRendersOnOwnLineByDefault()
        {
            var view = CreateView();
            var loader = new MockLoader();
            view.Context.Assets = loader;
            view.SetMarkdown("before ![pic](mock://inline) after");
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1 || !(view.BlockViews[0] is ParagraphBlockView)) return false;
                var image = view.BlockViews[0].GetComponentInChildren<MarkdownImageView>(true);
                return image != null && image.Rect.sizeDelta.y > 0f && loader.Pending.ContainsKey("mock://inline");
            }, 180, "paragraph inline image row");

            var paragraph = view.BlockViews[0];
            var imageView = paragraph.GetComponentInChildren<MarkdownImageView>(true);
            var texture = new Texture2D(200, 100, TextureFormat.RGBA32, false);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 200f, 100f), new Vector2(0.5f, 0.5f), 100f);
            loader.Complete("mock://inline", sprite);
            yield return WaitUntil(() =>
            {
                var images = imageView.GetComponentsInChildren<Image>(true);
                for (var i = 0; i < images.Length; i++)
                {
                    if (images[i].enabled && images[i].sprite == sprite) return imageView.Rect.sizeDelta.y > 0f;
                }
                return false;
            }, 180, "inline image sprite");
            yield return null;

            TextMeshProUGUI before = null;
            TextMeshProUGUI after = null;
            var texts = paragraph.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (var i = 0; i < texts.Length; i++)
            {
                if (!texts[i].enabled || !texts[i].gameObject.activeInHierarchy) continue;
                if (texts[i].text.Contains("before")) before = texts[i];
                if (texts[i].text.Contains("after")) after = texts[i];
            }
            Assert.IsNotNull(before, "text before image");
            Assert.IsNotNull(after, "text after image");
            Assert.IsFalse(FindAllText(paragraph.gameObject).Contains("[image:"));
            // NewLine mode: before, image and after occupy consecutive vertical rows.
            Assert.Less(imageView.Rect.anchoredPosition.y, before.rectTransform.anchoredPosition.y - 1f);
            Assert.Less(after.rectTransform.anchoredPosition.y, imageView.Rect.anchoredPosition.y - 1f);
        }

        [UnityTest]
        public IEnumerator InlineParagraphImageInPlaceUsesMaxWidthAndSharesLine()
        {
            var theme = MarkdownTheme.CreateDefault();
            theme.Image.inlineLayout = InlineImageLayoutMode.InPlace;
            theme.Image.inlineMaxWidth = 80f;
            var view = CreateView(theme);
            var loader = new MockLoader();
            view.Context.Assets = loader;
            view.SetMarkdown("before ![pic](mock://inplace) after");
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1 || !(view.BlockViews[0] is ParagraphBlockView)) return false;
                var image = view.BlockViews[0].GetComponentInChildren<MarkdownImageView>(true);
                return image != null && image.Rect.sizeDelta.y > 0f && loader.Pending.ContainsKey("mock://inplace");
            }, 180, "in-place image row");

            var paragraph = view.BlockViews[0];
            var imageView = paragraph.GetComponentInChildren<MarkdownImageView>(true);
            var texture = new Texture2D(200, 100, TextureFormat.RGBA32, false);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 200f, 100f), new Vector2(0.5f, 0.5f), 100f);
            loader.Complete("mock://inplace", sprite);
            yield return WaitUntil(() =>
            {
                var images = imageView.GetComponentsInChildren<Image>(true);
                for (var i = 0; i < images.Length; i++)
                {
                    if (images[i].enabled && images[i].sprite == sprite) return true;
                }
                return false;
            }, 180, "in-place sprite");
            yield return null;

            TextMeshProUGUI before = null;
            TextMeshProUGUI after = null;
            var texts = paragraph.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (var i = 0; i < texts.Length; i++)
            {
                if (!texts[i].enabled || !texts[i].gameObject.activeInHierarchy) continue;
                if (texts[i].text.Contains("before")) before = texts[i];
                if (texts[i].text.Contains("after")) after = texts[i];
            }
            Assert.IsNotNull(before);
            Assert.IsNotNull(after);
            Assert.LessOrEqual(imageView.Rect.sizeDelta.x, 80.5f, "inlineMaxWidth caps image width");
            Assert.Greater(imageView.Rect.anchoredPosition.x, before.rectTransform.anchoredPosition.x + 1f);
            Assert.Greater(after.rectTransform.anchoredPosition.x, imageView.Rect.anchoredPosition.x + 1f);
            Assert.AreEqual(before.rectTransform.anchoredPosition.y, imageView.Rect.anchoredPosition.y, 1.5f,
                "in-place image shares the text line vertically");
            Assert.AreEqual(before.rectTransform.anchoredPosition.y, after.rectTransform.anchoredPosition.y, 1.5f);
        }

        [UnityTest]
        public IEnumerator SmartLayoutUsesInlineFlowForImagesInContinuousText()
        {
            var theme = MarkdownTheme.CreateDefault();
            theme.Image.inlineMaxWidth = 80f;
            var view = CreateView(theme);
            var loader = new MockLoader();
            view.Context.Assets = loader;
            view.SetMarkdown("before ![pic](mock://smart-inline) after");
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1 || !(view.BlockViews[0] is ParagraphBlockView)) return false;
                var image = view.BlockViews[0].GetComponentInChildren<MarkdownImageView>(true);
                return image != null && image.Rect.sizeDelta.y > 0f && loader.Pending.ContainsKey("mock://smart-inline");
            }, 180, "smart inline image row");

            var paragraph = view.BlockViews[0];
            var imageView = paragraph.GetComponentInChildren<MarkdownImageView>(true);
            var texture = new Texture2D(200, 100, TextureFormat.RGBA32, false);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 200f, 100f), new Vector2(0.5f, 0.5f), 100f);
            loader.Complete("mock://smart-inline", sprite);
            yield return WaitUntil(() =>
            {
                var images = imageView.GetComponentsInChildren<Image>(true);
                for (var i = 0; i < images.Length; i++)
                {
                    if (images[i].enabled && images[i].sprite == sprite) return true;
                }
                return false;
            }, 180, "smart inline sprite");
            yield return null;

            TextMeshProUGUI before = null;
            TextMeshProUGUI after = null;
            var texts = paragraph.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (var i = 0; i < texts.Length; i++)
            {
                if (!texts[i].enabled || !texts[i].gameObject.activeInHierarchy) continue;
                if (texts[i].text.Contains("before")) before = texts[i];
                if (texts[i].text.Contains("after")) after = texts[i];
            }
            Assert.IsNotNull(before);
            Assert.IsNotNull(after);
            Assert.LessOrEqual(imageView.Rect.sizeDelta.x, 80.5f, "Smart inline flow respects inlineMaxWidth");
            Assert.Greater(imageView.Rect.anchoredPosition.x, before.rectTransform.anchoredPosition.x + 1f);
            Assert.Greater(after.rectTransform.anchoredPosition.x, imageView.Rect.anchoredPosition.x + 1f);
            Assert.AreEqual(before.rectTransform.anchoredPosition.y, imageView.Rect.anchoredPosition.y, 1.5f);
        }

        [UnityTest]
        public IEnumerator SmartLayoutFillsSpaceForStandaloneImage()
        {
            var theme = MarkdownTheme.CreateDefault();
            theme.Image.inlineMaxWidth = 80f;
            var view = CreateView(theme);
            var loader = new MockLoader();
            view.Context.Assets = loader;
            view.SetMarkdown("![solo](mock://smart-solo)");
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1 || !(view.BlockViews[0] is ParagraphBlockView)) return false;
                var image = view.BlockViews[0].GetComponentInChildren<MarkdownImageView>(true);
                return image != null && image.Rect.sizeDelta.y > 0f && loader.Pending.ContainsKey("mock://smart-solo");
            }, 180, "smart standalone image row");

            var imageView = view.BlockViews[0].GetComponentInChildren<MarkdownImageView>(true);
            var texture = new Texture2D(200, 100, TextureFormat.RGBA32, false);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 200f, 100f), new Vector2(0.5f, 0.5f), 100f);
            loader.Complete("mock://smart-solo", sprite);
            yield return WaitUntil(() =>
            {
                var images = imageView.GetComponentsInChildren<Image>(true);
                for (var i = 0; i < images.Length; i++)
                {
                    if (images[i].enabled && images[i].sprite == sprite)
                    {
                        return images[i].rectTransform.sizeDelta.x > 500f;
                    }
                }
                return false;
            }, 180, "smart standalone image fills available width");
            yield return null;
            Assert.Greater(imageView.Rect.sizeDelta.x, 500f,
                "standalone Smart image fills available width and ignores inlineMaxWidth");
        }

        [UnityTest]
        public IEnumerator SmartLayoutFillsSpaceInTableCells()
        {
            var theme = MarkdownTheme.CreateDefault();
            theme.Image.inlineMaxWidth = 80f;
            theme.Table.scrollWindow.maxHeight = 1000f;
            var view = CreateView(theme);
            var loader = new MockLoader();
            view.Context.Assets = loader;
            view.SetMarkdown("| A |\n|---|\n| ![cell](mock://smart-cell) |");
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1 || !(view.BlockViews[0] is MarkdownTableView table)) return false;
                var image = table.GetComponentInChildren<MarkdownImageView>(true);
                return table.LastLayout != null && image != null && image.Rect.sizeDelta.y > 0f
                    && loader.Pending.ContainsKey("mock://smart-cell");
            }, 240, "smart table image row");
            yield return null;

            var tableView = (MarkdownTableView)view.BlockViews[0];
            var imageView = tableView.GetComponentInChildren<MarkdownImageView>(true);
            var texture = new Texture2D(200, 100, TextureFormat.RGBA32, false);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 200f, 100f), new Vector2(0.5f, 0.5f), 100f);
            loader.Complete("mock://smart-cell", sprite);
            yield return WaitUntil(() =>
            {
                var images = imageView.GetComponentsInChildren<Image>(true);
                for (var i = 0; i < images.Length; i++)
                {
                    if (images[i].enabled && images[i].sprite == sprite)
                    {
                        return images[i].rectTransform.sizeDelta.x > 500f;
                    }
                }
                return false;
            }, 240, "smart table image fills cell width");
            yield return null;
            Assert.Greater(imageView.Rect.sizeDelta.x, 500f,
                "Smart table cell image fills available cell width and ignores inlineMaxWidth");
        }

        [UnityTest]
        public IEnumerator InPlaceImageVerticalAlignmentOffsetsTextWithinLine()
        {
            var centerShift = 0f;
            var bottomShift = 0f;
            var alignments = new[] { InlineImageVerticalAlignment.Center, InlineImageVerticalAlignment.Bottom };
            for (var a = 0; a < alignments.Length; a++)
            {
                var alignment = alignments[a];
                var url = alignment == InlineImageVerticalAlignment.Center ? "mock://valign-center" : "mock://valign-bottom";
                var theme = MarkdownTheme.CreateDefault();
                theme.Image.inlineLayout = InlineImageLayoutMode.InPlace;
                theme.Image.inlineMaxWidth = 80f;
                theme.Image.inlineVerticalAlignment = alignment;
                theme.Image.marginTop = 0f;
                theme.Image.marginBottom = 0f;
                var view = CreateView(theme);
                var loader = new MockLoader();
                view.Context.Assets = loader;
                view.SetMarkdown("before ![pic](" + url + ") after");
                yield return WaitUntil(() =>
                {
                    if (view.BlockViews.Count != 1 || !(view.BlockViews[0] is ParagraphBlockView)) return false;
                    var image = view.BlockViews[0].GetComponentInChildren<MarkdownImageView>(true);
                    return image != null && image.Rect.sizeDelta.y > 0f && loader.Pending.ContainsKey(url);
                }, 180, "vertical align image row");

                var paragraph = view.BlockViews[0];
                var imageView = paragraph.GetComponentInChildren<MarkdownImageView>(true);
                var texture = new Texture2D(200, 100, TextureFormat.RGBA32, false);
                var sprite = Sprite.Create(texture, new Rect(0f, 0f, 200f, 100f), new Vector2(0.5f, 0.5f), 100f);
                loader.Complete(url, sprite);
                yield return WaitUntil(() =>
                {
                    var images = imageView.GetComponentsInChildren<Image>(true);
                    for (var i = 0; i < images.Length; i++)
                    {
                        if (images[i].enabled && images[i].sprite == sprite) return true;
                    }
                    return false;
                }, 180, "vertical align sprite");
                yield return null;
                yield return null;

                TextMeshProUGUI before = null;
                var texts = paragraph.GetComponentsInChildren<TextMeshProUGUI>(true);
                for (var i = 0; i < texts.Length; i++)
                {
                    if (texts[i].enabled && texts[i].gameObject.activeInHierarchy && texts[i].text.Contains("before"))
                    {
                        before = texts[i];
                        break;
                    }
                }
                Assert.IsNotNull(before);
                var shift = before.rectTransform.anchoredPosition.y - imageView.Rect.anchoredPosition.y;
                if (alignment == InlineImageVerticalAlignment.Center)
                {
                    centerShift = shift;
                }
                else
                {
                    bottomShift = shift;
                }
            }
            Assert.Less(centerShift, -0.5f, "Center alignment pushes shorter text down inside the image line");
            Assert.Less(bottomShift, centerShift - 1f, "Bottom alignment pushes text further down than Center");
        }

        [UnityTest]
        public IEnumerator TableCellRendersInlineImageAndRelayoutsAfterLoad()
        {
            var theme = MarkdownTheme.CreateDefault();
            theme.Table.scrollWindow.maxHeight = 1000f;
            var view = CreateView(theme);
            var loader = new MockLoader();
            view.Context.Assets = loader;
            view.SetMarkdown("| Name | Pic |\n|---|---|\n| Text | ![cell](mock://cell) |\n| More | plain |");
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1 || !(view.BlockViews[0] is MarkdownTableView table)) return false;
                var image = table.GetComponentInChildren<MarkdownImageView>(true);
                return table.LastLayout != null && table.LastLayout.RowCount == 3
                    && image != null && image.Rect.sizeDelta.y > 0f
                    && loader.Pending.ContainsKey("mock://cell");
            }, 240, "table cell image placeholder");
            yield return null;

            var tableView = (MarkdownTableView)view.BlockViews[0];
            var imageView = tableView.GetComponentInChildren<MarkdownImageView>(true);
            var heightBefore = tableView.LastLayout.RowHeights[1];
            var texture = new Texture2D(200, 100, TextureFormat.RGBA32, false);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 200f, 100f), new Vector2(0.5f, 0.5f), 100f);
            loader.Complete("mock://cell", sprite);
            yield return WaitUntil(() =>
            {
                var images = imageView.GetComponentsInChildren<Image>(true);
                for (var i = 0; i < images.Length; i++)
                {
                    if (images[i].enabled && images[i].sprite == sprite) return true;
                }
                return false;
            }, 240, "table cell image sprite");
            yield return WaitUntil(() => Mathf.Abs(tableView.LastLayout.RowHeights[1] - heightBefore) > 1f,
                240, "table row height updates after image aspect known");
            yield return null;

            StringAssert.Contains("Text", FindAllText(tableView.gameObject));
            StringAssert.Contains("plain", FindAllText(tableView.gameObject));
            Assert.IsFalse(FindAllText(tableView.gameObject).Contains("[image:"));
            Assert.IsFalse(tableView.IsScrollWindowMode);
            Assert.LessOrEqual(imageView.Rect.sizeDelta.x, tableView.LastLayout.ColumnWidths[1] + 0.5f);
        }

        [UnityTest]
        public IEnumerator TextThemeSpriteAssetAppliesToRenderedText()
        {
            var theme = MarkdownTheme.CreateDefault();
            Assert.IsNotNull(theme.Text.spriteAsset);
            var view = CreateView(theme);
            view.SetMarkdown("Smile \U0001F600 now");
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1 || view.BlockViews[0] is not ParagraphBlockView) return false;
                var tmp = view.BlockViews[0].GetComponent<TextMeshProUGUI>();
                return tmp != null && tmp.text.Contains("Smile");
            }, 180, "paragraph text with emoji");
            yield return null;

            var text = view.BlockViews[0].GetComponent<TextMeshProUGUI>();
            Assert.AreSame(theme.Text.spriteAsset, text.spriteAsset, "TMP text must receive the theme sprite asset");
            text.ForceMeshUpdate();
            var hasSprite = false;
            var info = text.textInfo;
            for (var i = 0; i < info.characterCount; i++)
            {
                if (info.characterInfo[i].elementType == TMP_TextElementType.Sprite)
                {
                    hasSprite = true;
                    break;
                }
            }
            Assert.IsTrue(hasSprite, "single-codepoint emoji should resolve to the default Twemoji sprite asset");
        }

        [UnityTest]
        public IEnumerator StreamingParagraphInlineImageKeepsImageRowAcrossUpdates()
        {
            var view = CreateView();
            var loader = new MockLoader();
            view.Context.Assets = loader;
            view.Push("before ![pic](mock://streamimg)");
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1 || !(view.BlockViews[0] is ParagraphBlockView)) return false;
                var image = view.BlockViews[0].GetComponentInChildren<MarkdownImageView>(true);
                return image != null && image.Rect.sizeDelta.y > 0f && loader.Pending.ContainsKey("mock://streamimg");
            }, 240, "streamed paragraph image row");

            var paragraph = view.BlockViews[0];
            var firstImage = paragraph.GetComponentInChildren<MarkdownImageView>(true);
            var texture = new Texture2D(200, 100, TextureFormat.RGBA32, false);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 200f, 100f), new Vector2(0.5f, 0.5f), 100f);
            loader.Complete("mock://streamimg", sprite);
            yield return WaitUntil(() =>
            {
                var images = firstImage.GetComponentsInChildren<Image>(true);
                for (var i = 0; i < images.Length; i++)
                {
                    if (images[i].enabled && images[i].sprite == sprite) return true;
                }
                return false;
            }, 240, "streamed image loaded");

            view.Push(" after");
            view.Complete();
            yield return WaitUntil(() =>
                !view.IsStreaming && view.BlockViews.Count == 1
                && FindAllText(view.BlockViews[0].gameObject).Contains("after"), 240, "stream tail after image");
            yield return null;

            var secondImage = view.BlockViews[0].GetComponentInChildren<MarkdownImageView>(true);
            Assert.AreSame(firstImage, secondImage, "streaming text updates must reuse the image row");
            StringAssert.Contains("before", FindAllText(view.BlockViews[0].gameObject));
            StringAssert.Contains("after", FindAllText(view.BlockViews[0].gameObject));
        }

        [UnityTest]
        public IEnumerator FailedImageRetriesManuallyAndSkipsSameHeightRelayout()
        {
            var view = CreateView();
            var loader = new MockLoader();
            view.Context.Assets = loader;
            view.SetMarkdown("![broken](mock://retryimg)");
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1 || !(view.BlockViews[0] is ParagraphBlockView)) return false;
                var image = view.BlockViews[0].GetComponentInChildren<MarkdownImageView>(true);
                return image != null && image.Rect.sizeDelta.y > 0f && loader.Pending.ContainsKey("mock://retryimg");
            }, 180, "retry image placeholder");
            yield return null;

            var paragraph = view.BlockViews[0];
            var imageView = paragraph.GetComponentInChildren<MarkdownImageView>(true);
            var measuresBefore = paragraph.MeasureCount;
            loader.Fail("mock://retryimg", new Exception("boom"));
            yield return WaitUntil(() => FindAllText(imageView.gameObject).Contains("boom"), 180, "failure text");
            yield return null;
            Assert.AreEqual(1, loader.GetRequestCount("mock://retryimg"));
            StringAssert.Contains("click to retry", FindAllText(imageView.gameObject));
            Assert.AreEqual(measuresBefore, paragraph.MeasureCount,
                "failure with unchanged placeholder height must not trigger relayout");

            imageView.Retry();
            yield return WaitUntil(() => loader.GetRequestCount("mock://retryimg") == 2, 60, "manual retry request");
            var texture = new Texture2D(200, 100, TextureFormat.RGBA32, false);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 200f, 100f), new Vector2(0.5f, 0.5f), 100f);
            loader.Complete("mock://retryimg", sprite);
            yield return WaitUntil(() =>
            {
                var images = imageView.GetComponentsInChildren<Image>(true);
                for (var i = 0; i < images.Length; i++)
                {
                    if (images[i].enabled && images[i].sprite == sprite) return true;
                }
                return false;
            }, 180, "manual retry loaded sprite");
            yield return null;
            Assert.IsFalse(FindAllText(imageView.gameObject).Contains("unavailable"));
            Assert.AreEqual(2, loader.GetRequestCount("mock://retryimg"));
        }

        [UnityTest]
        public IEnumerator TableScrollDoesNotReloadFailedImageOrRelayoutDocument()
        {
            var theme = MarkdownTheme.CreateDefault();
            theme.Table.scrollWindow.maxHeight = 100f;
            var view = CreateView(theme);
            var loader = new MockLoader();
            view.Context.Assets = loader;
            var sb = new StringBuilder();
            sb.Append("| Name | Pic |\n|---|---|\n");
            sb.Append("| row0 | ![bad](mock://scrollfail) |\n");
            for (var i = 1; i < 8; i++)
            {
                sb.Append("| row").Append(i).Append(" | plain |\n");
            }
            sb.Append("\nBelow paragraph stays still.");
            view.SetMarkdown(sb.ToString());
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 2 || !(view.BlockViews[0] is MarkdownTableView table)) return false;
                if (!table.IsScrollWindowMode || table.ScrollWindow == null) return false;
                var image = table.ScrollWindow.Root.GetComponentInChildren<MarkdownImageView>(true);
                return image != null && image.Rect.sizeDelta.y > 0f && loader.Pending.ContainsKey("mock://scrollfail");
            }, 300, "scroll table failed image placeholder");
            yield return null;

            var tableView = (MarkdownTableView)view.BlockViews[0];
            var below = view.BlockViews[1];
            var imageView = tableView.ScrollWindow.Root.GetComponentInChildren<MarkdownImageView>(true);
            var tableMeasuresBefore = tableView.MeasureCount;
            var belowMeasuresBefore = below.MeasureCount;
            loader.Fail("mock://scrollfail", new Exception("table boom"));
            yield return WaitUntil(() => FindAllText(imageView.gameObject).Contains("table boom"), 180, "table failure text");
            yield return null;
            Assert.AreEqual(1, loader.GetRequestCount("mock://scrollfail"));
            Assert.AreEqual(tableMeasuresBefore, tableView.MeasureCount, "same-height failure must not remeasure table");
            Assert.AreEqual(belowMeasuresBefore, below.MeasureCount, "below block must not be remeasured");

            tableView.ScrollWindow.SetBodyScrollNormalized(1f);
            yield return null;
            yield return null;
            tableView.ScrollWindow.SetBodyScrollNormalized(0f);
            yield return null;
            yield return null;
            Assert.AreEqual(1, loader.GetRequestCount("mock://scrollfail"),
                "scrolling virtualized rows must not resend a failed image request");
            Assert.AreEqual(tableMeasuresBefore, tableView.MeasureCount, "scrolling must not invalidate table layout");
            Assert.AreEqual(belowMeasuresBefore, below.MeasureCount, "below block must stay frozen");
        }

        [UnityTest]
        public IEnumerator TableScrollWindowCellRendersImageAsync()
        {
            var theme = MarkdownTheme.CreateDefault();
            theme.Table.scrollWindow.maxHeight = 100f;
            var view = CreateView(theme);
            var loader = new MockLoader();
            view.Context.Assets = loader;
            var sb = new StringBuilder();
            sb.Append("| Name | Pic |\n|---|---|\n");
            sb.Append("| row0 | ![win](mock://winimg) |\n");
            for (var i = 1; i < 8; i++)
            {
                sb.Append("| row").Append(i).Append(" | plain |\n");
            }
            view.SetMarkdown(sb.ToString());
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1 || !(view.BlockViews[0] is MarkdownTableView table)) return false;
                if (!table.IsScrollWindowMode || table.ScrollWindow == null) return false;
                var image = table.ScrollWindow.Root.GetComponentInChildren<MarkdownImageView>(true);
                return image != null && image.Rect.sizeDelta.y > 0f && loader.Pending.ContainsKey("mock://winimg");
            }, 300, "scroll window image placeholder");
            yield return null;

            var tableView = (MarkdownTableView)view.BlockViews[0];
            var imageView = tableView.ScrollWindow.Root.GetComponentInChildren<MarkdownImageView>(true);
            var rowHeightBefore = tableView.LastLayout.RowHeights[1];
            var texture = new Texture2D(200, 100, TextureFormat.RGBA32, false);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, 200f, 100f), new Vector2(0.5f, 0.5f), 100f);
            loader.Complete("mock://winimg", sprite);
            yield return WaitUntil(() =>
            {
                var images = imageView.GetComponentsInChildren<Image>(true);
                for (var i = 0; i < images.Length; i++)
                {
                    if (images[i].enabled && images[i].sprite == sprite) return true;
                }
                return false;
            }, 240, "scroll window image sprite");
            yield return WaitUntil(() => Mathf.Abs(tableView.LastLayout.RowHeights[1] - rowHeightBefore) > 1f,
                240, "scroll window row height updates");
            yield return null;

            Assert.IsTrue(tableView.IsScrollWindowMode);
            Assert.IsTrue(tableView.ScrollWindow.VerticalOverflow);
            Assert.IsNotNull(imageView);
        }

        [UnityTest]
        public IEnumerator AsyncImageFailureShowsFallback()
        {
            var view = CreateView();
            var loader = new MockLoader();
            view.Context.Assets = loader;
            view.SetMarkdown("![broken](mock://bad)");
            MarkdownImageView imageView = null;
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1 || !(view.BlockViews[0] is ParagraphBlockView paragraph)) return false;
                imageView = paragraph.GetComponentInChildren<MarkdownImageView>(true);
                return imageView != null;
            }, 120, "paragraph inline image");
            yield return null;
            loader.Fail("mock://bad", new Exception("network down"));
            yield return WaitUntil(() => FindAllText(imageView.gameObject).Contains("unavailable") || FindAllText(imageView.gameObject).Contains("network down"), 180, "error text");
            yield return null;
            Assert.Greater(imageView.Rect.sizeDelta.y, 40f);
        }

        [UnityTest]
        public IEnumerator StreamingInlineTableKeepsCellTextAboveRowBackgrounds()
        {
            var view = CreateView();
            var sb = new StringBuilder();
            sb.Append("| C0 | C1 | C2 | C3 | C4 | C5 | C6 | C7 |\n|---|---|---|---|---|---|---|---|\n");
            for (var r = 0; r < 10; r++)
            {
                sb.Append("| ");
                for (var c = 0; c < 8; c++)
                {
                    if (c > 0) sb.Append(" | ");
                    sb.Append('R').Append(r).Append('C').Append(c);
                }
                sb.Append(" |\n");
            }
            var markdown = sb.ToString();
            const int chunk = 3;
            for (var i = 0; i < markdown.Length; i += chunk)
            {
                view.Push(markdown.Substring(i, Mathf.Min(chunk, markdown.Length - i)));
                yield return null;
            }
            view.Complete();
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1 || !(view.BlockViews[0] is MarkdownTableView t)) return false;
                return !view.IsStreaming && t.LastLayout != null && t.LastLayout.RowCount == 11 && t.LastLayout.ColumnCount == 8;
            }, 240, "streamed inline table");

            var table = (MarkdownTableView)view.BlockViews[0];
            Assert.IsFalse(table.IsScrollWindowMode);
            var maxBackgroundSibling = -1;
            var backgrounds = table.GetComponentsInChildren<Image>(true);
            for (var i = 0; i < backgrounds.Length; i++)
            {
                if (backgrounds[i].gameObject.activeInHierarchy && backgrounds[i].name == "RowBackground")
                {
                    maxBackgroundSibling = Mathf.Max(maxBackgroundSibling, backgrounds[i].transform.GetSiblingIndex());
                }
            }
            var activeCells = 0;
            var texts = table.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (var i = 0; i < texts.Length; i++)
            {
                if (texts[i].gameObject.activeInHierarchy && texts[i].name == "Cell")
                {
                    activeCells++;
                    Assert.Greater(texts[i].transform.GetSiblingIndex(), maxBackgroundSibling,
                        "cell text must render above every row background: " + texts[i].text);
                }
            }
            Assert.AreEqual(88, activeCells);
        }

        [UnityTest]
        public IEnumerator TableInlineAndLargeScrollWindow()
        {
            var view = CreateView();
            view.SetMarkdown("| A | B |\n|---|---|\n| 1 | 2 |\n| 3 | 4 |");
            yield return WaitUntil(() => view.BlockViews.Count == 1 && view.BlockViews[0] is MarkdownTableView, 120, "inline table");
            yield return null;
            var inlineTable = (MarkdownTableView)view.BlockViews[0];
            Assert.IsFalse(inlineTable.IsScrollWindowMode);
            Assert.IsNotNull(inlineTable.LastLayout);
            Assert.AreEqual(2, inlineTable.LastLayout.ColumnCount);
            Assert.Greater(inlineTable.LastLayout.ColumnWidths[0], 0f);
            Assert.Greater(inlineTable.Rect.sizeDelta.y, 0f);
            Assert.IsNull(inlineTable.ScrollWindow);

            view.SetMarkdown(RepeatTable(30, 4));
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1) return false;
                var table = view.BlockViews[0] as MarkdownTableView;
                return table != null && table.IsScrollWindowMode && table.ScrollWindow != null && table.ScrollWindow.WindowHeight > 0f;
            }, 180, "large table window");
            yield return null;

            var largeTable = (MarkdownTableView)view.BlockViews[0];
            var window = largeTable.ScrollWindow;
            Assert.IsTrue(window.IsStickyHeader);
            Assert.IsTrue(window.VerticalOverflow);
            Assert.IsTrue(window.WindowHeight <= 360.01f);
            Assert.Greater(window.ActiveRowSlotCount, 0);
            Assert.Less(window.ActiveRowSlotCount, largeTable.LastLayout.RowCount);
            Assert.IsTrue(window.HeaderRoot.gameObject.activeSelf);
            Assert.IsNotNull(window.BodyScroll);

            window.SetBodyScrollNormalized(0.5f);
            yield return null;
            Assert.Greater(window.ActiveRowSlotCount, 0);
            Assert.Less(window.ActiveRowSlotCount, largeTable.LastLayout.RowCount);
            Assert.IsTrue(window.HeaderRoot.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator FittingTableRendersInlineWithoutScrollWindow()
        {
            var view = CreateView();
            view.SetMarkdown(RepeatTable(9, 3));
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1) return false;
                var table = view.BlockViews[0] as MarkdownTableView;
                return table != null && table.LastLayout != null && table.LastLayout.RowCount == 9 && view.ContentHeight > 0f;
            }, 180, "fitting table");
            yield return null;

            var table = (MarkdownTableView)view.BlockViews[0];
            Assert.IsFalse(table.IsScrollWindowMode, "table fitting maxHeight and width must stay inline");
            Assert.IsNull(table.ScrollWindow, "inline table must not create a scroll window");
            Assert.LessOrEqual(table.LastLayout.TableHeight, 360f);
            // Document padding is 16 + 16 so the inline table fills the full 928px content width.
            Assert.AreEqual(928f, table.LastLayout.TableWidth, 1.5f);
            // No nested ScrollRect means the mouse wheel over the table scrolls the document normally.
            Assert.AreEqual(0, view.GetComponentsInChildren<ScrollRect>(true).Length);
        }

        [UnityTest]
        public IEnumerator TableHorizontalOverflowUsesScrollWindow()
        {
            var theme = MarkdownTheme.CreateDefault();
            theme.Table.minColumnWidth = 400f;
            theme.Table.maxColumnWidth = 600f;
            var view = CreateView(theme);
            view.SetMarkdown("| A | B | C |\n|---|---|---|\n| 1 | 2 | 3 |");
            yield return WaitUntil(() =>
            {
                if (view.BlockViews.Count != 1) return false;
                var table = view.BlockViews[0] as MarkdownTableView;
                return table != null && table.IsScrollWindowMode && table.ScrollWindow != null && table.ScrollWindow.WindowHeight > 0f;
            }, 180, "wide table window");
            yield return null;

            var tableWindow = (MarkdownTableView)view.BlockViews[0];
            Assert.IsTrue(tableWindow.IsScrollWindowMode);
            Assert.IsTrue(tableWindow.ScrollWindow.HorizontalOverflow);
            Assert.IsFalse(tableWindow.ScrollWindow.VerticalOverflow);
            Assert.IsFalse(tableWindow.ScrollWindow.VerticalScrollbarReserved);
            Assert.Greater(tableWindow.LastLayout.TableWidth, 1000f);
        }

        [UnityTest]
        public IEnumerator StreamingTableKeepsExistingContentAndSwitchesToWindow()
        {
            var theme = MarkdownTheme.CreateDefault();
            theme.Table.scrollWindow.maxHeight = 200f;
            var view = CreateView(theme);
            view.SetMarkdown(RepeatTable(4, 3));
            yield return WaitUntil(() =>
                view.BlockViews.Count == 1 && view.BlockViews[0] is MarkdownTableView
                && !((MarkdownTableView)view.BlockViews[0]).IsScrollWindowMode, 180, "small table");
            yield return null;

            view.SetMarkdown(RepeatTable(9, 3));
            yield return WaitUntil(() =>
                view.BlockViews.Count == 1 && view.BlockViews[0] is MarkdownTableView
                && ((MarkdownTableView)view.BlockViews[0]).IsScrollWindowMode, 180, "switched large table");
            yield return null;
            Assert.IsTrue(((MarkdownTableView)view.BlockViews[0]).IsScrollWindowMode);
        }
    }
}
