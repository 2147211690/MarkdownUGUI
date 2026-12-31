using TMPro;

/// <summary>
/// Multi-line TMP input field that keeps line breaks when pasting Markdown text.
/// Clipboard text on Windows uses CRLF, and some clipboard sources use bare CR; normalize both to LF
/// before TMP appends it so every pasted line survives as a Markdown line break.
/// </summary>
public sealed class MarkdownInputField : TMP_InputField
{
    protected override void Append(string input)
    {
        if (string.IsNullOrEmpty(input))
        {
            return;
        }
        if (lineType != LineType.MultiLineNewline)
        {
            lineType = LineType.MultiLineNewline;
        }
        base.Append(input.Replace("\r\n", "\n").Replace('\r', '\n'));
    }
}
