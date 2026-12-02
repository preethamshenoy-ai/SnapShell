using SnapShelf.Core.Models;
using SnapShelf.Core.Services;
using Xunit;

namespace SnapShelf.Core.Tests;

public sealed class ShelfPersistenceServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"snapshelf_state_{Guid.NewGuid():N}");

    public ShelfPersistenceServiceTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void SaveAndLoad_PersistsColorCodedShelvesAndSettings()
    {
        string statePath = Path.Combine(_tempDir, "state.json");
        ShelfPersistenceService service = new(statePath);

        PersistedShelfState state = service.Load();
        Assert.Single(state.Shelves);
        Assert.True(state.Settings.KeepShelfPinned);

        ShelfCollection projectShelf = new()
        {
            Name = "Launch Kit",
            Color = ShelfColor.Emerald,
            IsPinned = true
        };
        projectShelf.Items.Add(new ShelfItem
        {
            Kind = ShelfItemKind.Url,
            Title = "github.com",
            Value = "https://github.com",
            SizeBytes = 18
        });

        state.Shelves.Add(projectShelf);
        state.ActiveShelfId = projectShelf.Id;
        state.Settings.ShakeSensitivity = ShakeSensitivity.High;
        state.Settings.DeveloperProPreviewUnlocked = true;

        service.Save(state);

        PersistedShelfState reloaded = service.Load();
        Assert.Equal(2, reloaded.Shelves.Count);
        Assert.Equal(projectShelf.Id, reloaded.ActiveShelfId);
        Assert.Equal(ShelfColor.Emerald, reloaded.Shelves[1].Color);
        Assert.Single(reloaded.Shelves[1].Items);
        Assert.Equal(ShakeSensitivity.High, reloaded.Settings.ShakeSensitivity);
        Assert.True(reloaded.Settings.DeveloperProPreviewUnlocked);
    }

    [Fact]
    public void Load_NormalizesNullShelfItems()
    {
        string statePath = Path.Combine(_tempDir, "null-items.json");
        File.WriteAllText(statePath, """
        {
          "ActiveShelfId": "quick",
          "Shelves": [
            {
              "Id": "quick",
              "Name": "Quick Shelf",
              "Color": 0,
              "Items": null
            }
          ],
          "Settings": {}
        }
        """);

        ShelfPersistenceService service = new(statePath);
        PersistedShelfState reloaded = service.Load();

        Assert.NotNull(reloaded.Shelves[0].Items);
        Assert.Empty(reloaded.Shelves[0].Items);
    }

    [Fact]
    public void Load_NewInstall_KeepsScreenshotAutoCatchOff()
    {
        // PRIVACY.md says screenshots are caught only after the user turns Auto-Catch on.
        ShelfPersistenceService service = new(Path.Combine(_tempDir, "fresh.json"));

        Assert.False(service.Load().Settings.AutoCatchScreenshotsEnabled);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
