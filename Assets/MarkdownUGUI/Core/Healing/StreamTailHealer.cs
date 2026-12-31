using System;
using System.Collections.Generic;
using System.Text;

namespace MarkdownUGUI.Core.Healing
{
    /// <summary>
    /// Completes or removes unfinished trailing Markdown syntax for streaming prefixes.
    /// Appends only at the tail (or drops an unfinished tail fragment) so offsets of earlier nodes stay stable.
    /// </summary>
    public sealed class StreamTailHealer
    {
        public const string IncompleteLinkUrl = StreamHealOptions.IncompleteLinkUrl;
        public const string IncompleteImageUrl = StreamHealOptions.IncompleteImageUrl;

        private readonly StreamHealOptions _options;

        public StreamTailHealer(StreamHealOptions options = null)
        {
            _options = options ?? StreamHealOptions.Default;
        }

        public StreamHealOptions Options => _options;

        public string Complete(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            var result = StripSingleTrailingSpace(text);

            // Inside an unclosed fenced code block everything is code content; Markdig already renders it.
            if (HasOpenCodeFence(result))
            {
                return result;
            }

            var steps = BuildSteps();
            for (var i = 0; i < steps.Count; i++)
            {
                result = steps[i].Handle(result);
            }

            return StripSingleTrailingSpace(result);
        }

        private List<StreamHealHandler> BuildSteps()
        {
            var steps = new List<StreamHealHandler>(8);
            if (_options.HtmlTags)
            {
                steps.Add(new StreamHealHandler("htmlTags", HealHtmlTags, 10));
            }
            if (_options.Links || _options.Images)
            {
                steps.Add(new StreamHealHandler("links", text => HealLinksAndImages(_options, text), 20));
            }
            if (_options.Bold || _options.BoldItalic || _options.Italic || _options.Strikethrough)
            {
                steps.Add(new StreamHealHandler("emphasis", text => HealEmphasis(_options, text), 30));
            }
            if (_options.InlineCode)
            {
                steps.Add(new StreamHealHandler("inlineCode", HealInlineCode, 50));
            }
            if (_options.BlockMath)
            {
                steps.Add(new StreamHealHandler("blockMath", HealBlockMath, 70));
            }
            if (_options.InlineMath)
            {
                steps.Add(new StreamHealHandler("inlineMath", HealInlineMath, 75));
            }

            if (_options.CustomHandlers != null && _options.CustomHandlers.Count > 0)
            {
                for (var i = 0; i < _options.CustomHandlers.Count; i++)
                {
                    var custom = _options.CustomHandlers[i];
                    if (custom != null)
                    {
                        steps.Add(custom);
                    }
                }
            }

            // Stable insertion sort by priority, built-ins keep order ahead of equal-priority customs.
            for (var i = 1; i < steps.Count; i++)
            {
                var item = steps[i];
                var j = i - 1;
                while (j >= 0 && steps[j].Priority > item.Priority)
                {
                    steps[j + 1] = steps[j];
                    j--;
                }
                steps[j + 1] = item;
            }
            return steps;
        }

        private static string StripSingleTrailingSpace(string text)
        {
            if (text.Length > 0 && text[text.Length - 1] == ' '
                && !(text.Length > 1 && text[text.Length - 2] == ' '))
            {
                return text.Substring(0, text.Length - 1);
            }
            return text;
        }

        /// <summary>Scans fenced code blocks (``` / ~~~) line by line and reports whether one is still open.</summary>
        public static bool HasOpenCodeFence(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            var fenceChar = '\0';
            var fenceLength = 0;
            var lineStart = 0;
            var length = text.Length;
            while (lineStart <= length)
            {
                var lineEnd = text.IndexOf('\n', lineStart);
                if (lineEnd < 0)
                {
                    lineEnd = length;
                }
                var end = lineEnd;
                if (end > lineStart && text[end - 1] == '\r')
                {
                    end--;
                }

                var contentStart = SkipContainerPrefix(text, lineStart, end);
                if (fenceChar == '\0')
                {
                    if (TryFenceRun(text, contentStart, end, out var ch, out var run))
                    {
                        fenceChar = ch;
                        fenceLength = run;
                    }
                }
                else
                {
                    if (TryFenceRun(text, contentStart, end, out var ch, out var run)
                        && ch == fenceChar
                        && run >= fenceLength
                        && IsOnlyWhitespace(text, contentStart + run, end))
                    {
                        fenceChar = '\0';
                        fenceLength = 0;
                    }
                }

                if (lineEnd >= length)
                {
                    break;
                }
                lineStart = lineEnd + 1;
            }

            return fenceChar != '\0';
        }

