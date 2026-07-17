namespace PdfEditor.UI.Models;

public record DocumentSummary(Guid Id, string FileName, int PageCount, DateTimeOffset CreatedAt);
