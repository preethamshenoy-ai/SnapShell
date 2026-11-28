using System.IO.Compression;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using QRCoder;

namespace SnapShelf.Core.Services;

public sealed record SharedFileDescriptor(
    int Index,
    string FileName,
    string FullPath,
    long SizeBytes);

/// <summary>
/// Ephemeral zero-admin local Wi-Fi HTTP server with token-gated QR drop URLs.
/// Uses raw TcpListener so no URLACL or firewall admin privileges are required on Windows 11.
/// </summary>
public sealed class LanShareServer : IAsyncDisposable
{
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptLoopTask;
    private readonly List<SharedFileDescriptor> _files = [];
    private string _token = string.Empty;
    private int _downloadCount;

    public event Action<int>? DownloadCountChanged;

    public bool IsRunning => _listener is not null;
    public int Port { get; private set; }
    public string LanIpAddress { get; private set; } = "127.0.0.1";
    public string ShareUrl { get; private set; } = string.Empty;
    public int DownloadCount => Volatile.Read(ref _downloadCount);
    public IReadOnlyList<SharedFileDescriptor> Files => _files;

    public async Task<string> StartAsync(IReadOnlyList<string> filePaths, string? bindHostOverride = null)
    {
        await StopAsync().ConfigureAwait(false);

        _files.Clear();
        int idx = 0;
        foreach (string path in filePaths)
        {
            if (File.Exists(path))
            {
                FileInfo fi = new(path);
                _files.Add(new SharedFileDescriptor(idx++, fi.Name, fi.FullName, fi.Length));
            }
        }

        if (_files.Count == 0)
        {
            throw new InvalidOperationException("At least one existing file is required for Wi-Fi QR Drop.");
        }

        _token = GenerateToken();
        Interlocked.Exchange(ref _downloadCount, 0);

        _listener = new TcpListener(IPAddress.Any, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        LanIpAddress = !string.IsNullOrWhiteSpace(bindHostOverride)
            ? bindHostOverride
            : DetectBestLanIpv4();
        ShareUrl = $"http://{LanIpAddress}:{Port}/s/{_token}";

        _cts = new CancellationTokenSource();
        _acceptLoopTask = Task.Run(() => AcceptLoopAsync(_cts.Token));

        return ShareUrl;
    }

    public byte[] GenerateQrPngBytes(int pixelsPerModule = 10)
    {
        if (string.IsNullOrWhiteSpace(ShareUrl))
        {
            throw new InvalidOperationException("Server has not been started.");
        }

        using QRCodeGenerator generator = new();
        using QRCodeData data = generator.CreateQrCode(ShareUrl, QRCodeGenerator.ECCLevel.M);
        using PngByteQRCode qr = new(data);
        return qr.GetGraphic(pixelsPerModule);
    }

    public async Task StopAsync()
    {
        if (_cts is not null)
        {
            await _cts.CancelAsync().ConfigureAwait(false);
            _cts.Dispose();
            _cts = null;
        }

        if (_listener is not null)
        {
            try { _listener.Stop(); } catch { }
            _listener = null;
        }

        if (_acceptLoopTask is not null)
        {
            try { await _acceptLoopTask.ConfigureAwait(false); } catch { }
            _acceptLoopTask = null;
        }

        ShareUrl = string.Empty;
        Port = 0;
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener is not null)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch
            {
                continue;
            }

            _ = Task.Run(() => HandleClientAsync(client, ct), ct);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            client.ReceiveTimeout = 15000;
            client.SendTimeout = 60000;

            await using NetworkStream stream = client.GetStream();
            string? requestLine = await ReadRequestLineAsync(stream, ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(requestLine))
            {
                return;
            }

            string[] parts = requestLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                await WriteResponseAsync(stream, 400, "Bad Request", "text/plain; charset=utf-8", "Bad Request"u8.ToArray(), ct).ConfigureAwait(false);
                return;
            }

            string method = parts[0].ToUpperInvariant();
            string rawTarget = parts[1];
            int queryIdx = rawTarget.IndexOf('?');
            string path = queryIdx >= 0 ? rawTarget[..queryIdx] : rawTarget;

            if (method is not ("GET" or "HEAD"))
            {
                await WriteResponseAsync(stream, 405, "Method Not Allowed", "text/plain; charset=utf-8", "Method Not Allowed"u8.ToArray(), ct).ConfigureAwait(false);
                return;
            }

            string expectedPrefix = $"/s/{_token}";
            if (!path.StartsWith(expectedPrefix, StringComparison.Ordinal))
            {
                await WriteResponseAsync(stream, 403, "Forbidden", "text/plain; charset=utf-8", "Invalid or expired SnapShelf drop token."u8.ToArray(), ct).ConfigureAwait(false);
                return;
            }

