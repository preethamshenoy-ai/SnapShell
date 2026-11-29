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
}
