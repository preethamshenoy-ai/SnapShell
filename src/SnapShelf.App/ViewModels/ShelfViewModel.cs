using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using SnapShelf.Core.Models;
using SnapShelf.Core.Services;
using Windows.UI;

namespace SnapShelf.App.ViewModels;

public sealed partial class ShelfItemViewModel : ObservableObject
{
    public ShelfItem Model { get; }

    public ShelfItemViewModel(ShelfItem model)
    {
        Model = model;
    }

    public string Id => Model.Id;
    public ShelfItemKind Kind => Model.Kind;
    public string Title => Model.Title;
    public string Value => Model.Value;
    public string FormattedSize => Model.FormattedSize;
    public bool IsLocalPath => Model.IsLocalPath;
    public bool IsImage => Model.IsImage;
    public bool IsPdf => Model.IsPdf;

    public string KindGlyph => Kind switch
    {
        ShelfItemKind.Folder => "\uE8B7",
        ShelfItemKind.Url => "\uE71B",
        ShelfItemKind.Text => "\uE8C4",
        ShelfItemKind.Screenshot => "\uE722",
        _ when IsImage => "\uEB9F",
        _ when IsPdf => "\uEA90",
        _ => "\uE8A5"
    };

    public string KindBadge => Kind switch
    {
        ShelfItemKind.Folder => "FOLDER",
        ShelfItemKind.Url => "URL",
        ShelfItemKind.Text => "TEXT",
        ShelfItemKind.Screenshot => "SHOT",
        _ => string.IsNullOrWhiteSpace(Model.Extension)
            ? "FILE"
            : Model.Extension.TrimStart('.').ToUpperInvariant()
    };
}

public sealed partial class ShelfTabViewModel : ObservableObject
{
    public ShelfCollection Model { get; }

    public ShelfTabViewModel(ShelfCollection model, bool isActive)
    {
        Model = model;
        IsActive = isActive;
    }

    public string Id => Model.Id;
    public string Name => Model.Name;
    public ShelfColor Color => Model.Color;
    public string AccentHex => ShelfCollection.GetHexAccent(Model.Color);
    public SolidColorBrush AccentBrush => new(Color switch
    {
        ShelfColor.Emerald => Windows.UI.Color.FromArgb(255, 16, 124, 16),
        ShelfColor.Amber => Windows.UI.Color.FromArgb(255, 217, 119, 6),
        ShelfColor.Rose => Windows.UI.Color.FromArgb(255, 194, 57, 179),
        ShelfColor.Violet => Windows.UI.Color.FromArgb(255, 116, 77, 169),
        ShelfColor.Slate => Windows.UI.Color.FromArgb(255, 72, 101, 129),
        _ => Windows.UI.Color.FromArgb(255, 0, 120, 212)
    });
    public int ItemCount => Model.Items.Count;

    [ObservableProperty]
    public partial bool IsActive { get; set; }
}

public sealed partial class ShelfViewModel : ObservableObject
{
    private readonly ShelfPersistenceService _persistence;
    private readonly PdfEngine _pdfEngine = new();
    private readonly ImageEngine _imageEngine = new();
    private readonly ZipEngine _zipEngine = new();
    private readonly LanShareServer _lanServer = new();
    private readonly ProLicenseService _licenseService;

    private PersistedShelfState _state;

    public ObservableCollection<ShelfTabViewModel> ShelfTabs { get; } = [];
    public ObservableCollection<ShelfItemViewModel> Items { get; } = [];

    [ObservableProperty]
    public partial bool IsProUnlocked { get; set; }

    [ObservableProperty]
    public partial bool IsPinned { get; set; }

    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = "Drag files, folders, URLs, or text here — or shake while dragging.";

    [ObservableProperty]
    public partial bool IsQrDropActive { get; set; }

