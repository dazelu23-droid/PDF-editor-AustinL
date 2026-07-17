namespace PdfEditor.UI.Models;

// A point normalized to the 0..1 fraction of the rendered page (top-left origin).
public record NormPoint(double X, double Y);

// getBoundingClientRect() shape, as returned by the JS interop helper.
public record JsRect(double Left, double Top, double Width, double Height);