            string subPath = path[expectedPrefix.Length..];
            if (subPath is "" or "/")
            {
                byte[] html = Encoding.UTF8.GetBytes(BuildMobilePageHtml());
                await WriteResponseAsync(stream, 200, "OK", "text/html; charset=utf-8", method == "HEAD" ? [] : html, ct).ConfigureAwait(false);
                return;
            }

            if (subPath == "/all.zip")
            {
                await StreamZipAllAsync(stream, method == "HEAD", ct).ConfigureAwait(false);
                return;
            }

            const string filePrefix = "/file/";
            if (subPath.StartsWith(filePrefix, StringComparison.Ordinal) &&
                int.TryParse(subPath[filePrefix.Length..], out int index) &&
                index >= 0 && index < _files.Count)
            {
                await StreamSingleFileAsync(stream, _files[index], method == "HEAD", ct).ConfigureAwait(false);
                return;
            }

            await WriteResponseAsync(stream, 404, "Not Found", "text/plain; charset=utf-8", "File not found."u8.ToArray(), ct).ConfigureAwait(false);
        }
    }

    private async Task StreamSingleFileAsync(NetworkStream stream, SharedFileDescriptor descriptor, bool headOnly, CancellationToken ct)
    {
        if (!File.Exists(descriptor.FullPath))
        {
            await WriteResponseAsync(stream, 404, "Not Found", "text/plain; charset=utf-8", "File missing on host PC."u8.ToArray(), ct).ConfigureAwait(false);
            return;
        }

        FileInfo fi = new(descriptor.FullPath);
        string safeName = Uri.EscapeDataString(descriptor.FileName);
        string headers =
            $"HTTP/1.1 200 OK\r\n" +
            $"Content-Type: application/octet-stream\r\n" +
            $"Content-Length: {fi.Length}\r\n" +
            $"Content-Disposition: attachment; filename=\"{descriptor.FileName.Replace("\"", "")}\"; filename*=UTF-8''{safeName}\r\n" +
            $"Cache-Control: no-store\r\n" +
            $"Connection: close\r\n\r\n";

        byte[] headerBytes = Encoding.ASCII.GetBytes(headers);
        await stream.WriteAsync(headerBytes, ct).ConfigureAwait(false);

        if (!headOnly)
        {
            await using FileStream fs = new(descriptor.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
            IncrementDownloads();
            await fs.CopyToAsync(stream, 65536, ct).ConfigureAwait(false);
        }

        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    private async Task StreamZipAllAsync(NetworkStream stream, bool headOnly, CancellationToken ct)
    {
        string tempZip = Path.Combine(Path.GetTempPath(), $"snapshelf_drop_{Guid.NewGuid():N}.zip");
        try
        {
            ZipEngine zip = new();
            await zip.CreateZipAsync(_files.Select(f => f.FullPath).ToList(), tempZip, null, ct).ConfigureAwait(false);
            FileInfo fi = new(tempZip);

            string headers =
                $"HTTP/1.1 200 OK\r\n" +
                $"Content-Type: application/zip\r\n" +
                $"Content-Length: {fi.Length}\r\n" +
                $"Content-Disposition: attachment; filename=\"SnapShelf-Drop.zip\"\r\n" +
                $"Cache-Control: no-store\r\n" +
                $"Connection: close\r\n\r\n";

            await stream.WriteAsync(Encoding.ASCII.GetBytes(headers), ct).ConfigureAwait(false);

            if (!headOnly)
            {
                await using FileStream fs = new(tempZip, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, useAsync: true);
                IncrementDownloads();
                await fs.CopyToAsync(stream, 65536, ct).ConfigureAwait(false);
            }

            await stream.FlushAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
        }
    }

    private void IncrementDownloads()
    {
        int count = Interlocked.Increment(ref _downloadCount);
        DownloadCountChanged?.Invoke(count);
    }

    private string BuildMobilePageHtml()
    {
        StringBuilder sb = new();
        sb.Append("""
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1" />
          <title>SnapShelf Wi-Fi Drop</title>
          <style>
            :root { color-scheme: dark light; }
            body { font-family: system-ui, -apple-system, sans-serif; margin: 0; padding: 20px; background: #0f172a; color: #f8fafc; }
            .card { max-width: 520px; margin: 0 auto; background: #1e293b; border-radius: 16px; padding: 20px; box-shadow: 0 12px 32px rgba(0,0,0,0.35); }
            h1 { font-size: 20px; margin: 0 0 6px; }
            p.sub { color: #94a3b8; font-size: 13px; margin: 0 0 18px; }
            .btn-all { display: block; text-align: center; background: #0078d4; color: #fff; text-decoration: none; padding: 13px 16px; border-radius: 10px; font-weight: 600; margin-bottom: 16px; }
            .item { display: flex; justify-content: space-between; align-items: center; gap: 12px; padding: 12px; background: #0f172a; border-radius: 10px; margin-bottom: 10px; }
            .meta { overflow: hidden; }
            .name { font-size: 14px; font-weight: 600; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
            .size { font-size: 12px; color: #94a3b8; margin-top: 2px; }
            .dl { background: #22c55e; color: #052e16; text-decoration: none; font-weight: 700; font-size: 13px; padding: 8px 14px; border-radius: 8px; flex-shrink: 0; }
            .foot { text-align: center; font-size: 11px; color: #64748b; margin-top: 16px; }
          </style>
        </head>
        <body>
          <div class="card">
            <h1>SnapShelf Local Drop</h1>
            <p class="sub">Direct Wi-Fi transfer from Windows 11 &bull; Zero cloud upload</p>
        """);

        if (_files.Count > 1)
        {
            sb.Append($"<a class=\"btn-all\" href=\"/s/{_token}/all.zip\">Download All ({_files.Count} files as ZIP)</a>");
        }

        foreach (SharedFileDescriptor f in _files)
        {
            string encodedName = WebUtility.HtmlEncode(f.FileName);
            string sizeText = FormatBytes(f.SizeBytes);
            sb.Append($"""
            <div class="item">
              <div class="meta">
                <div class="name">{encodedName}</div>
                <div class="size">{sizeText}</div>
              </div>
              <a class="dl" href="/s/{_token}/file/{f.Index}">Save</a>
            </div>
            """);
        }

        sb.Append("""
            <div class="foot">Crafted by Preetam Shenoy &bull; SnapShelf</div>
          </div>
        </body>
        </html>
        """);
        return sb.ToString();
    }

    private static async Task<string?> ReadRequestLineAsync(NetworkStream stream, CancellationToken ct)
    {
        byte[] buffer = new byte[4096];
        int total = 0;
        while (total < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), ct).ConfigureAwait(false);
            if (read == 0) break;
            total += read;
            string current = Encoding.ASCII.GetString(buffer, 0, total);
            int headerEnd = current.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (headerEnd >= 0)
            {
                int firstLineEnd = current.IndexOf("\r\n", StringComparison.Ordinal);
                return firstLineEnd >= 0 ? current[..firstLineEnd] : current;
            }
        }
        return null;
    }

    private static async Task WriteResponseAsync(
        NetworkStream stream,
        int statusCode,
        string reason,
        string contentType,
        byte[] body,
        CancellationToken ct)
    {
        string header =
            $"HTTP/1.1 {statusCode} {reason}\r\n" +
            $"Content-Type: {contentType}\r\n" +
            $"Content-Length: {body.Length}\r\n" +
            $"Connection: close\r\n\r\n";

        byte[] headerBytes = Encoding.ASCII.GetBytes(header);
        await stream.WriteAsync(headerBytes, ct).ConfigureAwait(false);
        if (body.Length > 0)
        {
            await stream.WriteAsync(body, ct).ConfigureAwait(false);
        }
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    public static string DetectBestLanIpv4()
    {
        try
        {
            var candidates = NetworkInterface.GetAllNetworkInterfaces()
                .Where(ni => ni.OperationalStatus == OperationalStatus.Up &&
                             ni.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                             ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                .OrderByDescending(ni => ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ||
                                         ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                .ThenByDescending(ni => ni.GetIPProperties().GatewayAddresses.Count > 0);

            foreach (NetworkInterface ni in candidates)
            {
                var props = ni.GetIPProperties();
                foreach (UnicastIPAddressInformation addr in props.UnicastAddresses)
                {
                    if (addr.Address.AddressFamily == AddressFamily.InterNetwork &&
                        !IPAddress.IsLoopback(addr.Address))
                    {
                        string ip = addr.Address.ToString();
                        if (!ip.StartsWith("169.254.", StringComparison.Ordinal))
                        {
                            return ip;
                        }
                    }
                }
            }
        }
        catch
        {
            // Fall back to loopback if network enumeration fails
        }

        return "127.0.0.1";
    }

    private static string GenerateToken()
    {
        Span<byte> bytes = stackalloc byte[8];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        if (bytes < 1024L * 1024 * 1024) return $"{bytes / (1024.0 * 1024.0):F1} MB";
        return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
    }
}
