namespace PdfEditor.UI.Models;

// Whether the document has edits to step backward/forward through.
public record HistoryStateDto(bool CanUndo, bool CanRedo);
