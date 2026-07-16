using System.Text.Json;

namespace PdfEditor.Api.Services;

public record DocumentMeta(Guid Id, string OriginalFileName, DateTimeOffset CreatedAt);

public class DocumentStore
{
    private readonly string _root;

    public DocumentStore(IWebHostEnvironment env)
    {
        _root = Path.Combine(env.ContentRootPath, "App_Data", "documents");
        Directory.CreateDirectory(_root);
    }

    private string RootFor(Guid id) => Path.Combine(_root, id.ToString());
    public string OriginalPath(Guid id) => Path.Combine(RootFor(id), "original.pdf");
    public string WorkingPath(Guid id) => Path.Combine(RootFor(id), "working.pdf");
    private string MetaPath(Guid id) => Path.Combine(RootFor(id), "meta.json");

    public bool Exists(Guid id) => File.Exists(WorkingPath(id));

    public async Task<DocumentMeta> CreateAsync(Stream pdfStream, string originalFileName)
    {
        var id = Guid.NewGuid();
        Directory.CreateDirectory(RootFor(id));

        await using (var fs = File.Create(OriginalPath(id)))
        {
            await pdfStream.CopyToAsync(fs);
        }
        File.Copy(OriginalPath(id), WorkingPath(id), overwrite: true);

        var meta = new DocumentMeta(id, originalFileName, DateTimeOffset.UtcNow);
        await File.WriteAllTextAsync(MetaPath(id), JsonSerializer.Serialize(meta));
        return meta;
    }

    public async Task<DocumentMeta?> GetMetaAsync(Guid id)
    {
        var path = MetaPath(id);
        if (!File.Exists(path)) return null;
        var json = await File.ReadAllTextAsync(path);
        return JsonSerializer.Deserialize<DocumentMeta>(json);
    }
}
