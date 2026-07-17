using System.Collections.Concurrent;
using System.Text.Json;

namespace PdfEditor.Api.Services;

public record DocumentMeta(Guid Id, string OriginalFileName, DateTimeOffset CreatedAt);

public class DocumentStore
{
    private readonly string _root;

    // In-memory undo/redo stacks, keyed by document id. A document's whole
    // editing session lives within one backend process lifetime (a fresh
    // upload always gets a fresh id), so this doesn't need to survive restarts.
    private readonly ConcurrentDictionary<Guid, History> _history = new();

    private sealed class History
    {
        public readonly List<byte[]> Snapshots = new();
        public int Index = -1;
    }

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

        var history = new History();
        history.Snapshots.Add(await File.ReadAllBytesAsync(WorkingPath(id)));
        history.Index = 0;
        _history[id] = history;

        return meta;
    }

    // Records the working PDF's current bytes as the new latest state,
    // discarding any redo states beyond the point being edited from.
    public void PushSnapshot(Guid id, byte[] workingPdfBytes)
    {
        var history = _history.GetOrAdd(id, _ => new History());
        if (history.Index < history.Snapshots.Count - 1)
        {
            history.Snapshots.RemoveRange(history.Index + 1, history.Snapshots.Count - history.Index - 1);
        }
        history.Snapshots.Add(workingPdfBytes);
        history.Index = history.Snapshots.Count - 1;
    }

    public bool CanUndo(Guid id) => _history.TryGetValue(id, out var h) && h.Index > 0;
    public bool CanRedo(Guid id) => _history.TryGetValue(id, out var h) && h.Index < h.Snapshots.Count - 1;

    public byte[]? Undo(Guid id)
    {
        if (!_history.TryGetValue(id, out var h) || h.Index <= 0) return null;
        h.Index--;
        return h.Snapshots[h.Index];
    }

    public byte[]? Redo(Guid id)
    {
        if (!_history.TryGetValue(id, out var h) || h.Index >= h.Snapshots.Count - 1) return null;
        h.Index++;
        return h.Snapshots[h.Index];
    }

    public async Task<DocumentMeta?> GetMetaAsync(Guid id)
    {
        var path = MetaPath(id);
        if (!File.Exists(path)) return null;
        var json = await File.ReadAllTextAsync(path);
        return JsonSerializer.Deserialize<DocumentMeta>(json);
    }
}
