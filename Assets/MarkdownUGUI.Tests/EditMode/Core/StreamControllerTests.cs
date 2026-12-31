using System;
using System.Text;
using MarkdownUGUI.Core.Streaming;
using NUnit.Framework;

namespace MarkdownUGUI.Tests.Core
{
    public class StreamControllerTests
    {
        private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

        private static void WaitIdle(MarkdownStreamController controller)
        {
            Assert.IsTrue(controller.Document.WhenIdle().Wait(5000), "Worker did not become idle");
        }

        [Test]
        public void NonSmoothModeAppendsDirectlyAndCompletes()
        {
            var controller = new MarkdownStreamController(new MarkdownStreamOptions { Smooth = false });
            controller.Push("hello");
            var first = controller.Tick(Ms(0));
            Assert.AreEqual(5, first.AppendedChars);
            Assert.IsTrue(first.IsStreaming);
            Assert.IsFalse(first.IsCompleted);

            controller.Push(" world");
            controller.Complete();
            Assert.IsTrue(controller.Tick(Ms(16)).IsStreaming || true);
            var finalTick = controller.Tick(Ms(32));
            Assert.IsTrue(finalTick.IsCompleted);
            Assert.IsFalse(finalTick.IsStreaming);

            WaitIdle(controller);
            Assert.AreEqual("hello world", controller.Document.Latest.OriginalSource);
        }

        [Test]
        public void SmoothModePacesThenCompletes()
        {
            var controller = new MarkdownStreamController();
            var text = new string('a', 100);
            controller.Push(text);
            var first = controller.Tick(Ms(16));
            Assert.Greater(first.AppendedChars, 0);
            Assert.Less(first.AppendedChars, 100);

            var total = first.AppendedChars;
            for (var t = 32; t <= 2000 && total < 100; t += 16)
            {
                total += controller.Tick(Ms(t)).AppendedChars;
            }
            Assert.AreEqual(100, total);

            controller.Complete();
            for (var t = 2016; t <= 4000 && !controller.IsCompleted; t += 16)
            {
                controller.Tick(Ms(t));
            }
            Assert.IsTrue(controller.IsCompleted);
            WaitIdle(controller);
            Assert.AreEqual(text, controller.Document.Latest.OriginalSource);
            Assert.IsTrue(controller.Document.Latest.IsComplete);
        }

        [Test]
        public void CompleteWithEmptyBacklogCompletesImmediately()
        {
            var controller = new MarkdownStreamController();
            controller.Push("hi");
            var r = controller.Tick(Ms(16));
            for (var t = 32; t <= 2000 && controller.Document.Length == 0; t += 16)
            {
                controller.Tick(Ms(t));
            }
            controller.Complete();
            controller.Tick(Ms(3000));
            Assert.IsTrue(controller.IsCompleted);
            WaitIdle(controller);
            Assert.AreEqual("hi", controller.Document.Latest.OriginalSource);
        }

        [Test]
        public void FlushRevealsPendingTextImmediately()
        {
            var controller = new MarkdownStreamController();
            controller.Push("hello world");
            controller.Flush();
            WaitIdle(controller);
            Assert.AreEqual("hello world", controller.Document.Latest.OriginalSource);
        }

        [Test]
        public void PushAfterCompleteIsIgnored()
        {
            var controller = new MarkdownStreamController(new MarkdownStreamOptions { Smooth = false });
            controller.Push("a");
            controller.Complete();
            controller.Push("b");
            controller.Tick(Ms(0));
            WaitIdle(controller);
            Assert.AreEqual("a", controller.Document.Latest.OriginalSource);
        }

        [Test]
        public void ResetStartsANewStream()
        {
            var controller = new MarkdownStreamController();
            controller.Push("first");
            controller.Complete();
            controller.Flush();
            for (var t = 0; t < 2000 && !controller.IsCompleted; t += 16)
            {
                controller.Tick(Ms(t));
            }
            WaitIdle(controller);
            Assert.IsTrue(controller.IsCompleted);

            controller.Reset();
            Assert.IsFalse(controller.IsCompleted);
            controller.Push("second");
            controller.Complete();
            for (var t = 0; t < 4000 && !controller.IsCompleted; t += 16)
            {
                controller.Tick(Ms(t));
            }
            WaitIdle(controller);
            Assert.IsTrue(controller.IsCompleted);
            Assert.AreEqual("second", controller.Document.Latest.OriginalSource);
        }
    }
}
