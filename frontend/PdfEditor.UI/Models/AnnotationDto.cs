namespace PdfEditor.UI.Models;

// Coordinates are normalized 0..1 fractions of the page, top-left origin
// (matches how the page is measured against the rendered page image).
public record AddAnnotationRequest(
    int Page,
    string Type, // "highlight" | "freetext" | "ink" | "comment"
    double X,
    double Y,
    double Width,
    double Height,
    string? Text = null,
    string? Color = null, // hex "#RRGGBB"
    List<List<double>>? Strokes = null // ink only: each inner list is a flat [x0,y0,x1,y1,...] path, normalized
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
