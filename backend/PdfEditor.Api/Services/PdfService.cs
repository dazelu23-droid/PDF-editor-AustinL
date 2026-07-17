using iText.Forms;
using iText.Forms.Fields;
using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Annot;
using iText.Kernel.Pdf.Canvas;
using iText.Kernel.Pdf.Canvas.Parser;
using iText.Kernel.Pdf.Canvas.Parser.Data;
using iText.Kernel.Pdf.Canvas.Parser.Listener;
using iText.Kernel.Pdf.Xobject;
using iText.IO.Font.Constants;
using iText.IO.Image;
using PdfEditor.Api.Models;
using PDFtoImage;

namespace PdfEditor.Api.Services;

public class PdfService
{
    private readonly DocumentStore _store;

    public PdfService(DocumentStore store)
    {
        _store = store;
    }

    // ---------- reading ----------

    public int GetPageCount(Guid id)
    {
        using var pdfDoc = new PdfDocument(new PdfReader(_store.WorkingPath(id)));
        return pdfDoc.GetNumberOfPages();
    }

    public byte[] RenderPage(Guid id, int page, int dpi)
    {
        var bytes = File.ReadAllBytes(_store.WorkingPath(id));
        var options = new RenderOptions
        {
            Dpi = dpi,
            WithAnnotations = true,
            WithFormFill = true,
        };
        using var bitmap = Conversion.ToImage(bytes, page - 1, options: options);
        using var ms = new MemoryStream();
        using (var data = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100))
        {
            data.SaveTo(ms);
        }
        return ms.ToArray();
    }

    // ---------- annotations ----------

    public AnnotationDto AddAnnotation(Guid id, AddAnnotationRequest req)
    {
        var annotationId = Guid.NewGuid().ToString("N");
        Mutate(id, pdfDoc =>
        {
            var page = pdfDoc.GetPage(req.Page);
            var pageSize = page.GetPageSize();

            var rect = ToPdfRect(pageSize, req.X, req.Y, req.Width, req.Height);
            var color = ParseColor(req.Color) ?? ColorConstants.YELLOW;

            PdfAnnotation annot = req.Type switch
            {
                "highlight" => BuildTextMarkup(rect, color, PdfName.Highlight),
                "underline" => BuildTextMarkup(rect, color, PdfName.Underline),
                "strikethrough" => BuildTextMarkup(rect, color, PdfName.StrikeOut),
                "freetext" => BuildFreeText(pdfDoc, rect, req.Text ?? "", color),
                "ink" => BuildInk(pdfDoc, rect, pageSize, req.Strokes, color),
                "comment" => BuildComment(rect, req.Text ?? "", color),
                _ => throw new ArgumentException($"Unknown annotation type '{req.Type}'"),
            };

            annot.GetPdfObject().Put(PdfName.NM, new PdfString(annotationId));
            if (req.Color != null)
            {
                annot.GetPdfObject().Put(new PdfName("PFColor"), new PdfString(req.Color));
            }

            page.AddAnnotation(annot);
        });

        return new AnnotationDto(annotationId, req.Page, req.Type, req.X, req.Y, req.Width, req.Height, req.Text, req.Color);
    }

    public List<AnnotationDto> ListAnnotations(Guid id, int? pageFilter)
    {
        var result = new List<AnnotationDto>();
        using var pdfDoc = new PdfDocument(new PdfReader(_store.WorkingPath(id)));
        var pageCount = pdfDoc.GetNumberOfPages();
        for (var p = 1; p <= pageCount; p++)
        {
            if (pageFilter.HasValue && pageFilter.Value != p) continue;
            var page = pdfDoc.GetPage(p);
            var pageSize = page.GetPageSize();
            foreach (var annot in page.GetAnnotations())
            {
                var nm = annot.GetPdfObject().GetAsString(PdfName.NM)?.GetValue();
                if (nm == null) continue;

                var type = SubtypeToType(annot.GetSubtype());
                if (type == null) continue;

                var (x, y, w, h) = FromPdfRect(pageSize, annot.GetRectangle());
                var text = annot.GetContents()?.GetValue();
                var colorStr = annot.GetPdfObject().GetAsString(new PdfName("PFColor"))?.GetValue();

                result.Add(new AnnotationDto(nm, p, type, x, y, w, h, text, colorStr));
            }
        }
        return result;
    }

    public bool DeleteAnnotation(Guid id, string annotationId)
    {
        var found = false;
        Mutate(id, pdfDoc =>
        {
            var pageCount = pdfDoc.GetNumberOfPages();
            for (var p = 1; p <= pageCount; p++)
            {
                var page = pdfDoc.GetPage(p);
                foreach (var annot in page.GetAnnotations())
                {
                    var nm = annot.GetPdfObject().GetAsString(PdfName.NM)?.GetValue();
                    if (nm == annotationId)
                    {
                        page.RemoveAnnotation(annot);
                        found = true;
                    }
                }
            }
        });
        return found;
    }

    // ---------- signature ----------

    public void StampSignature(Guid id, SignatureRequest req)
    {
        var raw = req.ImageBase64;
        var commaIdx = raw.IndexOf(',');
        if (raw.StartsWith("data:") && commaIdx >= 0)
        {
            raw = raw[(commaIdx + 1)..];
        }
        var imageBytes = Convert.FromBase64String(raw);

        Mutate(id, pdfDoc =>
        {
            var page = pdfDoc.GetPage(req.Page);
            var pageSize = page.GetPageSize();
            var rect = ToPdfRect(pageSize, req.X, req.Y, req.Width, req.Height);

            var imageData = ImageDataFactory.Create(imageBytes);
            var canvas = new PdfCanvas(page);
            canvas.AddImageFittedIntoRectangle(imageData, rect, false);
        });
    }

    // ---------- forms ----------

    public List<FormFieldDto> GetFormFields(Guid id)
    {
        var result = new List<FormFieldDto>();
        using var pdfDoc = new PdfDocument(new PdfReader(_store.WorkingPath(id)));
        var form = PdfAcroForm.GetAcroForm(pdfDoc, false);
        if (form == null) return result;

        foreach (var kv in form.GetAllFormFields())
        {
            var field = kv.Value;
            var formType = field.GetFormType();
            var typeName = formType == PdfName.Ch ? "choice"
                : formType == PdfName.Btn ? "button"
                : formType == PdfName.Sig ? "signature"
                : "text";

            string? value = null;
            try { value = field.GetValueAsString(); } catch { /* not all fields have a string value */ }

            List<string>? options = null;
            try
            {
                var optionsArr = field.GetOptions();
                if (optionsArr != null)
                {
                    options = new List<string>();
                    foreach (var item in optionsArr)
                    {
                        if (item is PdfString s) options.Add(s.GetValue());
                        else if (item is PdfArray pair && pair.Size() > 0 && pair.Get(0) is PdfString ps) options.Add(ps.GetValue());
                    }
                }
            }
            catch { /* not a choice field */ }

            result.Add(new FormFieldDto(kv.Key, typeName, value, options));
        }
        return result;
    }

    public void FillFormFields(Guid id, Dictionary<string, string> values)
    {
        Mutate(id, pdfDoc =>
        {
            var form = PdfAcroForm.GetAcroForm(pdfDoc, false);
            if (form == null) return;
            foreach (var kv in values)
            {
                var field = form.GetField(kv.Key);
                field?.SetValue(kv.Value);
            }
        });
    }

    // ---------- in-place text editing ----------

    // Extracts text from a page and returns one block per visual line, in
    // normalized top-left coordinates. Runs on the same baseline are merged
    // (sorted left-to-right) so editing operates on whole lines, not the
    // individual fragments PDFs frequently split text into.
    public List<TextBlockDto> GetTextBlocks(Guid id, int page)
    {
        using var pdfDoc = new PdfDocument(new PdfReader(_store.WorkingPath(id)));
        var pdfPage = pdfDoc.GetPage(page);
        var pageSize = pdfPage.GetPageSize();

        var strategy = new TextBlockListener(pageSize, pageSize.GetHeight());
        var parser = new PdfCanvasProcessor(strategy);
        parser.ProcessPageContent(pdfPage);

        var lines = MergeIntoLines(strategy.Blocks);

        var result = new List<TextBlockDto>();
        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            result.Add(new TextBlockDto($"tb_{page}_{i}", page, l.X, l.Y, l.Width, l.Height, l.Text));
        }
        return result;
    }

    // Groups runs into lines by baseline, then concatenates each line's runs
    // left-to-right. A space is inserted between adjacent runs only when their
    // horizontal gap is large relative to their height (a word break), so runs
    // that are merely sub-word fragments don't gain spurious spaces.
    private static List<(double X, double Y, double Width, double Height, string Text)> MergeIntoLines(
        List<(double X, double Y, double Width, double Height, string Text)> runs)
    {
        if (runs.Count == 0) return new();

        // Greedy line assignment by vertical-center proximity.
        var remaining = runs.OrderBy(r => r.Y).ThenBy(r => r.X).ToList();
        var lines = new List<List<(double X, double Y, double Width, double Height, string Text)>>();

        foreach (var r in remaining)
        {
            var cy = r.Y + r.Height / 2.0;
            var placed = false;
            foreach (var line in lines)
            {
                var first = line[0];
                var firstCy = first.Y + first.Height / 2.0;
                var tol = Math.Max(r.Height, first.Height) * 0.6;
                if (Math.Abs(cy - firstCy) <= tol)
                {
                    line.Add(r);
                    placed = true;
                    break;
                }
            }
            if (!placed) lines.Add(new() { r });
        }

        var merged = new List<(double X, double Y, double Width, double Height, string Text)>();
        foreach (var line in lines.OrderBy(l => l[0].Y))
        {
            var ordered = line.OrderBy(r => r.X).ToList();
            var sb = new System.Text.StringBuilder();
            var minX = double.MaxValue; var minY = double.MaxValue;
            var maxRX = double.MinValue; var maxBY = double.MinValue;
            for (var i = 0; i < ordered.Count; i++)
            {
                var r = ordered[i];
                if (sb.Length > 0)
                {
                    var gap = r.X - (ordered[i - 1].X + ordered[i - 1].Width);
                    var prev = ordered[i - 1];
                    var needsSpace = gap > Math.Max(r.Height, prev.Height) * 0.25
                                     && !prev.Text.EndsWith(' ') && !r.Text.StartsWith(' ');
                    if (needsSpace) sb.Append(' ');
                }
                sb.Append(r.Text);
                minX = Math.Min(minX, r.X);
                minY = Math.Min(minY, r.Y);
                maxRX = Math.Max(maxRX, r.X + r.Width);
                maxBY = Math.Max(maxBY, r.Y + r.Height);
            }
            merged.Add((minX, minY, maxRX - minX, maxBY - minY, sb.ToString()));
        }
        return merged;
    }

    // White-outs every rect in Erase, then stamps NewText (wrapped) into Target
    // at a font size derived from the erased text height. The standard
    // white-out + restamp approach, applied to a selected region.
    public void EditTextRegion(Guid id, EditTextRegionRequest req)
    {
        Mutate(id, pdfDoc =>
        {
            var page = pdfDoc.GetPage(req.Page);
            var pageSize = page.GetPageSize();
            var ph = pageSize.GetHeight();

            page.NewContentStreamBefore();
            var canvas = new PdfCanvas(page);

            var font = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

            // Font size from the tallest erased run, in points.
            var heightPts = req.Erase.Count > 0
                ? req.Erase.Max(e => e.Height) * ph
                : req.Target.Height * ph;
            var fontSize = Math.Max(6f, (float)(heightPts * 0.8));
            var lineHeight = fontSize * 1.25f;

            // White-out each original run (slightly expanded to fully cover glyphs).
            canvas.SaveState();
            canvas.SetFillColor(ColorConstants.WHITE);
            foreach (var e in req.Erase)
            {
                var r = ToPdfRect(pageSize, e.X, e.Y, e.Width, e.Height);
                canvas.Rectangle(
                    r.GetLeft() - 1f,
                    r.GetBottom() - r.GetHeight() * 0.15f,
                    r.GetWidth() + 2f,
                    r.GetHeight() * 1.3f);
            }
            canvas.Fill();
            canvas.RestoreState();

            // Stamp replacement text into the target rect, wrapped to its width.
            var target = ToPdfRect(pageSize, req.Target.X, req.Target.Y, req.Target.Width, req.Target.Height);
            var wrapWidth = target.GetWidth();
            var lines = req.NewText.Replace("\r", "").Split('\n')
                .SelectMany(line => WrapText(line.Length == 0 ? " " : line, font, fontSize, wrapWidth))
                .ToList();

            canvas.SaveState();
            canvas.SetFillColor(ColorConstants.BLACK);
            canvas.BeginText();
            canvas.SetFontAndSize(font, fontSize);
            var y = target.GetTop() - fontSize;
            foreach (var ln in lines)
            {
                canvas.MoveText(target.GetLeft(), y);
                canvas.ShowText(ln);
                canvas.MoveText(-target.GetLeft(), -y);
                y -= lineHeight;
                if (target.GetHeight() > 0 && y < target.GetBottom() - lineHeight) break;
            }
            canvas.EndText();
            canvas.RestoreState();
        });
    }

    // ---------- page management ----------

    public void DeletePage(Guid id, int page)
    {
        Mutate(id, pdfDoc =>
        {
            if (pdfDoc.GetNumberOfPages() <= 1)
            {
                throw new InvalidOperationException("Cannot delete the only page in the document.");
            }
            pdfDoc.RemovePage(page);
        });
    }

    // Inserts a blank page sized like the page it's adjacent to, immediately
    // after afterPage (afterPage 0 inserts at the very start).
    public void InsertBlankPage(Guid id, int afterPage)
    {
        Mutate(id, pdfDoc =>
        {
            var pageCount = pdfDoc.GetNumberOfPages();
            var clampedAfter = Math.Max(0, Math.Min(pageCount, afterPage));
            var referenceSize = pdfDoc.GetPage(clampedAfter == 0 ? 1 : clampedAfter).GetPageSize();
            pdfDoc.AddNewPage(clampedAfter + 1, new PageSize(referenceSize));
        });
    }

    public void RotatePage(Guid id, int page)
    {
        Mutate(id, pdfDoc =>
        {
            var pdfPage = pdfDoc.GetPage(page);
            pdfPage.SetRotation((pdfPage.GetRotation() + 90) % 360);
        });
    }

    // ---------- download ----------

    public byte[] GetWorkingPdfBytes(Guid id) => File.ReadAllBytes(_store.WorkingPath(id));

    // ---------- helpers ----------

    private void Mutate(Guid id, Action<PdfDocument> mutation)
    {
        var workingPath = _store.WorkingPath(id);
        var tempPath = workingPath + ".tmp";
        using (var reader = new PdfReader(workingPath))
        using (var writer = new PdfWriter(tempPath))
        using (var pdfDoc = new PdfDocument(reader, writer))
        {
            mutation(pdfDoc);
        }
        File.Delete(workingPath);
        File.Move(tempPath, workingPath);
        _store.PushSnapshot(id, File.ReadAllBytes(workingPath));
    }

    // ---------- undo / redo ----------

    public HistoryStateDto GetHistoryState(Guid id) => new(_store.CanUndo(id), _store.CanRedo(id));

    public HistoryStateDto? Undo(Guid id)
    {
        var bytes = _store.Undo(id);
        if (bytes == null) return null;
        File.WriteAllBytes(_store.WorkingPath(id), bytes);
        return GetHistoryState(id);
    }

    public HistoryStateDto? Redo(Guid id)
    {
        var bytes = _store.Redo(id);
        if (bytes == null) return null;
        File.WriteAllBytes(_store.WorkingPath(id), bytes);
        return GetHistoryState(id);
    }

    private static Rectangle ToPdfRect(Rectangle pageSize, double x, double y, double w, double h)
    {
        var pw = pageSize.GetWidth();
        var ph = pageSize.GetHeight();
        var left = (float)(x * pw);
        var top = (float)(y * ph);
        var width = (float)(w * pw);
        var height = (float)(h * ph);
        // normalized Y is top-down; PDF space is bottom-up.
        var bottom = ph - top - height;
        return new Rectangle(left, bottom, width, height);
    }

    private static (double x, double y, double w, double h) FromPdfRect(Rectangle pageSize, PdfArray rectArr)
    {
        var pw = pageSize.GetWidth();
        var ph = pageSize.GetHeight();
        var x0 = rectArr.GetAsNumber(0)!.FloatValue();
        var y0 = rectArr.GetAsNumber(1)!.FloatValue();
        var x1 = rectArr.GetAsNumber(2)!.FloatValue();
        var y1 = rectArr.GetAsNumber(3)!.FloatValue();
        var left = Math.Min(x0, x1);
        var right = Math.Max(x0, x1);
        var bottom = Math.Min(y0, y1);
        var top = Math.Max(y0, y1);
        var x = left / pw;
        var y = (ph - top) / ph;
        var w = (right - left) / pw;
        var h = (top - bottom) / ph;
        return (x, y, w, h);
    }

    private static Color? ParseColor(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        hex = hex.TrimStart('#');
        if (hex.Length != 6) return null;
        var r = Convert.ToInt32(hex[..2], 16) / 255f;
        var g = Convert.ToInt32(hex[2..4], 16) / 255f;
        var b = Convert.ToInt32(hex[4..6], 16) / 255f;
        return new DeviceRgb(r, g, b);
    }

    private static string? SubtypeToType(PdfName subtype)
    {
        if (subtype.Equals(PdfName.Highlight)) return "highlight";
        if (subtype.Equals(PdfName.Underline)) return "underline";
        if (subtype.Equals(PdfName.StrikeOut)) return "strikethrough";
        if (subtype.Equals(PdfName.FreeText)) return "freetext";
        if (subtype.Equals(PdfName.Ink)) return "ink";
        if (subtype.Equals(PdfName.Text)) return "comment";
        return null;
    }

    private static PdfTextMarkupAnnotation BuildTextMarkup(Rectangle rect, Color color, PdfName subtype)
    {
        var quad = new float[]
        {
            rect.GetLeft(), rect.GetTop(),
            rect.GetRight(), rect.GetTop(),
            rect.GetLeft(), rect.GetBottom(),
            rect.GetRight(), rect.GetBottom(),
        };
        var annot = new PdfTextMarkupAnnotation(rect, subtype, quad);
        annot.SetColor(color);
        return annot;
    }

    private static PdfFreeTextAnnotation BuildFreeText(PdfDocument pdfDoc, Rectangle rect, string text, Color color)
    {
        // A PdfFont gets bound to whichever PdfDocument first writes it, so it
        // must be created fresh per Mutate() call rather than cached/shared.
        var font = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

        var annot = new PdfFreeTextAnnotation(rect, new PdfString(text));
        annot.SetColor(color);
        annot.SetContents(text);

        const float fontSize = 11f;
        var w = rect.GetWidth();
        var h = rect.GetHeight();

        var appearance = new PdfFormXObject(new Rectangle(0, 0, w, h));
        var canvas = new PdfCanvas(appearance, pdfDoc);

        canvas.SaveState();
        canvas.SetFillColor(new DeviceRgb(1f, 1f, 0.92f));
        canvas.Rectangle(0, 0, w, h);
        canvas.Fill();
        canvas.SetStrokeColor(color);
        canvas.SetLineWidth(1f);
        canvas.Rectangle(0.5f, 0.5f, w - 1f, h - 1f);
        canvas.Stroke();
        canvas.RestoreState();

        canvas.SaveState();
        canvas.SetFillColor(ColorConstants.BLACK);
        canvas.BeginText();
        canvas.SetFontAndSize(font, fontSize);
        var lineHeight = fontSize * 1.2f;
        var y = h - lineHeight;
        foreach (var line in WrapText(text, font, fontSize, w - 8f))
        {
            if (y < 0) break;
            canvas.MoveText(4, y);
            canvas.ShowText(line);
            canvas.MoveText(-4, -y);
            y -= lineHeight;
        }
        canvas.EndText();
        canvas.RestoreState();

        annot.SetNormalAppearance(appearance.GetPdfObject());
        return annot;
    }

    private static IEnumerable<string> WrapText(string text, PdfFont font, float fontSize, float maxWidth)
    {
        var words = text.Split(' ');
        var line = "";
        foreach (var word in words)
        {
            var candidate = line.Length == 0 ? word : line + " " + word;
            if (font.GetWidth(candidate, fontSize) > maxWidth && line.Length > 0)
            {
                yield return line;
                line = word;
            }
            else
            {
                line = candidate;
            }
        }
        if (line.Length > 0) yield return line;
    }

    private static PdfInkAnnotation BuildInk(PdfDocument pdfDoc, Rectangle rect, Rectangle pageSize, List<List<double>>? strokes, Color color)
    {
        var pw = pageSize.GetWidth();
        var ph = pageSize.GetHeight();
        var inkList = new PdfArray();
        var localStrokes = new List<List<float>>();

        if (strokes != null)
        {
            foreach (var stroke in strokes)
            {
                var strokeArr = new PdfArray();
                var localStroke = new List<float>();
                for (var i = 0; i + 1 < stroke.Count; i += 2)
                {
                    var px = (float)(stroke[i] * pw);
                    var py = ph - (float)(stroke[i + 1] * ph);
                    strokeArr.Add(new PdfNumber(px));
                    strokeArr.Add(new PdfNumber(py));
                    localStroke.Add(px - rect.GetLeft());
                    localStroke.Add(py - rect.GetBottom());
                }
                inkList.Add(strokeArr);
                localStrokes.Add(localStroke);
            }
        }

        var annot = new PdfInkAnnotation(rect, inkList);
        annot.SetColor(color);

        var w = rect.GetWidth();
        var h = rect.GetHeight();
        var appearance = new PdfFormXObject(new Rectangle(0, 0, w, h));
        var canvas = new PdfCanvas(appearance, pdfDoc);
        canvas.SaveState();
        canvas.SetStrokeColor(color);
        canvas.SetLineWidth(2.5f);
        canvas.SetLineCapStyle(1);
        canvas.SetLineJoinStyle(1);
        foreach (var stroke in localStrokes)
        {
            if (stroke.Count < 2) continue;
            canvas.MoveTo(stroke[0], stroke[1]);
            for (var i = 2; i + 1 < stroke.Count; i += 2)
            {
                canvas.LineTo(stroke[i], stroke[i + 1]);
            }
            canvas.Stroke();
        }
        canvas.RestoreState();

        annot.SetNormalAppearance(appearance.GetPdfObject());
        return annot;
    }

    private static PdfTextAnnotation BuildComment(Rectangle rect, string text, Color color)
    {
        var annot = new PdfTextAnnotation(rect);
        annot.SetContents(text);
        annot.SetColor(color);
        annot.SetIconName(new PdfName("Comment"));
        return annot;
    }
}