        private static int SkipContainerPrefix(string text, int start, int end)
        {
            var i = start;
            // Up to 3 leading spaces.
            var spaces = 0;
            while (i < end && text[i] == ' ' && spaces < 3)
            {
                i++;
                spaces++;
            }
            // Blockquote markers and simple list markers.
            while (i < end)
            {
                if (text[i] == '>')
                {
                    i++;
                    if (i < end && text[i] == ' ')
                    {
                        i++;
                    }
                    continue;
                }
                break;
            }
            return i;
        }

        private static bool TryFenceRun(string text, int start, int end, out char ch, out int run)
        {
            ch = '\0';
            run = 0;
            if (start >= end)
            {
                return false;
            }
            var first = text[start];
            if (first != '`' && first != '~')
            {
                return false;
            }
            var i = start;
            while (i < end && text[i] == first)
            {
                i++;
            }
            run = i - start;
            if (run < 3)
            {
                run = 0;
                return false;
            }
            ch = first;
            return true;
        }

        private static bool IsOnlyWhitespace(string text, int start, int end)
        {
            for (var i = start; i < end; i++)
            {
                if (!char.IsWhiteSpace(text[i]))
                {
                    return false;
                }
            }
            return true;
        }

        // ---------------------------------------------------------------- code mask

        private sealed class CodeScan
        {
            public bool[] Mask;
            public int OpenStart = -1;
            public int OpenRunLength;
        }

        private static CodeScan ScanInlineCode(string text)
        {
            var mask = new bool[text.Length];
            var scan = new CodeScan { Mask = mask };

            // First mask closed fenced code blocks so inline syntax inside them is never healed.
            MarkClosedCodeFences(text, mask);

            var i = 0;
            while (i < text.Length)
            {
                if (text[i] != '`' || mask[i])
                {
                    i++;
                    continue;
                }
                var runStart = i;
                while (i < text.Length && text[i] == '`' && !mask[i])
                {
                    i++;
                }
                var runLen = i - runStart;
                var closeStart = FindBacktickRun(text, mask, i, runLen);
                if (closeStart < 0)
                {
                    // Unmatched opener: everything from the opener to the end is code content.
                    scan.OpenStart = runStart;
                    scan.OpenRunLength = runLen;
                    for (var k = runStart; k < text.Length; k++)
                    {
                        mask[k] = true;
                    }
                    break;
                }
                var closeEnd = closeStart + runLen;
                for (var k = runStart; k < closeEnd; k++)
                {
                    mask[k] = true;
                }
                i = closeEnd;
            }
            return scan;
        }

        private static void MarkClosedCodeFences(string text, bool[] mask)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            var fenceChar = '\0';
            var fenceLength = 0;
            var fenceStart = -1;
            var lineStart = 0;
            var length = text.Length;
            while (lineStart <= length)
            {
                var lineEnd = text.IndexOf('\n', lineStart);
                var nextLine = lineEnd < 0 ? length + 1 : lineEnd + 1;
                if (lineEnd < 0)
                {
                    lineEnd = length;
                }
                var end = lineEnd;
                if (end > lineStart && text[end - 1] == '\r')
                {
                    end--;
                }
                var contentStart = SkipContainerPrefix(text, lineStart, end);
                if (fenceChar == '\0')
                {
                    if (TryFenceRun(text, contentStart, end, out var ch, out var run))
                    {
                        fenceChar = ch;
                        fenceLength = run;
                        fenceStart = lineStart;
                    }
                }
                else if (TryFenceRun(text, contentStart, end, out var ch, out var run)
                         && ch == fenceChar && run >= fenceLength
                         && IsOnlyWhitespace(text, contentStart + run, end))
                {
                    for (var k = fenceStart; k < end; k++)
                    {
                        mask[k] = true;
                    }
                    fenceChar = '\0';
                    fenceLength = 0;
                    fenceStart = -1;
                }
                if (lineEnd >= length)
                {
                    break;
                }
                lineStart = nextLine;
            }
            if (fenceChar != '\0' && fenceStart >= 0)
            {
                for (var k = fenceStart; k < length; k++)
                {
                    mask[k] = true;
                }
            }
        }

