namespace PdfEditor.UI.Models;

public record FormFieldDto(string Name, string Type, string? Value, List<string>? Options);

public record FillFormRequest(Dictionary<string, string> Values);
