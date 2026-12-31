using MarkdownUGUI.Rendering;
using MarkdownUGUI.Theme;
using NUnit.Framework;

namespace MarkdownUGUI.Tests.Runtime
{
    public class TableMeasureTests
    {
        [Test]
        public void AutoExpandsColumnsToFillWidth()
        {
            var result = TableMeasure.ComputeColumnWidths(
                new[] { 100f, 100f }, 400f, TableWidthMode.Auto, true, 20f, 500f);
            Assert.AreEqual(200f, result.ColumnWidths[0], 0.01f);
            Assert.AreEqual(200f, result.ColumnWidths[1], 0.01f);
            Assert.AreEqual(400f, result.TotalWidth, 0.01f);
            Assert.IsFalse(result.HorizontalOverflow);
        }

        [Test]
        public void AutoWithoutExpandKeepsNaturalWidths()
        {
            var result = TableMeasure.ComputeColumnWidths(
                new[] { 100f, 150f }, 400f, TableWidthMode.Auto, false, 20f, 500f);
            Assert.AreEqual(100f, result.ColumnWidths[0], 0.01f);
            Assert.AreEqual(150f, result.ColumnWidths[1], 0.01f);
            Assert.AreEqual(250f, result.TotalWidth, 0.01f);
            Assert.IsFalse(result.HorizontalOverflow);
        }

        [Test]
        public void AutoShrinksWideColumnsProportionally()
        {
            var result = TableMeasure.ComputeColumnWidths(
                new[] { 500f, 500f }, 300f, TableWidthMode.Auto, false, 50f, 600f);
            Assert.AreEqual(150f, result.ColumnWidths[0], 0.01f);
            Assert.AreEqual(150f, result.ColumnWidths[1], 0.01f);
            Assert.AreEqual(300f, result.TotalWidth, 0.01f);
            Assert.IsFalse(result.HorizontalOverflow);
        }

        [Test]
        public void AutoStopsAtMinWidthAndReportsOverflow()
        {
            var result = TableMeasure.ComputeColumnWidths(
                new[] { 500f, 500f }, 200f, TableWidthMode.Auto, false, 150f, 600f);
            Assert.AreEqual(150f, result.ColumnWidths[0], 0.01f);
            Assert.AreEqual(150f, result.ColumnWidths[1], 0.01f);
            Assert.AreEqual(300f, result.TotalWidth, 0.01f);
            Assert.IsTrue(result.HorizontalOverflow);
        }

        [Test]
        public void AutoClampsToMaxWidthWhenNotExpanding()
        {
            var result = TableMeasure.ComputeColumnWidths(
                new[] { 1000f }, 1000f, TableWidthMode.Auto, false, 20f, 300f);
            Assert.AreEqual(300f, result.ColumnWidths[0], 0.01f);
            Assert.AreEqual(300f, result.TotalWidth, 0.01f);
            Assert.IsFalse(result.HorizontalOverflow);
        }

        [Test]
        public void AutoExpansionFillsWidthEvenBeyondMaxColumnWidth()
        {
            var result = TableMeasure.ComputeColumnWidths(
                new[] { 100f, 100f, 100f }, 1200f, TableWidthMode.Auto, true, 48f, 360f);
            Assert.AreEqual(400f, result.ColumnWidths[0], 0.01f);
            Assert.AreEqual(400f, result.ColumnWidths[1], 0.01f);
            Assert.AreEqual(400f, result.ColumnWidths[2], 0.01f);
            Assert.AreEqual(1200f, result.TotalWidth, 0.05f);
            Assert.IsFalse(result.HorizontalOverflow);
        }

        [Test]
        public void EqualExpansionFillsWidthBeyondMaxColumnWidth()
        {
            var result = TableMeasure.ComputeColumnWidths(
                new[] { 10f, 10f, 10f }, 1200f, TableWidthMode.Equal, true, 48f, 360f);
            Assert.AreEqual(400f, result.ColumnWidths[0], 0.01f);
            Assert.AreEqual(400f, result.ColumnWidths[2], 0.01f);
            Assert.AreEqual(1200f, result.TotalWidth, 0.05f);
            Assert.IsFalse(result.HorizontalOverflow);
        }

        [Test]
        public void EqualModeSplitsAvailableWidth()
        {
            var result = TableMeasure.ComputeColumnWidths(
                new[] { 10f, 500f, 30f }, 300f, TableWidthMode.Equal, true, 50f, 400f);
            Assert.AreEqual(100f, result.ColumnWidths[0], 0.01f);
            Assert.AreEqual(100f, result.ColumnWidths[1], 0.01f);
            Assert.AreEqual(100f, result.ColumnWidths[2], 0.01f);
            Assert.AreEqual(300f, result.TotalWidth, 0.01f);
            Assert.IsFalse(result.HorizontalOverflow);
        }

        [Test]
        public void EqualModeReportsOverflowWhenMinWidthsExceedAvailable()
        {
            var result = TableMeasure.ComputeColumnWidths(
                new[] { 10f, 10f, 10f }, 200f, TableWidthMode.Equal, true, 80f, 400f);
            Assert.AreEqual(80f, result.ColumnWidths[0], 0.01f);
            Assert.AreEqual(240f, result.TotalWidth, 0.01f);
            Assert.IsTrue(result.HorizontalOverflow);
        }

        [Test]
        public void ShouldUseScrollWindowOnlyOnHeightOverflowOrWidthOverflow()
        {
            var theme = new TableScrollWindowTheme
            {
                enabled = true,
                maxHeight = 300f,
            };
            // Fitting both height and width never opens the scroll window (row/column counts do not matter).
            Assert.IsFalse(TableMeasure.ShouldUseScrollWindow(100f, false, theme));
            Assert.IsFalse(TableMeasure.ShouldUseScrollWindow(299f, false, theme));
            // Height above maxHeight opens the scroll window.
            Assert.IsTrue(TableMeasure.ShouldUseScrollWindow(301f, false, theme));
            // Exceeding renderable width opens the scroll window even when height fits.
            Assert.IsTrue(TableMeasure.ShouldUseScrollWindow(100f, true, theme));
            // Disabled theme keeps everything inline.
            theme.enabled = false;
            Assert.IsFalse(TableMeasure.ShouldUseScrollWindow(9999f, true, theme));
            // maxHeight <= 0 means no height limit; only width overflow can open the window.
            var unlimited = new TableScrollWindowTheme { enabled = true, maxHeight = 0f };
            Assert.IsFalse(TableMeasure.ShouldUseScrollWindow(9999f, false, unlimited));
            Assert.IsTrue(TableMeasure.ShouldUseScrollWindow(9999f, true, unlimited));
        }
    }
}