        private static int FindBacktickRun(string text, bool[] mask, int from, int length)
        {
            var i = from;
            while (i < text.Length)
            {
                if (text[i] != '`' || mask[i])
                {
                    i++;
                    continue;
                }
                var start = i;
                while (i < text.Length && text[i] == '`' && !mask[i])
                {
                    i++;
                }
                if (i - start == length)
                {
                    return start;
                }
            }
            return -1;
        }

        private static string HealInlineCode(string text)
        {
            var scan = ScanInlineCode(text);
            if (scan.OpenStart < 0)
            {
                return text;
            }

            var contentStart = scan.OpenStart + scan.OpenRunLength;
            if (contentStart >= text.Length)
            {
                return text;
            }

            var onlyWhitespaceOrMarkers = true;
            for (var i = contentStart; i < text.Length; i++)
            {
                var c = text[i];
                if (!char.IsWhiteSpace(c) && c != '*' && c != '_' && c != '~')
                {
                    onlyWhitespaceOrMarkers = false;
                    break;
                }
            }
            if (onlyWhitespaceOrMarkers)
            {
                return text;
            }

            var trailingRun = 0;
            for (var i = text.Length - 1; i >= 0 && text[i] == '`'; i--)
            {
                trailingRun++;
            }
            if (trailingRun >= scan.OpenRunLength)
            {
                return text;
            }

            return text + new string('`', scan.OpenRunLength - trailingRun);
        }

        // ---------------------------------------------------------------- html tags

