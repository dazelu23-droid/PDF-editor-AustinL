namespace PdfEditor.UI.Models;

// Inserts a blank page immediately after AfterPage (0 inserts at the very start).
public record InsertPageRequest(int AfterPage);
