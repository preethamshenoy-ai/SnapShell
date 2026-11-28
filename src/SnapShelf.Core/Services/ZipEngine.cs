using System.IO.Compression;
using ICSharpCode.SharpZipLib.Zip;

namespace SnapShelf.Core.Services;

public sealed record ZipResult(
    string OutputPath,
    int EntryCount,
    long UncompressedBytes,
    long CompressedBytes,
    bool IsEncrypted);

public sealed class ZipEngine
{
    public Task<ZipResult> CreateZipAsync(
        IReadOnlyList<string> inputPaths,
        string outputZipPath,
        string? password = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            string? dir = Path.GetDirectoryName(outputZipPath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);

            List<(string FullPath, string EntryName)> entries = CollectEntries(inputPaths);
            if (entries.Count == 0)
            {
                throw new InvalidOperationException("No files or folders found to bundle.");
            }

            long totalUncompressed = entries.Sum(e => new FileInfo(e.FullPath).Length);
            bool hasPassword = !string.IsNullOrEmpty(password);

            if (!hasPassword)
            {
                CreateStandardZip(entries, outputZipPath, cancellationToken);
            }
            else
            {
                CreateEncryptedZip(entries, outputZipPath, password!, cancellationToken);
            }

            long compressedSize = new FileInfo(outputZipPath).Length;
            return new ZipResult(outputZipPath, entries.Count, totalUncompressed, compressedSize, hasPassword);
        }, cancellationToken);
    }

    private static void CreateStandardZip(
        List<(string FullPath, string EntryName)> entries,
        string outputZipPath,
        CancellationToken cancellationToken)
    {
        using FileStream fs = new(outputZipPath, FileMode.Create, FileAccess.Write, FileShare.None);
        using ZipArchive archive = new(fs, ZipArchiveMode.Create);

        foreach (var (fullPath, entryName) in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
            using FileStream input = File.OpenRead(fullPath);
            using Stream output = entry.Open();
            input.CopyTo(output);
        }
    }

    private static void CreateEncryptedZip(
        List<(string FullPath, string EntryName)> entries,
        string outputZipPath,
        string password,
        CancellationToken cancellationToken)
    {
        using FileStream fs = new(outputZipPath, FileMode.Create, FileAccess.Write, FileShare.None);
        using ZipOutputStream zipStream = new(fs);
        zipStream.SetLevel(6);
        zipStream.Password = password;

        byte[] buffer = new byte[65536];
        foreach (var (fullPath, entryName) in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            FileInfo fi = new(fullPath);
            ZipEntry entry = new(entryName)
            {
                DateTime = fi.LastWriteTime,
                Size = fi.Length,
                AESKeySize = 256
            };

            zipStream.PutNextEntry(entry);
            using FileStream input = File.OpenRead(fullPath);
            int bytesRead;
            while ((bytesRead = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                zipStream.Write(buffer, 0, bytesRead);
            }
            zipStream.CloseEntry();
        }

        zipStream.IsStreamOwner = true;
        zipStream.Finish();
    }

    private static List<(string FullPath, string EntryName)> CollectEntries(IReadOnlyList<string> inputPaths)
    {
        List<(string FullPath, string EntryName)> result = [];
        HashSet<string> usedEntryNames = new(StringComparer.OrdinalIgnoreCase);

        foreach (string rawPath in inputPaths)
        {
            if (File.Exists(rawPath))
            {
                string uniqueName = EnsureUniqueEntryName(Path.GetFileName(rawPath), usedEntryNames);
                result.Add((rawPath, uniqueName));
            }
            else if (Directory.Exists(rawPath))
            {
                DirectoryInfo root = new(rawPath);
                string rootName = EnsureUniqueFolderPrefix(root.Name, usedEntryNames);

                foreach (string file in Directory.EnumerateFiles(rawPath, "*", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(rawPath, file).Replace('\\', '/');
                    string entryName = $"{rootName}/{relative}";
                    usedEntryNames.Add(entryName);
                    result.Add((file, entryName));
                }
            }
        }

        return result;
    }

    private static string EnsureUniqueEntryName(string fileName, HashSet<string> usedNames)
    {
        if (usedNames.Add(fileName)) return fileName;

        string stem = Path.GetFileNameWithoutExtension(fileName);
        string ext = Path.GetExtension(fileName);
        int i = 1;
        while (true)
        {
            string candidate = $"{stem}_{i}{ext}";
            if (usedNames.Add(candidate)) return candidate;
            i++;
        }
    }

    private static string EnsureUniqueFolderPrefix(string folderName, HashSet<string> usedNames)
    {
        string clean = string.IsNullOrWhiteSpace(folderName) ? "Folder" : folderName;
        string candidate = clean;
        int i = 1;
        while (usedNames.Any(u => u.StartsWith(candidate + "/", StringComparison.OrdinalIgnoreCase)))
        {
            candidate = $"{clean}_{i}";
            i++;
        }
        return candidate;
    }
}
