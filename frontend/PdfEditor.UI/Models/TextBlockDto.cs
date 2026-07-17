namespace PdfEditor.UI.Models;

public record TextBlockDto(string Id, int Page, double X, double Y, double Width, double Height, string Text);

public record NormRect(double X, double Y, double Width, double Height);

// Replace a region of text: white out every rect in Erase, then restamp
// NewText (wrapped) into Target at a font size derived from the erased text.
public record EditTextRegionRequest(int Page, List<NormRect> Erase, NormRect Target, string NewText);
