using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.IO;
using SkiaSharp;

namespace SnapShelf.Core.Services;

public sealed record PdfOperationResult(
    string OutputPath,
    int PageCount,
    long InputTotalBytes,
    long OutputBytes);

public sealed class PdfEngine
{
    /// <summary>
    /// Merges PDFs and/or images into a single local PDF document.
    /// Optionally applies stream compression and image downsampling when shrink is true.
    /// </summary>
    public async Task<PdfOperationResult> MergeAsync(
        IReadOnlyList<string> inputPaths,
        string outputPdfPath,
        bool shrink = false,
        int imageQuality = 75,
        CancellationToken cancellationToken = default)
    {
        string? dir = Path.GetDirectoryName(outputPdfPath);
        if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);

        long totalInputBytes = 0;
        using PdfDocument outputDoc = new();
        ConfigureCompression(outputDoc);

        foreach (string path in inputPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!File.Exists(path)) continue;

            totalInputBytes += new FileInfo(path).Length;
            string ext = Path.GetExtension(path).ToLowerInvariant();

            if (ext == ".pdf")
            {
                using PdfDocument imported = PdfReader.Open(path, PdfDocumentOpenMode.Import);
                for (int i = 0; i < imported.PageCount; i++)
                {
                    outputDoc.AddPage(imported.Pages[i]);
                }
            }
            else if (IsSupportedImageExtension(ext))
            {
                await AddImagePageAsync(outputDoc, path, shrink ? imageQuality : 92, shrink ? 1800 : null, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        if (outputDoc.PageCount == 0)
        {
            throw new InvalidOperationException("No valid PDF or image files were provided to merge.");
        }

        if (shrink)
        {
            RecompressEmbeddedImages(outputDoc, imageQuality, 1600);
        }

        int pageCount = outputDoc.PageCount;
        outputDoc.Save(outputPdfPath);
        long outputBytes = new FileInfo(outputPdfPath).Length;
        return new PdfOperationResult(outputPdfPath, pageCount, totalInputBytes, outputBytes);
    }

    /// <summary>
    /// Compresses an existing PDF by enabling Flate stream compression and re-encoding embedded raster images.
    /// </summary>
    public Task<PdfOperationResult> ShrinkAsync(
        string inputPdfPath,
        string outputPdfPath,
        int imageQuality = 72,
        int maxImageDimensionPx = 1600,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            string? dir = Path.GetDirectoryName(outputPdfPath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);

            long inputBytes = new FileInfo(inputPdfPath).Length;
            using PdfDocument doc = PdfReader.Open(inputPdfPath, PdfDocumentOpenMode.Modify);
            ConfigureCompression(doc);
            RecompressEmbeddedImages(doc, imageQuality, maxImageDimensionPx);

            int pageCount = doc.PageCount;
            doc.Save(outputPdfPath);
            long outputBytes = new FileInfo(outputPdfPath).Length;
            return new PdfOperationResult(outputPdfPath, pageCount, inputBytes, outputBytes);
        }, cancellationToken);
    }

    private static async Task AddImagePageAsync(
        PdfDocument doc,
        string imagePath,
        int quality,
        int? maxDimension,
        CancellationToken cancellationToken)
    {
        using SKBitmap rawBitmap = await ImageEngine.DecodeWithOrientationAsync(imagePath, cancellationToken).ConfigureAwait(false);
        using SKBitmap sizedBitmap = maxDimension is > 0 && Math.Max(rawBitmap.Width, rawBitmap.Height) > maxDimension.Value
            ? ResizeBitmap(rawBitmap, maxDimension.Value)
            : rawBitmap.Copy();

        using SKImage skImage = SKImage.FromBitmap(sizedBitmap);
        using SKData encoded = skImage.Encode(SKEncodedImageFormat.Jpeg, Math.Clamp(quality, 20, 98));
        byte[] imgBytes = encoded.ToArray();
        using MemoryStream ms = new(imgBytes, 0, imgBytes.Length, writable: false, publiclyVisible: true);

        PdfPage page = doc.AddPage();
        page.Width = XUnit.FromPoint(sizedBitmap.Width * 72.0 / 96.0);
        page.Height = XUnit.FromPoint(sizedBitmap.Height * 72.0 / 96.0);

        using XGraphics gfx = XGraphics.FromPdfPage(page);
        using XImage xImg = XImage.FromStream(ms);
        gfx.DrawImage(xImg, 0, 0, page.Width.Point, page.Height.Point);
    }

    private static void ConfigureCompression(PdfDocument doc)
    {
        doc.Options.FlateEncodeMode = PdfFlateEncodeMode.BestCompression;
        doc.Options.EnableCcittCompressionForBilevelImages = true;
        doc.Options.UseFlateDecoderForJpegImages = PdfUseFlateDecoderForJpegImages.Automatic;
        doc.Options.CompressContentStreams = true;
        doc.Options.NoCompression = false;
    }

    private static void RecompressEmbeddedImages(PdfDocument doc, int quality, int maxDimensionPx)
    {
        int clampedQuality = Math.Clamp(quality, 20, 95);

        foreach (PdfPage page in doc.Pages)
        {
            PdfDictionary? resources = page.Elements.GetDictionary("/Resources");
            PdfDictionary? xObjects = resources?.Elements.GetDictionary("/XObject");
            if (xObjects is null) continue;

            foreach (string key in xObjects.Elements.Keys.ToList())
            {
                PdfDictionary? xObj = xObjects.Elements.GetDictionary(key);
                if (xObj is null) continue;

                if (xObj.Elements.GetValue("/Subtype") is not PdfName subtype || subtype.Value != "/Image") continue;

                // Skip images with soft masks / transparency masks to preserve visual fidelity
                if (xObj.Elements.ContainsKey("/SMask") || xObj.Elements.ContainsKey("/Mask")) continue;

                if (!TryExtractJpegBytes(xObj, out byte[] jpegBytes)) continue;

                try
                {
                    using SKBitmap? bmp = SKBitmap.Decode(jpegBytes);
                    if (bmp is null) continue;

                    using SKBitmap resized = Math.Max(bmp.Width, bmp.Height) > maxDimensionPx
                        ? ResizeBitmap(bmp, maxDimensionPx)
                        : bmp.Copy();

                    using SKImage img = SKImage.FromBitmap(resized);
                    using SKData reencoded = img.Encode(SKEncodedImageFormat.Jpeg, clampedQuality);
                    byte[] newBytes = reencoded.ToArray();

                    if (newBytes.Length < xObj.Stream!.Value.Length)
                    {
                        xObj.Stream.Value = newBytes;
                        xObj.Elements.SetName("/Filter", "/DCTDecode");
                        xObj.Elements.Remove("/DecodeParms");
                        xObj.Elements.SetInteger("/Width", resized.Width);
                        xObj.Elements.SetInteger("/Height", resized.Height);
                        xObj.Elements.SetInteger("/Length", newBytes.Length);
                    }
                }
                catch
                {
                    // Keep original embedded image stream if decoding fails
                }
            }
        }
    }

    private static bool TryExtractJpegBytes(PdfDictionary xObj, out byte[] jpegBytes)
    {
        jpegBytes = [];
        if (xObj.Stream?.Value is null || xObj.Stream.Value.Length < 4096) return false;

        PdfItem? filterObj = xObj.Elements.GetValue("/Filter");
        List<string> filters = [];
        if (filterObj is PdfName single)
        {
            filters.Add(single.Value);
        }
        else if (filterObj is PdfArray arr)
        {
            foreach (PdfItem item in arr.Elements)
            {
                if (item is PdfName fn) filters.Add(fn.Value);
            }
        }

        if (filters.Count == 1 && filters[0] == "/DCTDecode")
        {
            jpegBytes = xObj.Stream.Value;
            return true;
        }

        if (filters.Count == 2 && filters[0] == "/FlateDecode" && filters[1] == "/DCTDecode")
        {
            jpegBytes = PdfSharp.Pdf.Filters.Filtering.Decode(xObj.Stream.Value, "/FlateDecode") ?? [];
            return jpegBytes.Length > 0;
        }

        return false;
    }

    private static SKBitmap ResizeBitmap(SKBitmap source, int maxDimension)
    {
        int longest = Math.Max(source.Width, source.Height);
        double scale = maxDimension / (double)longest;
        int w = Math.Max(1, (int)Math.Round(source.Width * scale));
        int h = Math.Max(1, (int)Math.Round(source.Height * scale));
        return source.Resize(new SKImageInfo(w, h, source.ColorType, source.AlphaType), SKSamplingOptions.Default)
               ?? source.Copy();
    }

    private static bool IsSupportedImageExtension(string ext) =>
        ext is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" or ".gif" or ".tif" or ".tiff" or ".heic" or ".heif";
}
