namespace PdfEditor.UI.Models;

public record SignatureRequest(
    int Page,
    double X,
    double Y,
    double Width,
    double Height,
    string ImageBase64 // raw base64 or data: URI, PNG
);