        private static string HealHtmlTags(string text)
        {
            var scan = ScanInlineCode(text);
            var lastOpen = -1;
            for (var i = text.Length - 1; i >= 0; i--)
            {
                if (scan.Mask[i])
                {
                    continue;
                }
                if (text[i] == '>')
                {
                    return text;
                }
                if (text[i] == '<')
                {
                    lastOpen = i;
                    break;
                }
            }
            if (lastOpen < 0)
            {
                return text;
            }

            var next = lastOpen + 1;
            if (next >= text.Length)
            {
                return text.Substring(0, lastOpen);
            }
            var first = text[next];
            if (!(char.IsLetter(first) || first == '/' || first == '!' || first == '?'))
            {
                // "a < b" or similar is not a tag.
                return text;
            }
            for (var i = next; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '"' || c == '\'' || char.IsLetterOrDigit(c) || c == '-' || c == ':'
                    || c == '/' || c == '=' || c == '_' || c == '.' || c == '#' || char.IsWhiteSpace(c))
                {
                    continue;
                }
                return text;
            }
            return text.Substring(0, lastOpen);
        }

        // ---------------------------------------------------------------- links / images

        private static string HealLinksAndImages(StreamHealOptions options, string text)
        {
            var scan = ScanInlineCode(text);

            // 1) Incomplete URL: ...](partial-url with no closing ')'
            var lastParen = LastIndexOfOutsideMask(text, "](", scan.Mask);
            if (lastParen >= 0)
            {
                var closeIndex = text.IndexOf(')', lastParen + 2);
                if (closeIndex < 0)
                {
                    var openBracket = FindMatchingOpenBracket(text, lastParen, scan.Mask);
                    if (openBracket >= 0)
                    {
                        var isImage = openBracket > 0 && text[openBracket - 1] == '!';
                        if ((isImage && options.Images) || (!isImage && options.Links))
                        {
                            var start = isImage ? openBracket - 1 : openBracket;
                            var inner = text.Substring(openBracket + 1, lastParen - openBracket - 1);
                            if (isImage)
                            {
                                return text.Substring(0, start) + "![" + inner + "](" + IncompleteImageUrl + ")";
                            }
                            if (options.LinkMode == LinkMode.TextOnly)
                            {
                                return text.Substring(0, start) + inner;
                            }
                            return text.Substring(0, start) + "[" + inner + "](" + IncompleteLinkUrl + ")";
                        }
                    }
                }
            }

            // 2) Incomplete link text: "[" or "!["
            var closeAvailable = 0;
            for (var i = text.Length - 1; i >= 0; i--)
            {
                if (scan.Mask[i])
                {
                    continue;
                }
                var c = text[i];
                if (c == ']')
                {
                    closeAvailable++;
                }
                else if (c == '[')
                {
                    if (closeAvailable > 0)
                    {
                        closeAvailable--;
                        continue;
                    }
                    var isImage = i > 0 && text[i - 1] == '!';
                    if ((isImage && options.Images) || (!isImage && options.Links))
                    {
                        var start = isImage ? i - 1 : i;
                        if (isImage)
                        {
                            var inner = text.Substring(i + 1);
                            return text.Substring(0, start) + "![" + inner + "](" + IncompleteImageUrl + ")";
                        }
                        if (options.LinkMode == LinkMode.TextOnly)
                        {
                            return text.Substring(0, start) + text.Substring(i + 1);
                        }
                        return text + "](" + IncompleteLinkUrl + ")";
                    }
                }
            }

            return text;
        }

        private static int LastIndexOfOutsideMask(string text, string token, bool[] mask)
        {
            for (var i = text.Length - token.Length; i >= 0; i--)
            {
                if (mask[i])
                {
                    continue;
                }
                var matches = true;
                for (var j = 0; j < token.Length; j++)
                {
                    if (text[i + j] != token[j] || mask[i + j])
                    {
                        matches = false;
                        break;
                    }
                }
                if (matches)
                {
                    return i;
                }
            }
            return -1;
        }

        private static int FindMatchingOpenBracket(string text, int closeParenIndex, bool[] mask)
        {
            // closeParenIndex points at ']' (of the "](" pair).
            var depth = 0;
            for (var i = closeParenIndex; i >= 0; i--)
            {
                if (mask[i])
                {
                    continue;
                }
                if (text[i] == ']')
                {
                    depth++;
                }
                else if (text[i] == '[')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return i;
                    }
                }
            }
            return -1;
        }

        // ---------------------------------------------------------------- emphasis

        private struct Delim
        {
            public char Char;
            public int Length;
        }

        private static string HealEmphasis(StreamHealOptions options, string text)
        {
            var scan = ScanInlineCode(text);
            var start = FindTrailingParagraphStart(text, scan.Mask);
            var length = text.Length;
            var stack = new List<Delim>();
            var trailingPartial = new Delim { Char = '\0', Length = 0 };
            var i = start;
            while (i < length)
            {
                var c = text[i];
                if ((c != '*' && c != '_' && c != '~') || scan.Mask[i] || IsEscaped(text, i))
                {
                    i++;
                    continue;
                }
                var runStart = i;
                while (i < length && text[i] == c && !scan.Mask[i])
                {
                    i++;
                }
                var runLen = i - runStart;
                if (c == '~' && runLen < 2)
                {
                    continue;
                }
                if (!IsAllowedDelimiter(options, c, runLen))
                {
                    continue;
                }

                var before = runStart > start ? text[runStart - 1] : '\0';
                var after = i < length ? text[i] : '\0';
                var canOpen = i < length && after != '\0' && !char.IsWhiteSpace(after);
                var canClose = runStart > start && before != '\0' && !char.IsWhiteSpace(before);
                if (c == '_' && IsWordChar(before) && IsWordChar(after))
                {
                    canOpen = false;
                    canClose = false;
                }

                var handledAsClose = false;
                if (canClose && stack.Count > 0 && stack[stack.Count - 1].Char == c)
                {
                    var remaining = runLen;
                    while (remaining > 0 && stack.Count > 0 && stack[stack.Count - 1].Char == c
                           && remaining >= stack[stack.Count - 1].Length)
                    {
                        remaining -= stack[stack.Count - 1].Length;
                        stack.RemoveAt(stack.Count - 1);
                        handledAsClose = true;
                    }
                    if (handledAsClose)
                    {
                        if (remaining > 0)
                        {
                            if (canOpen && IsAllowedDelimiter(options, c, remaining))
                            {
                                stack.Add(new Delim { Char = c, Length = remaining });
                            }
                        }
                        continue;
                    }
                    // runLen < top.Length: could be a partial closing run at the very end.
                    if (i == length)
                    {
                        trailingPartial = new Delim { Char = c, Length = runLen };
                    }
                }
                else if (canOpen)
                {
                    stack.Add(new Delim { Char = c, Length = runLen });
                }
            }

            if (stack.Count == 0)
            {
                return text;
            }

            var builder = new StringBuilder(text.Length + 8);
            builder.Append(text);

            // Complete a partial trailing closing run first.
            var topIndex = stack.Count - 1;
            if (trailingPartial.Char != '\0' && stack[topIndex].Char == trailingPartial.Char
                && trailingPartial.Length < stack[topIndex].Length)
            {
                var needed = stack[topIndex].Length - trailingPartial.Length;
                builder.Append(trailingPartial.Char, needed);
                stack.RemoveAt(topIndex);
            }

            for (var k = stack.Count - 1; k >= 0; k--)
            {
                builder.Append(stack[k].Char, stack[k].Length);
            }
            return builder.ToString();
        }

        private static bool IsAllowedDelimiter(StreamHealOptions options, char c, int runLen)
        {
            if (c == '~')
            {
                return options.Strikethrough && runLen >= 2;
            }
            if (runLen == 1)
            {
                return options.Italic;
            }
            if (runLen == 2)
            {
                return options.Bold;
            }
            return options.BoldItalic && options.Bold && options.Italic || options.BoldItalic;
        }

        private static bool IsWordChar(char c)
        {
            return char.IsLetterOrDigit(c);
        }

        private static bool IsEscaped(string text, int index)
        {
            var backslashes = 0;
            for (var i = index - 1; i >= 0 && text[i] == '\\'; i--)
            {
                backslashes++;
            }
            return (backslashes & 1) == 1;
        }

        private static int FindTrailingParagraphStart(string text, bool[] mask)
        {
            var start = 0;
            for (var i = text.Length - 2; i >= 0; i--)
            {
                if (text[i] == '\n')
                {
                    var next = i + 1;
                    if (next < text.Length && text[next] == '\r')
                    {
                        next++;
                    }
                    if (next < text.Length && text[next] == '\n')
                    {
                        start = next + 1;
                        break;
                    }
                }
            }
            // Move past any closed fenced code block that sits after the last blank line.
            var lastMaskedEnd = -1;
            var j = start;
            while (j < text.Length)
            {
                if (mask[j])
                {
                    while (j < text.Length && mask[j])
                    {
                        j++;
                    }
                    lastMaskedEnd = j;
                }
                else
                {
                    j++;
                }
            }
            if (lastMaskedEnd > start)
            {
                while (lastMaskedEnd < text.Length && text[lastMaskedEnd] != '\n')
                {
                    lastMaskedEnd++;
                }
                if (lastMaskedEnd < text.Length)
                {
                    lastMaskedEnd++;
                }
                return lastMaskedEnd;
            }
            return start;
        }

        // ---------------------------------------------------------------- math

        private static string HealBlockMath(string text)
        {
            var scan = ScanInlineCode(text);
            var count = 0;
            for (var i = 0; i + 1 < text.Length; i++)
            {
                if (scan.Mask[i] || scan.Mask[i + 1])
                {
                    continue;
                }
                if (text[i] == '$' && text[i + 1] == '$')
                {
                    count++;
                    i++;
                }
            }
            if ((count & 1) == 0)
            {
                return text;
            }
            if (text.Length > 0 && text[text.Length - 1] == '$'
                && !(text.Length > 1 && text[text.Length - 2] == '$'))
            {
                return text + "$";
            }
            return text + "$$";
        }

        private static string HealInlineMath(string text)
        {
            if (text.EndsWith("$$", StringComparison.Ordinal))
            {
                return text;
            }
            var scan = ScanInlineCode(text);
            var count = 0;
            for (var i = 0; i < text.Length; i++)
            {
                if (scan.Mask[i] || text[i] != '$')
                {
                    continue;
                }
                if (i + 1 < text.Length && text[i + 1] == '$')
                {
                    i++;
                    continue;
                }
                count++;
            }
            if ((count & 1) == 1 && !text.EndsWith("$", StringComparison.Ordinal))
            {
                return text + "$";
            }
            return text;
        }
    }
}
