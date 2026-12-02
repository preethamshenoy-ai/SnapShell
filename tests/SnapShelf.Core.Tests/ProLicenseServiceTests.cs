using SnapShelf.Core.Models;
using SnapShelf.Core.Services;
using Xunit;

namespace SnapShelf.Core.Tests;

public sealed class ProLicenseServiceTests
{
    [Fact]
    public void StoreIds_AreConfiguredFromPartnerCenter()
    {
        Assert.Equal("9NZLWXRQ8WMB", ProLicenseService.AppStoreId);
        Assert.Equal("9MWKBQ8GPK5B", ProLicenseService.ProAddOnStoreId);
        Assert.NotEqual("9NSNAPSHELFPR", ProLicenseService.ProAddOnStoreId);
    }

    [Fact]
    public void IsProUnlocked_FollowsBuildConfigurationGating()
    {
        AppSettings settings = new() { DeveloperProPreviewUnlocked = true };
        ProLicenseService service = new(settings);

#if DEBUG
        Assert.True(service.IsProUnlocked);
        Assert.True(service.IsDeveloperPreviewAvailable);
#else
        Assert.False(service.IsProUnlocked);
        Assert.False(service.IsDeveloperPreviewAvailable);
#endif
    }

    // StoreAppLicense.AddOnLicenses is keyed by SKU Store ID ("<product Store ID>/<SKU ID>").
    // A paid Pro license must still be recognized on the next launch.
    [Theory]
    [InlineData("9MWKBQ8GPK5B/000N")]
    [InlineData("9MWKBQ8GPK5B/0010")]
    [InlineData("9mwkbq8gpk5b/000n")]
    [InlineData("9MWKBQ8GPK5B")]
    public void IsProAddOnSku_MatchesProductAndSkuStoreIds(string storeId)
    {
        Assert.True(ProLicenseService.IsProAddOnSku(storeId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("9NZLWXRQ8WMB/000N")]
    [InlineData("9MWKBQ8GPK5BX/000N")]
    [InlineData("9MWKBQ8GPK5")]
    public void IsProAddOnSku_RejectsOtherProducts(string? storeId)
    {
        Assert.False(ProLicenseService.IsProAddOnSku(storeId));
    }
}
