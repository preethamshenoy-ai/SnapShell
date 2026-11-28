using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using SkiaSharp;
using SnapShelf.Core.Services;
using Xunit;

namespace SnapShelf.Core.Tests;

public sealed class PdfEngineTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"snapshelf_pdf_{Guid.NewGuid():N}");

    public PdfEngineTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task MergeAsync_CombinesPdfsAndImagesIntoSinglePdf()
    {
        string pdf1 = CreateSamplePdf(Path.Combine(_tempDir, "doc1.pdf"), 2);
        string img1 = CreateSamplePng(Path.Combine(_tempDir, "scan.png"), 600, 400);
        string outPdf = Path.Combine(_tempDir, "merged.pdf");

        PdfEngine engine = new();
        PdfOperationResult result = await engine.MergeAsync([pdf1, img1], outPdf, shrink: false);

        Assert.True(File.Exists(outPdf));
        Assert.Equal(3, result.PageCount);

        using PdfDocument reopened = PdfReader.Open(outPdf, PdfDocumentOpenMode.Import);
        Assert.Equal(3, reopened.PageCount);
    }

    [Fact]
    public async Task ShrinkAsync_ReducesSizeOfImageHeavyPdf()
    {
        string largeImg = CreateNoisyPhotoJpeg(Path.Combine(_tempDir, "photo.jpg"), 2400, 1800, 98);
        string sourcePdf = Path.Combine(_tempDir, "heavy.pdf");
        string shrunkPdf = Path.Combine(_tempDir, "shrunk.pdf");

        PdfEngine engine = new();
        await engine.MergeAsync([largeImg], sourcePdf, shrink: false);
        PdfOperationResult shrunk = await engine.ShrinkAsync(sourcePdf, shrunkPdf, imageQuality: 55, maxImageDimensionPx: 1000);

        Assert.Equal(1, shrunk.PageCount);
        Assert.True(shrunk.OutputBytes < shrunk.InputTotalBytes,
            $"Expected shrunk PDF ({shrunk.OutputBytes}) < original ({shrunk.InputTotalBytes})");
    }

    private static string CreateSamplePdf(string path, int pages)
    {
        using PdfDocument doc = new();
        for (int i = 0; i < pages; i++)
        {
            PdfPage page = doc.AddPage();
            using XGraphics gfx = XGraphics.FromPdfPage(page);
            gfx.DrawRectangle(XBrushes.SteelBlue, 20, 20, 200, 100);
        }
        doc.Save(path);
        return path;
    }

    private static string CreateSamplePng(string path, int w, int h)
    {
        using SKBitmap bmp = new(w, h);
        using SKCanvas canvas = new(bmp);
        canvas.Clear(SKColors.Coral);
        using SKImage img = SKImage.FromBitmap(bmp);
        using SKData data = img.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    private static string CreateNoisyPhotoJpeg(string path, int w, int h, int quality)
    {
        using SKBitmap bmp = new(w, h);
        Random rng = new(42);
        using SKCanvas canvas = new(bmp);
        canvas.Clear(SKColors.DarkSlateBlue);
        using SKPaint paint = new();
        for (int i = 0; i < 600; i++)
        {
            paint.Color = new SKColor((byte)rng.Next(256), (byte)rng.Next(256), (byte)rng.Next(256));
            canvas.DrawCircle(rng.Next(w), rng.Next(h), rng.Next(10, 60), paint);
        }
        using SKImage img = SKImage.FromBitmap(bmp);
        using SKData data = img.Encode(SKEncodedImageFormat.Jpeg, quality);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
