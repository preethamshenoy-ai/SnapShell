using System.Text;
using SkiaSharp;
using SnapShelf.Core.Models;
using SnapShelf.Core.Services;
using Xunit;

namespace SnapShelf.Core.Tests;

public sealed class ImageEngineTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"snapshelf_img_{Guid.NewGuid():N}");

    public ImageEngineTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task ConvertBatchAsync_StripsExifAndConvertsToWebpAndJpg()
    {
        string inputWithExif = CreateJpegWithFakeExifSegment(Path.Combine(_tempDir, "camera_gps.jpg"), 800, 600);
        string outDir = Path.Combine(_tempDir, "out");

        // Verify source contains EXIF payload before conversion
        byte[] sourceBytes = await File.ReadAllBytesAsync(inputWithExif);
        Assert.Contains("Exif\0\0GPS_LAT_12_97"u8.ToArray()[0], sourceBytes);
        Assert.True(IndexOfBytes(sourceBytes, "GPS_LAT_12_97"u8.ToArray()) >= 0);

        ImageEngine engine = new();
        IReadOnlyList<ImageConvertResult> jpgResults = await engine.ConvertBatchAsync(
            [inputWithExif], outDir, ImageTargetFormat.Jpg, quality: 80, stripExif: true, maxDimensionPx: 400);

        Assert.Single(jpgResults);
        Assert.Equal(400, jpgResults[0].Width);
        Assert.Equal(300, jpgResults[0].Height);

        byte[] cleanBytes = await File.ReadAllBytesAsync(jpgResults[0].OutputPath);
        Assert.True(IndexOfBytes(cleanBytes, "GPS_LAT_12_97"u8.ToArray()) < 0);
        Assert.True(IndexOfBytes(cleanBytes, "Exif"u8.ToArray()) < 0);

        IReadOnlyList<ImageConvertResult> webpResults = await engine.ConvertBatchAsync(
            [inputWithExif], outDir, ImageTargetFormat.Webp, quality: 75, stripExif: true);
        Assert.Single(webpResults);
        Assert.EndsWith(".webp", webpResults[0].OutputPath, StringComparison.OrdinalIgnoreCase);

        using SKBitmap decoded = SKBitmap.Decode(webpResults[0].OutputPath);
        Assert.Equal(800, decoded.Width);
        Assert.Equal(600, decoded.Height);
    }

    [Fact]
    public async Task ConvertSingleAsync_PreservesExifWhenRequested()
    {
        string inputWithExif = CreateJpegWithFakeExifSegment(Path.Combine(_tempDir, "preserve_exif.jpg"), 800, 600);
        string outDir = Path.Combine(_tempDir, "preserved");

        ImageEngine engine = new();
        ImageConvertResult result = await engine.ConvertSingleAsync(
            inputWithExif,
            outDir,
            ImageTargetFormat.Jpg,
            quality: 80,
            stripExif: false,
            maxDimensionPx: 400);

        byte[] preservedBytes = await File.ReadAllBytesAsync(result.OutputPath);
        Assert.True(IndexOfBytes(preservedBytes, "GPS_LAT_12_97"u8.ToArray()) >= 0);
        Assert.True(IndexOfBytes(preservedBytes, "Exif"u8.ToArray()) >= 0);
    }

    [Fact]
    public async Task ConvertSingleAsync_PreservesExifAndResetsOrientationToTopLeft()
    {
        string inputPath = CreateJpegWithTiffOrientationExif(Path.Combine(_tempDir, "rotated_exif.jpg"), 400, 200, orientation: 6);
        string outDir = Path.Combine(_tempDir, "oriented_out");

        ImageEngine engine = new();
        ImageConvertResult result = await engine.ConvertSingleAsync(
            inputPath,
            outDir,
            ImageTargetFormat.Jpg,
            quality: 85,
            stripExif: false);

        // Decoded pixels should have swapped axes (200x400) and output EXIF orientation must be reset to TopLeft (1)
        Assert.Equal(200, result.Width);
        Assert.Equal(400, result.Height);

        using FileStream fs = File.OpenRead(result.OutputPath);
        using SKCodec codec = SKCodec.Create(fs);
        Assert.Equal(SKEncodedOrigin.TopLeft, codec.EncodedOrigin);
    }

    private static string CreateJpegWithTiffOrientationExif(string path, int w, int h, ushort orientation)
    {
        using SKBitmap bmp = new(w, h);
        using SKCanvas canvas = new(bmp);
        canvas.Clear(SKColors.Indigo);
        using SKImage img = SKImage.FromBitmap(bmp);
        byte[] rawJpeg = img.Encode(SKEncodedImageFormat.Jpeg, 92).ToArray();

        // Minimal little-endian TIFF IFD0 with Orientation (0x0112)
        byte[] exifPayload =
        [
            (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
            (byte)'I', (byte)'I', 42, 0, 8, 0, 0, 0,
            1, 0,                         // 1 IFD entry
            0x12, 0x01,                   // Tag 0x0112 (Orientation)
            3, 0,                         // Type SHORT
            1, 0, 0, 0,                   // Count 1
            (byte)(orientation & 0xFF), (byte)(orientation >> 8), 0, 0,
            0, 0, 0, 0                    // Next IFD offset
        ];
        ushort segLen = (ushort)(exifPayload.Length + 2);

        using MemoryStream ms = new();
        ms.Write(rawJpeg, 0, 2);
        ms.WriteByte(0xFF);
        ms.WriteByte(0xE1);
        ms.WriteByte((byte)(segLen >> 8));
        ms.WriteByte((byte)(segLen & 0xFF));
        ms.Write(exifPayload, 0, exifPayload.Length);
        ms.Write(rawJpeg, 2, rawJpeg.Length - 2);

        File.WriteAllBytes(path, ms.ToArray());
        return path;
    }


    private static string CreateJpegWithFakeExifSegment(string path, int w, int h)
    {
        using SKBitmap bmp = new(w, h);
        using SKCanvas canvas = new(bmp);
        canvas.Clear(SKColors.Teal);
        using SKImage img = SKImage.FromBitmap(bmp);
        byte[] rawJpeg = img.Encode(SKEncodedImageFormat.Jpeg, 95).ToArray();

        // Inject an APP1 (0xFF 0xE1) EXIF segment immediately after SOI (0xFF 0xD8)
        byte[] payload = Encoding.ASCII.GetBytes("Exif\0\0GPS_LAT_12_97_LON_77_59_CAMERA_TEST");
        ushort segLen = (ushort)(payload.Length + 2);

        using MemoryStream ms = new();
        ms.Write(rawJpeg, 0, 2); // SOI
        ms.WriteByte(0xFF);
        ms.WriteByte(0xE1);
        ms.WriteByte((byte)(segLen >> 8));
        ms.WriteByte((byte)(segLen & 0xFF));
        ms.Write(payload, 0, payload.Length);
        ms.Write(rawJpeg, 2, rawJpeg.Length - 2);

        File.WriteAllBytes(path, ms.ToArray());
        return path;
    }

    private static int IndexOfBytes(byte[] haystack, byte[] needle)
    {
        for (int i = 0; i <= haystack.Length - needle.Length; i++)
        {
            if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle))
            {
                return i;
            }
        }
        return -1;
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
