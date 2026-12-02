using SkiaSharp;
using SnapShelf.Core.Models;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace SnapShelf.Core.Services;

public sealed record ImageConvertResult(
    string SourcePath,
    string OutputPath,
    long OriginalBytes,
    long OutputBytes,
    int Width,
    int Height);

public sealed class ImageEngine
{
    public async Task<IReadOnlyList<ImageConvertResult>> ConvertBatchAsync(
        IReadOnlyList<string> inputPaths,
        string outputDirectory,
        ImageTargetFormat targetFormat,
        int quality = 85,
        bool stripExif = true,
        int? maxDimensionPx = null,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(outputDirectory);
        int clampedQuality = Math.Clamp(quality, 10, 100);
        List<ImageConvertResult> results = [];

        foreach (string inputPath in inputPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!File.Exists(inputPath)) continue;

            ImageConvertResult result = await ConvertSingleAsync(
                inputPath,
                outputDirectory,
                targetFormat,
                clampedQuality,
                stripExif,
                maxDimensionPx,
                cancellationToken).ConfigureAwait(false);

            results.Add(result);
        }

        return results;
    }

    public async Task<ImageConvertResult> ConvertSingleAsync(
        string inputPath,
        string outputDirectory,
        ImageTargetFormat targetFormat,
        int quality = 85,
        bool stripExif = true,
        int? maxDimensionPx = null,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(outputDirectory);
        long originalBytes = new FileInfo(inputPath).Length;
        using SKBitmap decoded = await DecodeWithOrientationAsync(inputPath, cancellationToken).ConfigureAwait(false);

        using SKBitmap finalBitmap = maxDimensionPx is > 0
            ? ResizeIfLarger(decoded, maxDimensionPx.Value)
            : decoded.Copy();

        string ext = targetFormat switch
        {
            ImageTargetFormat.Png => ".png",
            ImageTargetFormat.Webp => ".webp",
            _ => ".jpg"
        };

        string baseName = Path.GetFileNameWithoutExtension(inputPath);
        string suffix = stripExif ? "_clean" : "_converted";
        string outputPath = PathHelper.GetUniqueFilePath(outputDirectory, baseName + suffix, ext);

        SKEncodedImageFormat skFormat = targetFormat switch
        {
            ImageTargetFormat.Png => SKEncodedImageFormat.Png,
            ImageTargetFormat.Webp => SKEncodedImageFormat.Webp,
            _ => SKEncodedImageFormat.Jpeg
        };

        // Encoding from SKBitmap/SKImage produces a clean pixel stream with zero EXIF/GPS/IPTC/XMP segments.
        using SKImage image = SKImage.FromBitmap(finalBitmap);
        using SKData encoded = image.Encode(skFormat, quality);

        await using (FileStream outStream = new(outputPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            encoded.SaveTo(outStream);
            await outStream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        if (!stripExif && targetFormat == ImageTargetFormat.Jpg)
        {
            await PreserveExifApp1SegmentsAsync(inputPath, outputPath, cancellationToken).ConfigureAwait(false);
        }

        long outputBytes = new FileInfo(outputPath).Length;
        return new ImageConvertResult(inputPath, outputPath, originalBytes, outputBytes, finalBitmap.Width, finalBitmap.Height);
    }

    private static async Task PreserveExifApp1SegmentsAsync(
        string inputPath,
        string outputPath,
        CancellationToken cancellationToken)
    {
        byte[] source = await File.ReadAllBytesAsync(inputPath, cancellationToken).ConfigureAwait(false);
        byte[] output = await File.ReadAllBytesAsync(outputPath, cancellationToken).ConfigureAwait(false);

        if (source.Length < 4 ||
            output.Length < 4 ||
            source[0] != 0xFF ||
            source[1] != 0xD8 ||
            output[0] != 0xFF ||
            output[1] != 0xD8)
        {
            return;
        }

        List<byte[]> exifSegments = [];
        int offset = 2;
        while (offset + 4 <= source.Length && source[offset] == 0xFF)
        {
            byte marker = source[offset + 1];
            if (marker == 0xDA || marker == 0xD9)
            {
                break;
            }

            if (marker == 0xD8 || marker is >= 0xD0 and <= 0xD8)
            {
                offset += 2;
                continue;
            }

            int segmentLength = (source[offset + 2] << 8) | source[offset + 3];
            if (segmentLength < 2 || offset + 2 + segmentLength > source.Length)
            {
                break;
            }

            int segmentStart = offset;
            int segmentEnd = offset + 2 + segmentLength;
            if (marker == 0xE1 &&
                segmentLength >= 8 &&
                source.AsSpan(segmentStart + 4, 6).SequenceEqual("Exif\0\0"u8))
            {
                byte[] segmentCopy = source.AsSpan(segmentStart, segmentEnd - segmentStart).ToArray();
                NormalizeExifOrientationInApp1Segment(segmentCopy);
                exifSegments.Add(segmentCopy);
            }

            offset = segmentEnd;
        }

        if (exifSegments.Count == 0)
        {
            return;
        }

        using MemoryStream preserved = new(output.Length);
        preserved.Write(output, 0, 2);
        foreach (byte[] segment in exifSegments)
        {
            preserved.Write(segment, 0, segment.Length);
        }
        preserved.Write(output, 2, output.Length - 2);
        await File.WriteAllBytesAsync(outputPath, preserved.ToArray(), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Resets EXIF IFD0 Orientation (0x0112) to 1 (TopLeft) because decoded pixels are already upright.
    /// </summary>
    private static void NormalizeExifOrientationInApp1Segment(byte[] segment)
    {
        const int tiffStart = 10; // FF E1 + len(2) + "Exif\0\0"(6)
        if (segment.Length < tiffStart + 8) return;

        bool littleEndian = segment[tiffStart] == (byte)'I' && segment[tiffStart + 1] == (byte)'I';
        bool bigEndian = segment[tiffStart] == (byte)'M' && segment[tiffStart + 1] == (byte)'M';
        if (!littleEndian && !bigEndian) return;

        ushort magic = ReadUInt16(segment, tiffStart + 2, littleEndian);
        if (magic != 42) return;

        uint ifd0Rel = ReadUInt32(segment, tiffStart + 4, littleEndian);
        long ifd0Pos = tiffStart + (long)ifd0Rel;
        if (ifd0Pos < tiffStart || ifd0Pos + 2 > segment.Length) return;

        ushort entryCount = ReadUInt16(segment, (int)ifd0Pos, littleEndian);
        int entriesStart = (int)ifd0Pos + 2;
        for (int i = 0; i < entryCount; i++)
        {
            int entryOffset = entriesStart + i * 12;
            if (entryOffset + 12 > segment.Length) break;

            ushort tag = ReadUInt16(segment, entryOffset, littleEndian);
            if (tag == 0x0112)
            {
                ushort type = ReadUInt16(segment, entryOffset + 2, littleEndian);
                uint count = ReadUInt32(segment, entryOffset + 4, littleEndian);
                if (type == 3 && count == 1)
                {
                    WriteUInt16(segment, entryOffset + 8, 1, littleEndian);
                }
                break;
            }
        }
    }

    private static ushort ReadUInt16(byte[] buf, int offset, bool littleEndian) =>
        littleEndian
            ? (ushort)(buf[offset] | (buf[offset + 1] << 8))
            : (ushort)((buf[offset] << 8) | buf[offset + 1]);

    private static uint ReadUInt32(byte[] buf, int offset, bool littleEndian) =>
        littleEndian
            ? (uint)(buf[offset] | (buf[offset + 1] << 8) | (buf[offset + 2] << 16) | (buf[offset + 3] << 24))
            : (uint)((buf[offset] << 24) | (buf[offset + 1] << 16) | (buf[offset + 2] << 8) | buf[offset + 3]);

    private static void WriteUInt16(byte[] buf, int offset, ushort value, bool littleEndian)
    {
        if (littleEndian)
        {
            buf[offset] = (byte)(value & 0xFF);
            buf[offset + 1] = (byte)(value >> 8);
        }
        else
        {
            buf[offset] = (byte)(value >> 8);
            buf[offset + 1] = (byte)(value & 0xFF);
        }
    }

    /// <summary>
    /// Decodes an image into an upright RGBA SKBitmap, honoring EXIF orientation before metadata is discarded.
    /// Falls back to Windows Imaging Component (WIC) for HEIC/HEIF/TIFF formats.
    /// </summary>
    public static async Task<SKBitmap> DecodeWithOrientationAsync(string filePath, CancellationToken cancellationToken = default)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        if (ext is not ".heic" and not ".heif" and not ".tif" and not ".tiff")
        {
            await using FileStream stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            using SKManagedStream skStream = new(stream);
            using SKCodec? codec = SKCodec.Create(skStream);
            if (codec is not null)
            {
                SKImageInfo info = new(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
                SKBitmap raw = new(info);
                SKCodecResult res = codec.GetPixels(raw.Info, raw.GetPixels());
                if (res is SKCodecResult.Success or SKCodecResult.IncompleteInput)
                {
                    return ApplyOrientation(raw, codec.EncodedOrigin);
                }
                raw.Dispose();
            }
        }

        return await DecodeViaWicAsync(filePath).WaitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<SKBitmap> DecodeViaWicAsync(string filePath)
    {
        StorageFile storageFile = await StorageFile.GetFileFromPathAsync(filePath);
        using IRandomAccessStream fileStream = await storageFile.OpenAsync(FileAccessMode.Read);
        BitmapDecoder decoder = await BitmapDecoder.CreateAsync(fileStream);

        BitmapTransform transform = new();
        PixelDataProvider pixelData = await decoder.GetPixelDataAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            transform,
            ExifOrientationMode.RespectExifOrientation,
            ColorManagementMode.DoNotColorManage);

        byte[] bytes = pixelData.DetachPixelData();
        int width = (int)decoder.OrientedPixelWidth;
        int height = (int)decoder.OrientedPixelHeight;

        SKBitmap bitmap = new(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul));
        System.Runtime.InteropServices.Marshal.Copy(bytes, 0, bitmap.GetPixels(), bytes.Length);
        return bitmap;
    }

    private static SKBitmap ApplyOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin == SKEncodedOrigin.TopLeft)
        {
            return source;
        }

        bool swapAxes = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

        int newWidth = swapAxes ? source.Height : source.Width;
        int newHeight = swapAxes ? source.Width : source.Height;

        SKBitmap oriented = new(new SKImageInfo(newWidth, newHeight, source.ColorType, source.AlphaType));
        using SKCanvas canvas = new(oriented);

        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Scale(-1, 1, newWidth / 2f, newHeight / 2f);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.RotateDegrees(180, newWidth / 2f, newHeight / 2f);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Scale(1, -1, newWidth / 2f, newHeight / 2f);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.Translate(newWidth, 0);
                canvas.RotateDegrees(90);
                canvas.Scale(1, -1);
                canvas.Translate(0, -source.Height);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(newWidth, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.Translate(newWidth, 0);
                canvas.RotateDegrees(90);
                canvas.Scale(-1, 1);
                canvas.Translate(-source.Width, 0);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, newHeight);
                canvas.RotateDegrees(270);
                break;
        }

        canvas.DrawBitmap(source, 0, 0);
        source.Dispose();
        return oriented;
    }

    private static SKBitmap ResizeIfLarger(SKBitmap source, int maxDimension)
    {
        int longest = Math.Max(source.Width, source.Height);
        if (longest <= maxDimension)
        {
            return source.Copy();
        }

        double scale = maxDimension / (double)longest;
        int targetW = Math.Max(1, (int)Math.Round(source.Width * scale));
        int targetH = Math.Max(1, (int)Math.Round(source.Height * scale));

        SKImageInfo info = new(targetW, targetH, source.ColorType, source.AlphaType);
        return source.Resize(info, SKSamplingOptions.Default) ?? source.Copy();
    }
}

internal static class PathHelper
{
    public static string GetUniqueFilePath(string directory, string baseName, string extension)
    {
        string sanitized = string.Concat(baseName.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        if (string.IsNullOrWhiteSpace(sanitized)) sanitized = "output";

        string candidate = Path.Combine(directory, sanitized + extension);
        int counter = 1;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(directory, $"{sanitized}_{counter}{extension}");
            counter++;
        }
        return candidate;
    }
}
