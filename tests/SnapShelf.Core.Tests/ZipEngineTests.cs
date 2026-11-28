using System.IO.Compression;
using ICSharpCode.SharpZipLib.Zip;
using SnapShelf.Core.Services;
using Xunit;
using SharpZipFile = ICSharpCode.SharpZipLib.Zip.ZipFile;

namespace SnapShelf.Core.Tests;

public sealed class ZipEngineTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"snapshelf_zip_{Guid.NewGuid():N}");

    public ZipEngineTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task CreateZipAsync_BundlesScatteredFilesAndFolders()
    {
        string dirA = Path.Combine(_tempDir, "FolderA");
        string dirB = Path.Combine(_tempDir, "FolderB");
        Directory.CreateDirectory(dirA);
        Directory.CreateDirectory(dirB);

        string file1 = Path.Combine(dirA, "notes.txt");
        string file2 = Path.Combine(dirB, "notes.txt"); // Intentional duplicate basename
        string nestedFolder = Path.Combine(_tempDir, "Assets");
        Directory.CreateDirectory(nestedFolder);
        string file3 = Path.Combine(nestedFolder, "spec.txt");

        await File.WriteAllTextAsync(file1, "from A");
        await File.WriteAllTextAsync(file2, "from B");
        await File.WriteAllTextAsync(file3, "from Assets");

        string zipPath = Path.Combine(_tempDir, "bundle.zip");
        ZipEngine engine = new();
        ZipResult res = await engine.CreateZipAsync([file1, file2, nestedFolder], zipPath);

        Assert.False(res.IsEncrypted);
        Assert.Equal(3, res.EntryCount);

        using ZipArchive archive = System.IO.Compression.ZipFile.OpenRead(zipPath);
        Assert.Equal(3, archive.Entries.Count);
        Assert.Contains(archive.Entries, e => e.FullName == "notes.txt");
        Assert.Contains(archive.Entries, e => e.FullName == "notes_1.txt");
        Assert.Contains(archive.Entries, e => e.FullName == "Assets/spec.txt");
    }

    [Fact]
    public async Task CreateZipAsync_WithPassword_EncryptsWithAes256()
    {
        string file = Path.Combine(_tempDir, "secret.txt");
        await File.WriteAllTextAsync(file, "top-secret-payload");
        string zipPath = Path.Combine(_tempDir, "locked.zip");

        ZipEngine engine = new();
        ZipResult res = await engine.CreateZipAsync([file], zipPath, password: "SnapShelf!2026");

        Assert.True(res.IsEncrypted);
        Assert.Equal(1, res.EntryCount);

        using SharpZipFile zf = new(zipPath);
        ZipEntry entry = zf.GetEntry("secret.txt");
        Assert.NotNull(entry);
        Assert.True(entry.IsCrypted);

        Assert.ThrowsAny<Exception>(() =>
        {
            zf.Password = "wrong-password";
            using Stream s = zf.GetInputStream(entry);
            using StreamReader sr = new(s);
            sr.ReadToEnd();
        });

        zf.Password = "SnapShelf!2026";
        using Stream validStream = zf.GetInputStream(entry);
        using StreamReader reader = new(validStream);
        Assert.Equal("top-secret-payload", reader.ReadToEnd());
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
