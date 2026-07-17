using Microsoft.AspNetCore.Http.Features;
using PdfEditor.Api.Models;
using PdfEditor.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 200_000_000);
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = 200_000_000);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton<DocumentStore>();
builder.Services.AddSingleton<PdfService>();

const string FrontendCors = "FrontendCors";
builder.Services.AddCors(options =>
{
    options.AddPolicy(FrontendCors, policy =>
    {
        policy.WithOrigins("http://localhost:5173", "http://127.0.0.1:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors(FrontendCors);

var api = app.MapGroup("/api/documents");

// Upload a PDF, returns document metadata.
api.MapPost("/", async (IFormFile file, DocumentStore store, PdfService pdf) =>
{
    if (file.Length == 0) return Results.BadRequest("Empty file.");

    await using var stream = file.OpenReadStream();
    var meta = await store.CreateAsync(stream, file.FileName);
    var pageCount = pdf.GetPageCount(meta.Id);

    return Results.Ok(new DocumentSummary(meta.Id, meta.OriginalFileName, pageCount, meta.CreatedAt));
}).DisableAntiforgery();

// Document metadata.
api.MapGet("/{id:guid}", async (Guid id, DocumentStore store, PdfService pdf) =>
{
    var meta = await store.GetMetaAsync(id);
    if (meta == null) return Results.NotFound();
    var pageCount = pdf.GetPageCount(id);
    return Results.Ok(new DocumentSummary(meta.Id, meta.OriginalFileName, pageCount, meta.CreatedAt));
});

// Rendered page image.
api.MapGet("/{id:guid}/pages/{page:int}", (Guid id, int page, int? dpi, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    var png = pdf.RenderPage(id, page, dpi ?? 144);
    return Results.File(png, "image/png");
});

// Annotations.
api.MapGet("/{id:guid}/annotations", (Guid id, int? page, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    return Results.Ok(pdf.ListAnnotations(id, page));
});

api.MapPost("/{id:guid}/annotations", (Guid id, AddAnnotationRequest req, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    var dto = pdf.AddAnnotation(id, req);
    return Results.Ok(dto);
});

api.MapDelete("/{id:guid}/annotations/{annotationId}", (Guid id, string annotationId, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    var removed = pdf.DeleteAnnotation(id, annotationId);
    return removed ? Results.NoContent() : Results.NotFound();
});

// Signature stamping.
api.MapPost("/{id:guid}/signature", (Guid id, SignatureRequest req, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    pdf.StampSignature(id, req);
    return Results.NoContent();
});

// Form fields.
api.MapGet("/{id:guid}/form-fields", (Guid id, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    return Results.Ok(pdf.GetFormFields(id));
});

api.MapPost("/{id:guid}/form-fields", (Guid id, FillFormRequest req, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    pdf.FillFormFields(id, req.Values);
    return Results.NoContent();
});

// Download the working PDF.
api.MapGet("/{id:guid}/download", async (Guid id, DocumentStore store, PdfService pdf) =>
{
    var meta = await store.GetMetaAsync(id);
    if (meta == null) return Results.NotFound();
    var bytes = pdf.GetWorkingPdfBytes(id);
    return Results.File(bytes, "application/pdf", meta.OriginalFileName);
});

// Page management.
api.MapDelete("/{id:guid}/pages/{page:int}", (Guid id, int page, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    try
    {
        pdf.DeletePage(id, page);
        return Results.NoContent();
    }
    catch (InvalidOperationException ex)
    {
        return Results.Conflict(ex.Message);
    }
});

api.MapPost("/{id:guid}/pages", (Guid id, InsertPageRequest req, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    pdf.InsertBlankPage(id, req.AfterPage);
    return Results.NoContent();
});

api.MapPost("/{id:guid}/pages/{page:int}/rotate", (Guid id, int page, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    pdf.RotatePage(id, page);
    return Results.NoContent();
});

// Undo / redo.
api.MapGet("/{id:guid}/history-state", (Guid id, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    return Results.Ok(pdf.GetHistoryState(id));
});

api.MapPost("/{id:guid}/undo", (Guid id, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    var state = pdf.Undo(id);
    return state == null ? Results.Conflict("Nothing to undo.") : Results.Ok(state);
});

api.MapPost("/{id:guid}/redo", (Guid id, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    var state = pdf.Redo(id);
    return state == null ? Results.Conflict("Nothing to redo.") : Results.Ok(state);
});

// In-place text editing.
api.MapGet("/{id:guid}/pages/{page:int}/text", (Guid id, int page, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    return Results.Ok(pdf.GetTextBlocks(id, page));
});

api.MapPost("/{id:guid}/edit-text", (Guid id, EditTextRegionRequest req, DocumentStore store, PdfService pdf) =>
{
    if (!store.Exists(id)) return Results.NotFound();
    pdf.EditTextRegion(id, req);
    return Results.NoContent();
});

app.Run();