    [ObservableProperty]
    public partial string QrShareUrl { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int QrDownloadCount { get; set; }

    [ObservableProperty]
    public partial byte[]? QrPngBytes { get; set; }

    public AppSettings Settings => _state.Settings;
    public ProLicenseService LicenseService => _licenseService;

    public ShelfCollection ActiveShelf =>
        _state.Shelves.FirstOrDefault(s => s.Id == _state.ActiveShelfId) ?? _state.Shelves[0];

    public ShelfViewModel(ShelfPersistenceService persistence)
    {
        _persistence = persistence;
        _state = _persistence.Load();
        _licenseService = new ProLicenseService(_state.Settings);
        IsProUnlocked = _licenseService.IsProUnlocked;
        IsPinned = _state.Settings.KeepShelfPinned;

        _licenseService.LicenseChanged += () =>
        {
            IsProUnlocked = _licenseService.IsProUnlocked;
        };

        _lanServer.DownloadCountChanged += count =>
        {
            QrDownloadCount = count;
        };

        SyncCollectionsFromState();
    }

    public async Task InitializeAsync()
    {
        await _licenseService.RefreshAsync();
        IsProUnlocked = _licenseService.IsProUnlocked;
    }

    public void SaveState() => _persistence.Save(_state);

    public void SelectShelf(string shelfId)
    {
        if (_state.Shelves.All(s => s.Id != shelfId)) return;
        _state.ActiveShelfId = shelfId;
        SaveState();
        SyncCollectionsFromState();
        StatusMessage = $"Switched to \"{ActiveShelf.Name}\" ({ActiveShelf.Items.Count} items).";
    }

    public void AddProjectShelf(string name, ShelfColor color)
    {
        string cleanName = string.IsNullOrWhiteSpace(name) ? $"Project {_state.Shelves.Count + 1}" : name.Trim();
        ShelfCollection shelf = new()
        {
            Name = cleanName,
            Color = color
        };
        _state.Shelves.Add(shelf);
        _state.ActiveShelfId = shelf.Id;
        SaveState();
        SyncCollectionsFromState();
        StatusMessage = $"Created persistent shelf \"{cleanName}\".";
    }

    public void DeleteActiveShelf()
    {
        if (_state.Shelves.Count <= 1)
        {
            ClearActiveShelfItems();
            return;
        }

        string removedName = ActiveShelf.Name;
        _state.Shelves.Remove(ActiveShelf);
        _state.ActiveShelfId = _state.Shelves[0].Id;
        SaveState();
        SyncCollectionsFromState();
        StatusMessage = $"Removed shelf \"{removedName}\".";
    }

    public bool AddPathItem(string path, bool isScreenshot = false)
    {
        ShelfItem? item = ShelfPersistenceService.CreateItemFromPath(path, isScreenshot);
        if (item is null) return false;

        if (ActiveShelf.Items.Any(existing =>
            existing.IsLocalPath &&
            string.Equals(existing.Value, item.Value, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        ActiveShelf.Items.Add(item);
        Items.Add(new ShelfItemViewModel(item));
        RefreshActiveTabBadge();
        SaveState();
        StatusMessage = isScreenshot
            ? $"Auto-caught screenshot: {item.Title}"
            : $"Staged {item.Title} ({ActiveShelf.Items.Count} on shelf)";
        return true;
    }

    public void AddUrlOrText(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText)) return;
        string trimmed = rawText.Trim();
        bool isUrl = Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) &&
                     (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

        if (ActiveShelf.Items.Any(i => !i.IsLocalPath && string.Equals(i.Value, trimmed, StringComparison.Ordinal)))
        {
            return;
        }

        ShelfItem item = new()
        {
            Kind = isUrl ? ShelfItemKind.Url : ShelfItemKind.Text,
            Title = isUrl ? uri!.Host + uri.AbsolutePath.TrimEnd('/') : TruncateTitle(trimmed, 42),
            Value = trimmed,
            SizeBytes = trimmed.Length
        };

        ActiveShelf.Items.Add(item);
        Items.Add(new ShelfItemViewModel(item));
        RefreshActiveTabBadge();
        SaveState();
        StatusMessage = isUrl ? $"Staged URL: {item.Title}" : "Staged text snippet.";
    }

    public void RemoveItem(string itemId)
    {
        ShelfItem? target = ActiveShelf.Items.FirstOrDefault(i => i.Id == itemId);
        if (target is null) return;

        ActiveShelf.Items.Remove(target);
        ShelfItemViewModel? vm = Items.FirstOrDefault(i => i.Id == itemId);
        if (vm is not null) Items.Remove(vm);

        RefreshActiveTabBadge();
        SaveState();
        StatusMessage = $"Removed {target.Title}.";
    }

    public void ClearActiveShelfItems()
    {
        ActiveShelf.Items.Clear();
        Items.Clear();
        RefreshActiveTabBadge();
        SaveState();
        StatusMessage = "Shelf cleared.";
    }

    public IReadOnlyList<string> GetExistingFilePaths() =>
        ActiveShelf.Items
            .Where(i => (i.Kind == ShelfItemKind.File || i.Kind == ShelfItemKind.Screenshot) && File.Exists(i.Value))
            .Select(i => i.Value)
            .ToList();

    public IReadOnlyList<string> GetExistingFileAndFolderPaths() =>
        ActiveShelf.Items
            .Where(i => i.IsLocalPath && (File.Exists(i.Value) || Directory.Exists(i.Value)))
            .Select(i => i.Value)
            .ToList();

    public async Task<string?> MergeOrShrinkPdfAsync(bool shrink)
    {
        List<string> eligible = ActiveShelf.Items
            .Where(i => (i.IsPdf || i.IsImage) && File.Exists(i.Value))
            .Select(i => i.Value)
            .ToList();

        if (eligible.Count == 0)
        {
            StatusMessage = "Drop at least one PDF or image file onto the shelf first.";
            return null;
        }

        IsBusy = true;
        try
        {
            string outDir = ShelfPersistenceService.ResolveOutputDirectory(Settings);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");

            if (shrink && eligible.Count == 1 && eligible[0].EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                string stem = Path.GetFileNameWithoutExtension(eligible[0]);
                string outPath = Path.Combine(outDir, $"{stem}_shrunk_{stamp}.pdf");
                PdfOperationResult res = await _pdfEngine.ShrinkAsync(eligible[0], outPath);
                AddPathItem(res.OutputPath);
                StatusMessage = $"Shrunk PDF ({res.PageCount} pg): {FormatDelta(res.InputTotalBytes, res.OutputBytes)}";
                return res.OutputPath;
            }
            else
            {
                string outPath = Path.Combine(outDir, $"SnapShelf_Merged_{stamp}.pdf");
                PdfOperationResult res = await _pdfEngine.MergeAsync(eligible, outPath, shrink);
                AddPathItem(res.OutputPath);
                StatusMessage = shrink
                    ? $"Merged & shrunk {res.PageCount} pages -> {Path.GetFileName(res.OutputPath)}"
                    : $"Merged {res.PageCount} pages -> {Path.GetFileName(res.OutputPath)}";
                return res.OutputPath;
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"PDF error: {ex.Message}";
            return null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<IReadOnlyList<ImageConvertResult>> ConvertImagesAsync(
        ImageTargetFormat format,
        int quality,
        bool stripExif,
        int? maxDimensionPx)
    {
        List<string> images = ActiveShelf.Items
            .Where(i => i.IsImage && File.Exists(i.Value))
            .Select(i => i.Value)
            .ToList();

        if (images.Count == 0)
        {
            StatusMessage = "Drop one or more images (HEIC, PNG, JPG, BMP, WebP) first.";
            return [];
        }

        IsBusy = true;
        try
        {
            string outDir = ShelfPersistenceService.ResolveOutputDirectory(Settings);
            IReadOnlyList<ImageConvertResult> results = await _imageEngine.ConvertBatchAsync(
                images,
                outDir,
                format,
                quality,
                stripExif,
                maxDimensionPx);

            long before = results.Sum(r => r.OriginalBytes);
            long after = results.Sum(r => r.OutputBytes);
            foreach (ImageConvertResult r in results)
            {
                AddPathItem(r.OutputPath);
            }

            string exifNote = stripExif ? " + EXIF/GPS stripped" : "";
            StatusMessage = $"Converted {results.Count} image(s) to {format.ToString().ToUpperInvariant()}{exifNote} ({FormatDelta(before, after)}).";
            return results;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Image convert error: {ex.Message}";
            return [];
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<string?> CreateSmartZipAsync(string? password)
    {
        IReadOnlyList<string> paths = GetExistingFileAndFolderPaths();
        if (paths.Count == 0)
        {
            StatusMessage = "Drop files or folders onto the shelf before bundling.";
            return null;
        }

        IsBusy = true;
        try
        {
            string outDir = ShelfPersistenceService.ResolveOutputDirectory(Settings);
            string safeShelf = string.Concat(ActiveShelf.Name.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
            string outZip = Path.Combine(outDir, $"{safeShelf}_{DateTime.Now:yyyyMMdd_HHmmss}.zip");

            ZipResult res = await _zipEngine.CreateZipAsync(paths, outZip, password);
            AddPathItem(res.OutputPath);
            string lockTag = res.IsEncrypted ? " (AES-256 encrypted)" : "";
            StatusMessage = $"Bundled {res.EntryCount} file(s){lockTag} -> {Path.GetFileName(res.OutputPath)}";
            return res.OutputPath;
        }
        catch (Exception ex)
        {
            StatusMessage = $"ZIP error: {ex.Message}";
            return null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<bool> StartQrDropAsync()
    {
        IReadOnlyList<string> files = GetExistingFilePaths();
        if (files.Count == 0)
        {
            StatusMessage = "Stage at least one file on the shelf for Wi-Fi QR Phone Drop.";
            return false;
        }

        IsBusy = true;
        try
        {
            string url = await _lanServer.StartAsync(files);
            QrShareUrl = url;
            QrDownloadCount = 0;
            QrPngBytes = _lanServer.GenerateQrPngBytes(10);
            IsQrDropActive = true;
            StatusMessage = $"Wi-Fi Drop active for {files.Count} file(s) at {url}";
            return true;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Wi-Fi Drop failed: {ex.Message}";
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task StopQrDropAsync()
    {
        await _lanServer.StopAsync();
        IsQrDropActive = false;
        QrShareUrl = string.Empty;
        QrPngBytes = null;
        StatusMessage = "Wi-Fi QR Drop stopped.";
    }

    public void RevealOutputFolder()
    {
        string dir = ShelfPersistenceService.ResolveOutputDirectory(Settings);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
    }

    public void SetPinned(bool pinned)
    {
        IsPinned = pinned;
        Settings.KeepShelfPinned = pinned;
        ActiveShelf.IsPinned = pinned;
        SaveState();
    }

    private void SyncCollectionsFromState()
    {
        ShelfTabs.Clear();
        foreach (ShelfCollection shelf in _state.Shelves)
        {
            ShelfTabs.Add(new ShelfTabViewModel(shelf, shelf.Id == ActiveShelf.Id));
        }

        Items.Clear();
        foreach (ShelfItem item in ActiveShelf.Items)
        {
            Items.Add(new ShelfItemViewModel(item));
        }
    }

    private void RefreshActiveTabBadge()
    {
        int idx = -1;
        for (int i = 0; i < ShelfTabs.Count; i++)
        {
            if (ShelfTabs[i].Id == ActiveShelf.Id)
            {
                idx = i;
                break;
            }
        }
        if (idx >= 0)
        {
            ShelfTabs[idx] = new ShelfTabViewModel(ActiveShelf, true);
        }
    }

    private static string TruncateTitle(string value, int maxLen) =>
        value.Length <= maxLen ? value : value[..(maxLen - 1)] + "…";

    private static string FormatDelta(long before, long after)
    {
        if (before <= 0) return $"{after / 1024.0:F1} KB";
        double pct = (1.0 - (double)after / before) * 100.0;
        return pct >= 0
            ? $"{before / 1024.0:F0} KB → {after / 1024.0:F0} KB (-{pct:F0}%)"
            : $"{before / 1024.0:F0} KB → {after / 1024.0:F0} KB";
    }
}
