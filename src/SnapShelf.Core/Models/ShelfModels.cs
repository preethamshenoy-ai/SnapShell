using System.Text.Json.Serialization;

namespace SnapShelf.Core.Models;

public enum ShelfItemKind
{
    File,
    Folder,
    Url,
    Text,
    Screenshot
}

public enum ShelfColor
{
    OceanBlue,
    Emerald,
    Amber,
    Rose,
    Violet,
    Slate
}

public enum ProFeatureKind
{
    PdfMergeShrink,
    ImageConvertExifStrip,
    WifiQrPhoneDrop,
    AutoCatchScreenshots,
    SmartZipPersistentShelves
}

public enum ShakeSensitivity
{
    Low,
    Balanced,
    High
}

public enum ImageTargetFormat
{
    Jpg,
    Png,
    Webp
}

public sealed class ShelfItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public ShelfItemKind Kind { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public DateTimeOffset AddedUtc { get; set; } = DateTimeOffset.UtcNow;

    [JsonIgnore]
    public bool IsLocalPath => Kind is ShelfItemKind.File or ShelfItemKind.Folder or ShelfItemKind.Screenshot;

    [JsonIgnore]
    public string Extension => IsLocalPath && !string.IsNullOrWhiteSpace(Value)
        ? Path.GetExtension(Value).ToLowerInvariant()
        : string.Empty;

    [JsonIgnore]
    public bool IsImage => Extension is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" or ".gif" or ".tif" or ".tiff" or ".heic" or ".heif";

    [JsonIgnore]
    public bool IsPdf => Extension == ".pdf";

    [JsonIgnore]
    public string FormattedSize
    {
        get
        {
            if (Kind == ShelfItemKind.Folder) return "Folder";
            if (Kind == ShelfItemKind.Url) return "URL";
            if (Kind == ShelfItemKind.Text) return $"{Value.Length} chars";
            if (SizeBytes < 1024) return $"{SizeBytes} B";
            if (SizeBytes < 1024 * 1024) return $"{SizeBytes / 1024.0:F1} KB";
            if (SizeBytes < 1024L * 1024 * 1024) return $"{SizeBytes / (1024.0 * 1024.0):F1} MB";
            return $"{SizeBytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
        }
    }
}

public sealed class ShelfCollection
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Quick Shelf";
    public ShelfColor Color { get; set; } = ShelfColor.OceanBlue;
    public bool IsPinned { get; set; }
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<ShelfItem> Items { get; set; } = [];

    public static string GetHexAccent(ShelfColor color) => color switch
    {
        ShelfColor.OceanBlue => "#0078D4",
        ShelfColor.Emerald => "#107C10",
        ShelfColor.Amber => "#D97706",
        ShelfColor.Rose => "#C239B3",
        ShelfColor.Violet => "#744DA9",
        ShelfColor.Slate => "#486581",
        _ => "#0078D4"
    };
}

public sealed class AppSettings
{
    public bool ShakeToPopEnabled { get; set; } = true;
    public ShakeSensitivity ShakeSensitivity { get; set; } = ShakeSensitivity.Balanced;
    public bool GlobalHotkeyEnabled { get; set; } = true;
    // Opt-in: the privacy policy promises screenshots are caught only after the user turns this on.
    public bool AutoCatchScreenshotsEnabled { get; set; }
    public bool WatchScreenshotsFolder { get; set; } = true;
    public bool WatchClipboardScreenshots { get; set; } = true;
    public ImageTargetFormat DefaultImageFormat { get; set; } = ImageTargetFormat.Jpg;
    public int DefaultImageQuality { get; set; } = 82;
    public bool StripExifByDefault { get; set; } = true;
    public string? CustomOutputDirectory { get; set; }
    // A drag target must stay above Explorer by default. Users can still unpin it explicitly.
    public bool KeepShelfPinned { get; set; } = true;
    public bool DeveloperProPreviewUnlocked { get; set; }
    public bool HasCompletedOnboarding { get; set; }
    public int CompletedActionCount { get; set; }
    public bool HasPromptedForReview { get; set; }
}

public sealed class PersistedShelfState
{
    public string ActiveShelfId { get; set; } = string.Empty;
    public List<ShelfCollection> Shelves { get; set; } = [];
    public AppSettings Settings { get; set; } = new();
}
