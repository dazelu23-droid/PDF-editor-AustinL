using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas;
using iText.IO.Font.Constants;

// Generates a PDF where each WORD on a line is its own text-show operator —
// the "one word/letter at a time" fragmentation that real PDFs often have.
// Used to verify the editor merges words back into whole lines.

var pathArg = args.Length > 0 ? args[0] : "fragmented.pdf";
using var writer = new PdfWriter(pathArg);
using var pdfDoc = new PdfDocument(writer);
var page = pdfDoc.AddNewPage(new iText.Kernel.Geom.PageSize(612, 792));
var font = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);
var canvas = new PdfCanvas(page);

void WriteLine(string[] words, float x, float y, float fontSize, float gap)
{
    float cursor = x;
    foreach (var w in words)
    {
        canvas.BeginText();
        canvas.SetFontAndSize(font, fontSize);
        canvas.SetColor(ColorConstants.BLACK, true);
        canvas.MoveText(cursor, y);
        canvas.ShowText(w); // one Tj per word
        canvas.EndText();
        cursor += font.GetWidth(w, fontSize) + gap;
    }
}

WriteLine(new[] { "Fragmented", "Heading", "Line" }, 72, 720, 22, 6);
WriteLine(new[] { "This", "sentence", "is", "stored", "as", "separate", "word", "operators." }, 72, 680, 13, 3);
WriteLine(new[] { "Second", "line", "with", "more", "fragmented", "words." }, 72, 660, 13, 3);

pdfDoc.Close();
Console.WriteLine("wrote " + pathArg);
