using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PdfEditor.UI.Models;

namespace PdfEditor.UI.Services;

// Thin wrapper around the /api/documents endpoints. Mirrors the previous
// frontend/src/api.ts one-to-one; HttpClient.BaseAddress plays the role BASE did there.
public class ApiClient(HttpClient http)
{
    public async Task<DocumentSummary> UploadDocumentAsync(Stream fileStream, string fileName, string contentType)
    {
        using var content = new MultipartFormDataContent();
        using var fileContent = new StreamContent(fileStream);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrEmpty(contentType) ? "application/pdf" : contentType);
        content.Add(fileContent, "file", fileName);

        var res = await http.PostAsync(string.Empty, content);
        return await UnwrapAsync<DocumentSummary>(res);
    }

    public string PageImageUrl(Guid id, int page, int dpi = 144, int cacheBust = 0)
        => $"{http.BaseAddress}{id}/pages/{page}?dpi={dpi}&_={cacheBust}";

    public async Task<List<AnnotationDto>> ListAnnotationsAsync(Guid id, int? page = null)
    {
        var qs = page.HasValue ? $"?page={page}" : "";
        var res = await http.GetAsync($"{id}/annotations{qs}");
        return await UnwrapAsync<List<AnnotationDto>>(res) ?? [];
    }

    public async Task<AnnotationDto> AddAnnotationAsync(Guid id, AddAnnotationRequest req)
    {
        var res = await http.PostAsJsonAsync($"{id}/annotations", req);
        return await UnwrapAsync<AnnotationDto>(res);
    }

    public async Task DeleteAnnotationAsync(Guid id, string annotationId)
    {
        var res = await http.DeleteAsync($"{id}/annotations/{annotationId}");
        EnsureSuccess(res);
    }

    public async Task StampSignatureAsync(Guid id, SignatureRequest req)
    {
        var res = await http.PostAsJsonAsync($"{id}/signature", req);
        EnsureSuccess(res);
    }

    public async Task<List<FormFieldDto>> GetFormFieldsAsync(Guid id)
    {
        var res = await http.GetAsync($"{id}/form-fields");
        return await UnwrapAsync<List<FormFieldDto>>(res) ?? [];
    }

    public async Task FillFormFieldsAsync(Guid id, Dictionary<string, string> values)
    {
        var res = await http.PostAsJsonAsync($"{id}/form-fields", new FillFormRequest(values));
        EnsureSuccess(res);
    }

    public string DownloadUrl(Guid id) => $"{http.BaseAddress}{id}/download";

    public async Task<List<TextBlockDto>> GetTextBlocksAsync(Guid id, int page)
    {
        var res = await http.GetAsync($"{id}/pages/{page}/text");
        return await UnwrapAsync<List<TextBlockDto>>(res) ?? [];
    }

    public async Task EditTextRegionAsync(Guid id, int page, List<NormRect> erase, NormRect target, string newText)
    {
        var res = await http.PostAsJsonAsync($"{id}/edit-text", new EditTextRegionRequest(page, erase, target, newText));
        EnsureSuccess(res);
    }

    public async Task<HistoryStateDto> GetHistoryStateAsync(Guid id)
    {
        var res = await http.GetAsync($"{id}/history-state");
        return await UnwrapAsync<HistoryStateDto>(res);
    }

    public async Task<HistoryStateDto?> UndoAsync(Guid id)
    {
        var res = await http.PostAsync($"{id}/undo", null);
        if (res.StatusCode == HttpStatusCode.Conflict) return null;
        return await UnwrapAsync<HistoryStateDto>(res);
    }

    public async Task<HistoryStateDto?> RedoAsync(Guid id)
    {
        var res = await http.PostAsync($"{id}/redo", null);
        if (res.StatusCode == HttpStatusCode.Conflict) return null;
        return await UnwrapAsync<HistoryStateDto>(res);
    }

    public async Task<DocumentSummary> GetDocumentAsync(Guid id)
    {
        var res = await http.GetAsync($"{id}");
        return await UnwrapAsync<DocumentSummary>(res);
    }

    // Returns false (instead of throwing) when asked to delete the only remaining page.
    public async Task<bool> DeletePageAsync(Guid id, int page)
    {
        var res = await http.DeleteAsync($"{id}/pages/{page}");
        if (res.StatusCode == HttpStatusCode.Conflict) return false;
        EnsureSuccess(res);
        return true;
    }

    public async Task InsertBlankPageAsync(Guid id, int afterPage)
    {
        var res = await http.PostAsJsonAsync($"{id}/pages", new InsertPageRequest(afterPage));
        EnsureSuccess(res);
    }

    public async Task RotatePageAsync(Guid id, int page)
    {
        var res = await http.PostAsync($"{id}/pages/{page}/rotate", null);
        EnsureSuccess(res);
    }

    private static async Task<T> UnwrapAsync<T>(HttpResponseMessage res)
    {
        EnsureSuccess(res);
        if (res.StatusCode == HttpStatusCode.NoContent) return default!;
        return (await res.Content.ReadFromJsonAsync<T>())!;
    }

    private static void EnsureSuccess(HttpResponseMessage res)
    {
        if (!res.IsSuccessStatusCode)
            throw new HttpRequestException($"Request failed: {(int)res.StatusCode} {res.ReasonPhrase}");
    }
}
