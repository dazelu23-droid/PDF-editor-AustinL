namespace PdfEditor.Api.Models;

public record DocumentSummary(Guid Id, string FileName, int PageCount, DateTimeOffset CreatedAt);

// Coordinates are normalized 0..1 fractions of the page, top-left origin
// (matches how the frontend measures against the rendered page image).
public record AddAnnotationRequest(
    int Page,
    string Type, // "highlight" | "underline" | "strikethrough" | "freetext" | "ink" | "comment"
    double X,
    double Y,
    double Width,
    double Height,
    string? Text,
    string? Color, // hex "#RRGGBB"
    List<List<double>>? Strokes // ink only: each inner list is a flat [x0,y0,x1,y1,...] path, normalized
);

public record AnnotationDto(
    string Id,
    int Page,
    string Type,
    double X,
    double Y,
    double Width,
    double Height,
    string? Text,
    string? Color
);

public record SignatureRequest(
    int Page,
    double X,
    double Y,
    double Width,
    double Height,
    string ImageBase64 // raw base64 or data: URI, PNG
);

public record FormFieldDto(string Name, string Type, string? Value, List<string>? Options);

public record FillFormRequest(Dictionary<string, string> Values);

public record TextBlockDto(string Id, int Page, double X, double Y, double Width, double Height, string Text);

public record NormRect(double X, double Y, double Width, double Height);

// Replace a region of text: white out every rect in Erase, then restamp
// NewText (wrapped) into Target at a font size derived from the erased text.
public record EditTextRegionRequest(int Page, List<NormRect> Erase, NormRect Target, string NewText);

// Whether the document has edits to step backward/forward through.
public record HistoryStateDto(bool CanUndo, bool CanRedo);

// Inserts a blank page immediately after AfterPage (0 inserts at the very start).
public record InsertPageRequest(int AfterPage);
