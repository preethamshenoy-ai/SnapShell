using SnapShelf.Core.Models;
using Windows.Services.Store;
using WinRT.Interop;

namespace SnapShelf.Core.Services;

public sealed record ProPurchaseResult(bool Succeeded, string Message);

/// <summary>
/// Manages the $2.99 lifetime Pro durable add-on via Windows.Services.Store.StoreContext,
/// with graceful support for local unpackaged developer preview testing.
/// </summary>
public sealed class ProLicenseService
{
    // Replace with the actual Partner Center Add-on Store ID once reserved in Microsoft Partner Center.
    public const string ProAddOnStoreId = "9NSNAPSHELFPR";
    public const string ProAddOnPriceLabel = "$2.99";

    private readonly AppSettings _settings;
    private bool _storeLicenseOwned;

    public ProLicenseService(AppSettings settings)
    {
        _settings = settings;
    }

    public bool IsProUnlocked => _storeLicenseOwned || _settings.DeveloperProPreviewUnlocked;

    public event Action? LicenseChanged;

    public async Task RefreshAsync()
    {
        try
        {
            StoreContext context = StoreContext.GetDefault();
            StoreAppLicense license = await context.GetAppLicenseAsync();

            bool owned = false;
            if (license.AddOnLicenses.TryGetValue(ProAddOnStoreId, out StoreLicense? addOn) && addOn.IsActive)
            {
                owned = true;
            }

            if (_storeLicenseOwned != owned)
            {
                _storeLicenseOwned = owned;
                LicenseChanged?.Invoke();
            }
        }
        catch
        {
            // Running unpackaged or offline without Store identity; keeps DeveloperProPreviewUnlocked state intact.
        }
    }

    public async Task<ProPurchaseResult> PurchaseProAsync(nint ownerWindowHandle)
    {
        try
        {
            StoreContext context = StoreContext.GetDefault();
            if (ownerWindowHandle != 0)
            {
                InitializeWithWindow.Initialize(context, ownerWindowHandle);
            }

            StorePurchaseResult result = await context.RequestPurchaseAsync(ProAddOnStoreId);
            switch (result.Status)
            {
                case StorePurchaseStatus.Succeeded:
                case StorePurchaseStatus.AlreadyPurchased:
                    _storeLicenseOwned = true;
                    LicenseChanged?.Invoke();
                    return new ProPurchaseResult(true, "SnapShelf Pro is unlocked for life!");
                case StorePurchaseStatus.NotPurchased:
                    return new ProPurchaseResult(false, "Purchase was cancelled.");
                default:
                    return new ProPurchaseResult(false, $"Store purchase could not complete ({result.Status}).");
            }
        }
        catch (Exception ex)
        {
            return new ProPurchaseResult(
                false,
                $"Microsoft Store checkout requires MSIX Store association ({ex.GetType().Name}). You can toggle Developer Pro Preview in Settings for local testing.");
        }
    }

    public void SetDeveloperPreviewUnlocked(bool unlocked)
    {
        _settings.DeveloperProPreviewUnlocked = unlocked;
        LicenseChanged?.Invoke();
    }

    public static (string Title, string Description) DescribeFeature(ProFeatureKind feature) => feature switch
    {
        ProFeatureKind.PdfMergeShrink => (
            "1-Click Offline PDF Merge & Shrink",
            "Merge PDFs and images locally in milliseconds or shrink existing PDFs without uploading sensitive files."),
        ProFeatureKind.ImageConvertExifStrip => (
            "Batch Image Convert & EXIF Strip",
            "Convert HEIC, PNG, BMP, or WebP to compressed JPG/PNG/WebP while stripping GPS and camera EXIF metadata."),
        ProFeatureKind.WifiQrPhoneDrop => (
            "Local Wi-Fi QR Phone Drop",
            "Spin up a private local HTTP drop endpoint and QR code to pull files straight to iPhone or Android over Wi-Fi."),
        ProFeatureKind.AutoCatchScreenshots => (
            "Auto-Catch Windows Screenshots",
            "Automatically catch Win+Shift+S and clipboard screenshots onto the shelf for instant compress or QR beaming."),
        ProFeatureKind.SmartZipPersistentShelves => (
            "Smart ZIP & Persistent Project Shelves",
            "Bundle scattered files into clean or AES-256 password-protected ZIPs and keep color-coded project shelves across restarts."),
        _ => ("SnapShelf Pro", "Unlock all 5 local power engines forever for $2.99.")
    };
}
