namespace PdfEditor.UI.Models;

public enum Tool
{
    Select,
    Highlight,
    Underline,
    Strikethrough,
    FreeText,
    Ink,
    Comment,
    Erase,
    Signature,
    Text,
}

public static class ToolExtensions
{
    // Lowercase display form, matching the original string-literal tool names.
    public static string ToDisplayString(this Tool tool) => tool.ToString().ToLowerInvariant();
}
