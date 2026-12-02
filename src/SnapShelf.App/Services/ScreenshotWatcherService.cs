using System.Security.Cryptography;
using SnapShelf.Core.Models;
using SnapShelf.Core.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace SnapShelf.App.Services;

/// <summary>
/// Auto-catches Windows screenshots from the clipboard (Win+Shift+S / PrintScreen)
/// and from the user's Pictures\Screenshots folder with zero-CPU OS notifications.
/// </summary>
public sealed class ScreenshotWatcherService : IDisposable
{
    private readonly AppSettings _settings;
    private readonly string _captureDirectory;
    private FileSystemWatcher? _folderWatcher;
    private string _lastClipboardHash = string.Empty;
    private DateTimeOffset _lastCaptureUtc = DateTimeOffset.MinValue;

    public event Action<ShelfItem>? ScreenshotCaptured;

    public ScreenshotWatcherService(AppSettings settings)
    {
        _settings = settings;
        _captureDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SnapShelf",
            "Captures");
        Directory.CreateDirectory(_captureDirectory);
    }

    public void StartFolderWatcher()
    {
        if (_folderWatcher is not null) return;

        string screenshotsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            "Screenshots");

        if (!Directory.Exists(screenshotsDir)) return;

        _folderWatcher = new FileSystemWatcher(screenshotsDir)
        {
            Filter = "*.png",
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime,
            EnableRaisingEvents = true
        };
        _folderWatcher.Created += OnScreenshotFileCreated;
    }

    public void StopFolderWatcher()
    {
        if (_folderWatcher is null) return;
        _folderWatcher.EnableRaisingEvents = false;
        _folderWatcher.Created -= OnScreenshotFileCreated;
        _folderWatcher.Dispose();
        _folderWatcher = null;
    }

    private async void OnScreenshotFileCreated(object sender, FileSystemEventArgs e)
    {
        if (!_settings.AutoCatchScreenshotsEnabled || !_settings.WatchScreenshotsFolder) return;

        try
        {
            // Give Snipping Tool a brief moment to finish flushing the PNG
            await Task.Delay(350).ConfigureAwait(false);
            if (!File.Exists(e.FullPath)) return;

            ShelfItem? item = ShelfPersistenceService.CreateItemFromPath(e.FullPath, isScreenshot: true);
            if (item is not null)
            {
                _lastCaptureUtc = DateTimeOffset.UtcNow;
                ScreenshotCaptured?.Invoke(item);
            }
        }
        catch
        {
            // Ignore transient file lock or read issues
        }
    }

    public async Task TryCaptureClipboardBitmapAsync()
    {
        if (!_settings.AutoCatchScreenshotsEnabled || !_settings.WatchClipboardScreenshots) return;
        if ((DateTimeOffset.UtcNow - _lastCaptureUtc).TotalMilliseconds < 600) return;

        try
        {
            DataPackageView content = Clipboard.GetContent();
            if (!content.Contains(StandardDataFormats.Bitmap)) return;

            // Skip if clipboard also contains file paths (e.g. user copied a file in Explorer)
            if (content.Contains(StandardDataFormats.StorageItems)) return;

            RandomAccessStreamReference bitmapRef = await content.GetBitmapAsync();
            using IRandomAccessStreamWithContentType stream = await bitmapRef.OpenReadAsync();
            BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream);

            // Ignore tiny icons; real screenshots are larger
            if (decoder.PixelWidth < 64 || decoder.PixelHeight < 64) return;

            PixelDataProvider pixels = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                new BitmapTransform(),
                ExifOrientationMode.RespectExifOrientation,
                ColorManagementMode.DoNotColorManage);

            byte[] rawBytes = pixels.DetachPixelData();
            string hash = Convert.ToHexString(SHA256.HashData(rawBytes.AsSpan(0, Math.Min(rawBytes.Length, 16384))));
            if (hash == _lastClipboardHash) return;
            _lastClipboardHash = hash;

            string fileName = $"Screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            string destPath = Path.Combine(_captureDirectory, fileName);

            using FileStream fs = new(destPath, FileMode.Create, FileAccess.Write, FileShare.None);
            using IRandomAccessStream outStream = fs.AsRandomAccessStream();
            BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, outStream);
            encoder.SetPixelData(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                decoder.PixelWidth,
                decoder.PixelHeight,
                decoder.DpiX,
                decoder.DpiY,
                rawBytes);
            await encoder.FlushAsync();

            ShelfItem? item = ShelfPersistenceService.CreateItemFromPath(destPath, isScreenshot: true);
            if (item is not null)
            {
                _lastCaptureUtc = DateTimeOffset.UtcNow;
                ScreenshotCaptured?.Invoke(item);
            }
        }
        catch
        {
            // Clipboard access can transiently fail when another process holds it open
        }
    }

    public void Dispose()
    {
        StopFolderWatcher();
    }
}
