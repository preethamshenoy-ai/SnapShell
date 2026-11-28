using System.Text.Json;
using SnapShelf.Core.Models;

namespace SnapShelf.Core.Services;

public sealed class ShelfPersistenceService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly string _stateFilePath;

    public ShelfPersistenceService(string? stateFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(stateFilePath))
        {
            _stateFilePath = stateFilePath;
        }
        else
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _stateFilePath = Path.Combine(localAppData, "SnapShelf", "state.json");
        }
    }

    public string StateFilePath => _stateFilePath;

    public PersistedShelfState Load()
    {
        try
        {
            if (File.Exists(_stateFilePath))
            {
                string json = File.ReadAllText(_stateFilePath);
                PersistedShelfState? state = JsonSerializer.Deserialize<PersistedShelfState>(json, JsonOptions);
                if (state is not null)
                {
                    Normalize(state);
                    return state;
                }
            }
        }
        catch
        {
            // Fall back to fresh default state if corrupted
        }

        PersistedShelfState fresh = CreateDefaultState();
        Save(fresh);
        return fresh;
    }

    public void Save(PersistedShelfState state)
    {
        Normalize(state);
        string? directory = Path.GetDirectoryName(_stateFilePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = _stateFilePath + ".tmp";
        string json = JsonSerializer.Serialize(state, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _stateFilePath, overwrite: true);
    }

    public static string ResolveOutputDirectory(AppSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.CustomOutputDirectory) &&
            Directory.Exists(settings.CustomOutputDirectory))
        {
            return settings.CustomOutputDirectory;
        }

        string downloads = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads",
            "SnapShelf");
        Directory.CreateDirectory(downloads);
        return downloads;
    }

    public static ShelfItem? CreateItemFromPath(string path, bool isScreenshot = false)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        if (Directory.Exists(path))
        {
            string dirName = new DirectoryInfo(path).Name;
            return new ShelfItem
            {
                Kind = ShelfItemKind.Folder,
                Title = string.IsNullOrWhiteSpace(dirName) ? path : dirName,
                Value = path,
                SizeBytes = 0
            };
        }

        if (File.Exists(path))
        {
            FileInfo info = new(path);
            return new ShelfItem
            {
                Kind = isScreenshot ? ShelfItemKind.Screenshot : ShelfItemKind.File,
                Title = info.Name,
                Value = info.FullName,
                SizeBytes = info.Length
            };
        }

        return null;
    }

    private static PersistedShelfState CreateDefaultState()
    {
        ShelfCollection quick = new()
        {
            Name = "Quick Shelf",
            Color = ShelfColor.OceanBlue
        };

        return new PersistedShelfState
        {
            ActiveShelfId = quick.Id,
            Shelves = [quick],
            Settings = new AppSettings()
        };
    }

    private static void Normalize(PersistedShelfState state)
    {
        state.Settings ??= new AppSettings();
        state.Shelves ??= [];

        if (state.Shelves.Count == 0)
        {
            state.Shelves.Add(new ShelfCollection
            {
                Name = "Quick Shelf",
                Color = ShelfColor.OceanBlue
            });
        }
        else
        {
            foreach (ShelfCollection shelf in state.Shelves)
            {
                shelf.Items ??= [];
            }
        }

        if (string.IsNullOrWhiteSpace(state.ActiveShelfId) ||
            !state.Shelves.Any(s => s.Id == state.ActiveShelfId))
        {
            state.ActiveShelfId = state.Shelves[0].Id;
        }
    }
}
