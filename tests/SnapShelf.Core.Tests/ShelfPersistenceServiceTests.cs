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


    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
