using System;
using System.Collections.Generic;
using MarkdownUGUI.Theme;

namespace MarkdownUGUI.Rendering
{
    public struct TableWidthResult
    {
        public float[] ColumnWidths;
        public float TotalWidth;
        public bool HorizontalOverflow;
    }

    public static class TableMeasure
    {
        /// <summary>Compute column widths from natural content widths and available width.</summary>
        public static TableWidthResult ComputeColumnWidths(
            IReadOnlyList<float> naturalWidths,
            float availableWidth,
            TableWidthMode mode,
            bool expandToFillWidth,
            float minWidth,
            float maxWidth)
        {
            var count = naturalWidths != null ? naturalWidths.Count : 0;
            if (count == 0)
            {
                return new TableWidthResult { ColumnWidths = Array.Empty<float>(), TotalWidth = 0f, HorizontalOverflow = false };
            }

            var minW = Math.Max(0f, minWidth);
            var maxW = maxWidth > 0f ? Math.Max(minW, maxWidth) : float.PositiveInfinity;
            var available = Math.Max(0f, availableWidth);
            var widths = new float[count];

            if (mode == TableWidthMode.Equal)
            {
                var each = available / count;
                each = Math.Max(minW, expandToFillWidth ? each : Math.Min(maxW, each));
                for (var i = 0; i < count; i++)
                {
                    widths[i] = each;
                }
                var equalTotal = each * count;
                return new TableWidthResult
                {
                    ColumnWidths = widths,
                    TotalWidth = equalTotal,
                    HorizontalOverflow = equalTotal > available + 0.5f,
                };
            }

            double total = 0.0;
            for (var i = 0; i < count; i++)
            {
                var natural = naturalWidths[i];
                if (float.IsNaN(natural) || natural < 0f)
                {
                    natural = 0f;
                }
                widths[i] = Math.Max(minW, Math.Min(maxW, natural));
                total += widths[i];
            }

            if (total > available)
            {
                // Shrink columns above minWidth proportionally to their slack until the table fits.
                for (var iteration = 0; iteration < 8 && total > available + 0.01; iteration++)
                {
                    double reducible = 0.0;
                    for (var i = 0; i < count; i++)
                    {
                        if (widths[i] > minW)
                        {
                            reducible += widths[i] - minW;
                        }
                    }
                    if (reducible <= 0.0001)
                    {
                        break;
                    }
                    var excess = total - available;
                    var factor = Math.Min(1.0, excess / reducible);
                    for (var i = 0; i < count; i++)
                    {
                        if (widths[i] > minW)
                        {
                            widths[i] -= (float)((widths[i] - minW) * factor);
                        }
                    }
                    total = 0.0;
                    for (var i = 0; i < count; i++)
                    {
                        total += widths[i];
                    }
                }
            }
            else if (total < available && expandToFillWidth)
            {
                // Fill the remaining width even if it pushes columns past maxColumnWidth:
                // maxColumnWidth only caps the natural (content-based) width; expandToFillWidth
                // must not leave an empty strip on the right side of the table.
                var extra = available - total;
                if (extra > 0.01)
                {
                    var share = extra / count;
                    for (var i = 0; i < count; i++)
                    {
                        widths[i] += (float)share;
                    }
                    double sum = 0.0;
                    for (var i = 0; i < count; i++)
                    {
                        sum += widths[i];
                    }
                    widths[count - 1] += (float)(available - sum);
                }
                total = 0.0;
                for (var i = 0; i < count; i++)
                {
                    total += widths[i];
                }
            }

            return new TableWidthResult
            {
                ColumnWidths = widths,
                TotalWidth = (float)total,
                HorizontalOverflow = total > available + 0.5,
            };
        }

        /// <summary>
        /// A table switches to the bounded scroll window only when it cannot be rendered inline:
        /// its rendered height exceeds maxHeight, or its rendered width exceeds the available renderable width.
        /// Row/column counts alone never trigger the scroll window.
        /// </summary>
        public static bool ShouldUseScrollWindow(float inlineTableHeight, bool horizontalOverflow, TableScrollWindowTheme windowTheme)
        {
            if (windowTheme == null || !windowTheme.enabled)
            {
                return false;
            }
            if (horizontalOverflow)
            {
                return true;
            }
            return windowTheme.maxHeight > 0f && inlineTableHeight > windowTheme.maxHeight + 0.5f;
        }
    }
}
