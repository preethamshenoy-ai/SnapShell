using System.IO.Compression;
using System.Net;
using SnapShelf.Core.Services;
using Xunit;

namespace SnapShelf.Core.Tests;

public sealed class LanShareServerTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"snapshelf_lan_{Guid.NewGuid():N}");

    public LanShareServerTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task LanShareServer_ServesLandingPageFileAndZipAndRejectsBadToken()
    {
        string file1 = Path.Combine(_tempDir, "invoice.txt");
        string file2 = Path.Combine(_tempDir, "photo.bin");
        await File.WriteAllTextAsync(file1, "Invoice #1042");
        byte[] binary = new byte[4096];
        Random.Shared.NextBytes(binary);
        await File.WriteAllBytesAsync(file2, binary);

        await using LanShareServer server = new();
        string shareUrl = await server.StartAsync([file1, file2], bindHostOverride: "127.0.0.1");

        Assert.True(server.IsRunning);
        Assert.StartsWith("http://127.0.0.1:", shareUrl);

        byte[] qrPng = server.GenerateQrPngBytes(6);
        Assert.True(qrPng.Length > 100);
        Assert.Equal((byte)0x89, qrPng[0]);
        Assert.Equal((byte)'P', qrPng[1]);

        using HttpClient http = new();

        // 1. Mobile landing page
        string html = await http.GetStringAsync(shareUrl);
        Assert.Contains("invoice.txt", html);
        Assert.Contains("photo.bin", html);
        Assert.Contains("all.zip", html);

        // 2. Single file download
        byte[] downloadedBinary = await http.GetByteArrayAsync($"{shareUrl}/file/1");
        Assert.Equal(binary, downloadedBinary);
        Assert.Equal(1, server.DownloadCount);

        // 3. Bundle all.zip download
        byte[] zipBytes = await http.GetByteArrayAsync($"{shareUrl}/all.zip");
        using (MemoryStream ms = new(zipBytes))
        using (ZipArchive archive = new(ms, ZipArchiveMode.Read))
        {
            Assert.Equal(2, archive.Entries.Count);
        }
        Assert.Equal(2, server.DownloadCount);

        // 4. Invalid token blocked
        HttpResponseMessage forbidden = await http.GetAsync($"http://127.0.0.1:{server.Port}/s/badtoken");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        await server.StopAsync();
        Assert.False(server.IsRunning);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