// Captures text runs from a page's content stream, in normalized top-left
// coordinates. Each TextRenderInfo is one show-text operator (typically a
// word or line fragment).
internal sealed class TextBlockListener : IEventListener
{
    private readonly float _pageWidth;
    private readonly float _pageHeight;

    public TextBlockListener(iText.Kernel.Geom.Rectangle pageSize, float pageHeight)
    {
        _pageWidth = pageSize.GetWidth();
        _pageHeight = pageHeight;
    }

    public List<(double X, double Y, double Width, double Height, string Text)> Blocks { get; } = new();

    public void EventOccurred(IEventData data, EventType type)
    {
        if (type != EventType.RENDER_TEXT || data is not TextRenderInfo info) return;

        var text = info.GetText();
        if (string.IsNullOrWhiteSpace(text)) return;

        var rect = info.GetBaseline().GetBoundingRectangle();
        if (rect == null) return;

        // Expand to the visual glyph height using the ascent/descent lines so
        // the hit-target covers the actual glyphs, not just the baseline sliver.
        var ascent = info.GetAscentLine().GetStartPoint();
        var descent = info.GetDescentLine().GetStartPoint();
        var topY = ascent.Get(Vector.I2);
        var bottomY = descent.Get(Vector.I2);
        var height = Math.Abs(topY - bottomY);
        if (height < 1f) height = rect.GetHeight();

        Blocks.Add((
            rect.GetLeft() / _pageWidth,
            (_pageHeight - topY) / _pageHeight,
            rect.GetWidth() / _pageWidth,
            height / _pageHeight,
            text.Trim()));
    }

    public ICollection<EventType> GetSupportedEvents() => new[] { EventType.RENDER_TEXT };
}
