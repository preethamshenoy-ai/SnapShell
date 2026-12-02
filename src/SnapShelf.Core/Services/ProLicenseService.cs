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
    public const string AppStoreId = "9NZLWXRQ8WMB";
    public const string ProAddOnStoreId = "9MWKBQ8GPK5B";
    public const string ProAddOnPriceLabel = "$2.99";

    private readonly AppSettings _settings;
    private bool _storeLicenseOwned;

    public ProLicenseService(AppSettings settings)
    {
        _settings = settings;
    }

    public bool IsProUnlocked =>
#if DEBUG
        _storeLicenseOwned || _settings.DeveloperProPreviewUnlocked;
#else
        _storeLicenseOwned;
#endif

    public bool IsDeveloperPreviewAvailable =>
#if DEBUG
        true;
#else
        false;
#endif

    public string LocalizedPriceLabel { get; private set; } = ProAddOnPriceLabel;

    public event Action? LicenseChanged;

    public async Task RefreshAsync()
    {
        try
        {
            StoreContext context = StoreContext.GetDefault();
            StoreAppLicense license = await context.GetAppLicenseAsync();

            // AddOnLicenses is keyed by SKU Store ID ("9MWKBQ8GPK5B/000N"), not the product Store ID,
            // so an exact lookup on ProAddOnStoreId never matches and a paid Pro unlock would be lost
            // on the next launch. Match on the product prefix instead.
            bool owned = license.AddOnLicenses.Any(entry =>
                entry.Value.IsActive &&
                (IsProAddOnSku(entry.Key) || IsProAddOnSku(entry.Value.SkuStoreId)));

            try
            {
                StoreProductQueryResult products = await context.GetAssociatedStoreProductsAsync(["Durable"]);
                if (products.Products.TryGetValue(ProAddOnStoreId, out StoreProduct? proProduct) &&
                    !string.IsNullOrWhiteSpace(proProduct.Price?.FormattedPrice))
                {
                    LocalizedPriceLabel = proProduct.Price.FormattedPrice;
                }
            }
            catch
            {
                // Keep default $2.99 fallback label when offline or unpackaged
            }

            if (_storeLicenseOwned != owned)
            {
                _storeLicenseOwned = owned;
                LicenseChanged?.Invoke();
            }
        }
        catch
        {
            // Running unpackaged or offline without Store identity
        }
    }

    public async Task<ProPurchaseResult> RestorePurchasesAsync()
    {
        await RefreshAsync().ConfigureAwait(false);
        return IsProUnlocked
            ? new ProPurchaseResult(true, "SnapShelf Pro license restored!")
            : new ProPurchaseResult(false, "No active SnapShelf Pro license found on this Microsoft Account.");
    }

    public async Task<bool> RequestStoreReviewAsync(nint ownerWindowHandle)
    {
        try
        {
            StoreContext context = StoreContext.GetDefault();
            if (ownerWindowHandle != 0)
            {
                InitializeWithWindow.Initialize(context, ownerWindowHandle);
            }
            StoreRateAndReviewResult result = await context.RequestRateAndReviewAppAsync();
            return result.WasUpdated || result.Status == StoreRateAndReviewStatus.Succeeded;
        }
        catch
        {
            return false;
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
            // The Developer Pro Preview toggle only exists in DEBUG builds, so only point to it there.
            string hint = IsDeveloperPreviewAvailable
                ? "You can toggle Developer Pro Preview in Settings for local testing."
                : "Install SnapShelf from the Microsoft Store to purchase Pro.";
            return new ProPurchaseResult(
                false,
                $"Microsoft Store checkout requires MSIX Store association ({ex.GetType().Name}). {hint}");
        }
    }

    /// <summary>
    /// True when a Store ID names the Pro add-on: either the product Store ID itself or one of its
    /// SKU Store IDs, which have the form "&lt;product Store ID&gt;/&lt;4-character SKU ID&gt;".
    /// </summary>
    public static bool IsProAddOnSku(string? storeId) =>
        !string.IsNullOrEmpty(storeId) &&
        (storeId.Equals(ProAddOnStoreId, StringComparison.OrdinalIgnoreCase) ||
         storeId.StartsWith(ProAddOnStoreId + "/", StringComparison.OrdinalIgnoreCase));

    public void SetDeveloperPreviewUnlocked(bool unlocked)
    {
        _settings.DeveloperProPreviewUnlocked = unlocked;
        LicenseChanged?.Invoke();
    }

    public static (string Title, string Description) DescribeFeature(ProFeatureKind feature) => feature switch
    {
        ProFeatureKind.PdfMergeShrink => (
            "Merge or compress PDFs",
            "Combine PDFs and images, or reduce a PDF's size, without uploading sensitive documents."),
        ProFeatureKind.ImageConvertExifStrip => (
            "Convert images privately",
            "Convert HEIC, PNG, BMP, or WebP to JPG, PNG, or WebP and remove GPS and camera metadata."),
        ProFeatureKind.WifiQrPhoneDrop => (
            "Send files to your phone",
            "Open a private, temporary download page for a phone on the same Wi-Fi—no cloud upload required."),
        ProFeatureKind.AutoCatchScreenshots => (
            "Catch screenshots automatically",
            "Place Windows and clipboard screenshots on the shelf, ready to convert, compress, or send."),
        ProFeatureKind.SmartZipPersistentShelves => (
            "Create ZIPs and project shelves",
            "Bundle scattered files into standard or AES-256 encrypted ZIPs and keep color-coded shelves across restarts."),
        _ => ("SnapShelf Pro", "Unlock all 5 local power engines forever for $2.99.")
    };
}
