using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CGVideoCompressor;

internal sealed record FfmpegBuildInfo(string Version, string ArchiveUrl, string Sha256, string Publisher);
internal sealed record FfmpegDownloadProgress(long BytesReceived, long? TotalBytes, double? Percent);
internal sealed record FfmpegInstallResult(string Version, string InstallDirectory, string FfmpegPath, string FfprobePath, FfmpegCapabilities Capabilities);
internal sealed record FfmpegCapabilities(bool LibX265, bool LibX264, bool Ffv1, bool HevcNvenc, bool LibVmaf, bool Ssim, bool Loudnorm)
{
    public string Summary => $"libx265={LibX265}; libx264={LibX264}; ffv1={Ffv1}; hevc_nvenc={HevcNvenc}; libvmaf={LibVmaf}; ssim={Ssim}; loudnorm={Loudnorm}";
}

/// <summary>
/// Downloads the Gyan.dev Windows Essentials ZIP on the user's request, verifies the
/// published SHA-256, extracts only the required executables/notices, validates them,
/// and installs atomically under the current user's LocalAppData directory.
/// Third-party binaries are never committed to the source repository or application ZIP.
/// </summary>
internal static class FfmpegDependencyManager
{
    private const string ReleaseVersionUrl = "https://www.gyan.dev/ffmpeg/builds/release-version";
    private const string PackagesBaseUrl = "https://www.gyan.dev/ffmpeg/builds/packages/";
    private const string GyanBuildsPage = "https://www.gyan.dev/ffmpeg/builds/";
    private const string FfmpegLegalPage = "https://ffmpeg.org/legal.html";
    private const string GplTextUrl = "https://www.gnu.org/licenses/gpl-3.0.txt";
    private const long MaximumArchiveBytes = 600L * 1024 * 1024;
    private static readonly HttpClient Http = CreateHttpClient();
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    // Verified against the upstream version-specific checksum endpoint on 2027-01-02.
    // A manual update check uses the current upstream release-version and that version's
    // own checksum file, rather than silently following a mutable binary without a hash.
    private static readonly FfmpegBuildInfo PinnedBuild = new(
        "9.1",
        PackagesBaseUrl + "ffmpeg-9.1-essentials_build.zip",
        "b9bbbb3acece000cbeec994f856649354e52c773807841e78908374b24d658fd",
        "Gyan Doshi / Gyan.dev");

    public static string ManagedRootDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "CGVideoCompressor", "Tools", "FFmpeg");

    public static string ManagedInstallDirectory => Path.Combine(ManagedRootDirectory, "current");
    public static string ManagedBinDirectory => Path.Combine(ManagedInstallDirectory, "bin");
    public static string ManagedFfmpegPath => Path.Combine(ManagedBinDirectory, "ffmpeg.exe");
    public static string ManagedFfprobePath => Path.Combine(ManagedBinDirectory, "ffprobe.exe");
    public static string ManagedReceiptPath => Path.Combine(ManagedInstallDirectory, "build-info.json");

    public static bool IsManagedPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            string full = Path.GetFullPath(path);
            string root = Path.GetFullPath(ManagedInstallDirectory) + Path.DirectorySeparatorChar;
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    public static FfmpegBuildInfo GetPinnedBuildInfo() => PinnedBuild;

    public static async Task<FfmpegBuildInfo> FetchLatestReleaseInfoAsync(CancellationToken cancellationToken)
    {
        using HttpResponseMessage versionResponse = await Http.GetAsync(ReleaseVersionUrl, HttpCompletionOption.ResponseContentRead, cancellationToken);
        versionResponse.EnsureSuccessStatusCode();
        EnsureFinalGyanUri(versionResponse.RequestMessage?.RequestUri);
        string versionText = await versionResponse.Content.ReadAsStringAsync(cancellationToken);
        string version = NormalizeVersion(versionText);
        string archiveName = $"ffmpeg-{version}-essentials_build.zip";
        string archiveUrl = PackagesBaseUrl + archiveName;
        using HttpResponseMessage hashResponse = await Http.GetAsync(archiveUrl + ".sha256", HttpCompletionOption.ResponseContentRead, cancellationToken);
        hashResponse.EnsureSuccessStatusCode();
        EnsureFinalGyanUri(hashResponse.RequestMessage?.RequestUri);
        string hashText = await hashResponse.Content.ReadAsStringAsync(cancellationToken);
        Match match = Regex.Match(hashText, @"(?i)\b[0-9a-f]{64}\b");
        if (!match.Success) throw new InvalidDataException("The upstream FFmpeg checksum file did not contain a valid SHA-256 value.");
        return new FfmpegBuildInfo(version, archiveUrl, match.Value.ToLowerInvariant(), "Gyan Doshi / Gyan.dev");
    }

    public static async Task<string?> ReadManagedVersionAsync()
    {
        try
        {
            if (!File.Exists(ManagedReceiptPath)) return null;
            using JsonDocument document = JsonDocument.Parse(await File.ReadAllTextAsync(ManagedReceiptPath));
            return document.RootElement.TryGetProperty("version", out JsonElement value) ? value.GetString() : null;
        }
        catch { return null; }
    }

    public static async Task<string?> ReadManagedSha256Async()
    {
        try
        {
            if (!File.Exists(ManagedReceiptPath)) return null;
            using JsonDocument document = JsonDocument.Parse(await File.ReadAllTextAsync(ManagedReceiptPath));
            return document.RootElement.TryGetProperty("sha256", out JsonElement value) ? value.GetString() : null;
        }
        catch { return null; }
    }

    public static async Task<FfmpegInstallResult> InstallAsync(
        FfmpegBuildInfo build,
        IProgress<FfmpegDownloadProgress>? progress,
        Action<string>? log,
        CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows() || !Environment.Is64BitOperatingSystem)
            throw new PlatformNotSupportedException("The managed FFmpeg package is provided for Windows x64 only.");
        if (!Regex.IsMatch(build.Version, @"^\d+\.\d+(?:\.\d+)?$"))
            throw new InvalidDataException("The FFmpeg version identifier is not valid.");
        if (!Regex.IsMatch(build.Sha256, @"(?i)^[0-9a-f]{64}$"))
            throw new InvalidDataException("The FFmpeg package checksum is not valid.");
        string expectedArchiveUrl = PackagesBaseUrl + $"ffmpeg-{build.Version}-essentials_build.zip";
        if (!Uri.TryCreate(build.ArchiveUrl, UriKind.Absolute, out Uri? archiveUri)
            || archiveUri.Scheme != Uri.UriSchemeHttps
            || !archiveUri.Host.Equals("www.gyan.dev", StringComparison.OrdinalIgnoreCase)
            || !string.Equals(build.ArchiveUrl, expectedArchiveUrl, StringComparison.Ordinal))
            throw new InvalidDataException("The FFmpeg download URL is not the expected version-specific Gyan.dev Essentials URL.");

        string root = ManagedRootDirectory;
        Directory.CreateDirectory(root);
        string token = Guid.NewGuid().ToString("N");
        string archivePath = Path.Combine(root, $"download-{token}.zip");
        string stageDirectory = Path.Combine(root, $".staging-{token}");
        string backupDirectory = Path.Combine(root, $".backup-{token}");

        try
        {
            log?.Invoke($"Downloading FFmpeg {build.Version} Essentials from Gyan.dev...");
            await DownloadArchiveAsync(build.ArchiveUrl, archivePath, progress, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            log?.Invoke("Verifying downloaded archive SHA-256...");
            string actualHash;
            await using (FileStream stream = new(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, useAsync: true))
            {
                byte[] hash = await SHA256.HashDataAsync(stream, cancellationToken);
                actualHash = Convert.ToHexString(hash).ToLowerInvariant();
            }
            if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(actualHash), Encoding.ASCII.GetBytes(build.Sha256.ToLowerInvariant())))
                throw new InvalidDataException($"FFmpeg archive SHA-256 mismatch. Expected {build.Sha256}; received {actualHash}. The download was rejected.");

            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(Path.Combine(stageDirectory, "bin"));
            log?.Invoke("Extracting FFmpeg and FFprobe...");
            await ExtractRequiredFilesAsync(archivePath, stageDirectory, cancellationToken);
            string stagedFfmpeg = Path.Combine(stageDirectory, "bin", "ffmpeg.exe");
            string stagedFfprobe = Path.Combine(stageDirectory, "bin", "ffprobe.exe");

            log?.Invoke("Validating FFmpeg capabilities before installation...");
            FfmpegCapabilities capabilities = await ValidateToolsAsync(stagedFfmpeg, stagedFfprobe, build.Version, cancellationToken);
            if (!capabilities.LibX265 || !capabilities.LibX264 || !capabilities.Ffv1)
                throw new InvalidDataException("The downloaded FFmpeg build is missing a required encoder (libx265, libx264, or ffv1). It was not installed.");

            var receipt = new
            {
                version = build.Version,
                publisher = build.Publisher,
                archiveUrl = build.ArchiveUrl,
                sha256 = actualHash,
                license = "GPL-3.0 (upstream Gyan.dev Windows builds page identifies these builds as GPLv3)",
                upstreamBuildPage = GyanBuildsPage,
                ffmpegLegalPage = FfmpegLegalPage,
                gplLicenseText = GplTextUrl,
                installedUtc = DateTimeOffset.UtcNow,
                capabilities
            };
            await File.WriteAllTextAsync(Path.Combine(stageDirectory, "build-info.json"), JsonSerializer.Serialize(receipt, JsonOptions), cancellationToken);
            await File.WriteAllTextAsync(Path.Combine(stageDirectory, "THIRD-PARTY-NOTICE.txt"), BuildThirdPartyNotice(build, actualHash), cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            string current = ManagedInstallDirectory;
            bool movedCurrentToBackup = false;
            try
            {
                if (Directory.Exists(current))
                {
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("The existing managed FFmpeg folder is a reparse point; refusing to replace it automatically.");
                    Directory.Move(current, backupDirectory);
                    movedCurrentToBackup = true;
                }
                Directory.Move(stageDirectory, current);
            }
            catch
            {
                if (!Directory.Exists(current) && movedCurrentToBackup && Directory.Exists(backupDirectory))
                    Directory.Move(backupDirectory, current);
                throw;
            }
            if (Directory.Exists(backupDirectory))
                TryDeleteDirectory(backupDirectory);

            log?.Invoke($"FFmpeg {build.Version} installed successfully to {current}.");
            return new FfmpegInstallResult(build.Version, current, ManagedFfmpegPath, ManagedFfprobePath, capabilities);
        }
        finally
        {
            TryDeleteFile(archivePath);
            TryDeleteDirectory(stageDirectory);
            // Only remove a backup after a new current install is present. If rollback failed,
            // retain the backup so the previous known-good tools are not destroyed.
            if (Directory.Exists(ManagedInstallDirectory)) TryDeleteDirectory(backupDirectory);
        }
    }

    private static void EnsureFinalGyanUri(Uri? uri)
    {
        if (uri is null || uri.Scheme != Uri.UriSchemeHttps || !uri.Host.Equals("www.gyan.dev", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The Gyan.dev request redirected away from its approved HTTPS host; the request was rejected.");
    }

    private static HttpClient CreateHttpClient()
    {
        // Do not follow redirects to an unapproved host. The configured versioned
        // Gyan.dev endpoints are direct HTTPS resources; an unexpected redirect fails closed.
        var handler = new HttpClientHandler { AllowAutoRedirect = false };
        var client = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(15) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("CGVideoCompressor", "12.0"));
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("FFmpegDependencyManager", "1.0"));
        return client;
    }

    private static string NormalizeVersion(string text)
    {
        string token = text.Split(['\r', '\n', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        if (!Regex.IsMatch(token, @"^\d+\.\d+(?:\.\d+)?$"))
            throw new InvalidDataException("The upstream release-version endpoint returned an unexpected version string.");
        return token;
    }

    private static async Task DownloadArchiveAsync(
        string url,
        string destination,
        IProgress<FfmpegDownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        using HttpResponseMessage response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        EnsureFinalGyanUri(response.RequestMessage?.RequestUri);
        long? total = response.Content.Headers.ContentLength;
        if (total is > MaximumArchiveBytes)
            throw new InvalidDataException("The FFmpeg archive exceeds the 600 MB safety limit.");

        await using Stream input = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 1024, useAsync: true);
        byte[] buffer = new byte[1024 * 1024];
        long received = 0;
        int read;
        while ((read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
        {
            received += read;
            if (received > MaximumArchiveBytes) throw new InvalidDataException("The FFmpeg download exceeded the 600 MB safety limit.");
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            double? percent = total is > 0 ? Math.Clamp(received * 100d / total.Value, 0d, 100d) : null;
            progress?.Report(new FfmpegDownloadProgress(received, total, percent));
        }
        await output.FlushAsync(cancellationToken);
        if (received == 0) throw new InvalidDataException("The FFmpeg server returned an empty archive.");
        if (total is > 0 && received != total.Value) throw new InvalidDataException("The FFmpeg archive download ended before all bytes were received.");
    }

    private static async Task ExtractRequiredFilesAsync(string archivePath, string stageDirectory, CancellationToken cancellationToken)
    {
        var required = new HashSet<string>(["ffmpeg.exe", "ffprobe.exe"], StringComparer.OrdinalIgnoreCase);
        var copied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using FileStream file = new(archivePath, FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024, useAsync: true);
        using var archive = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: false);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry.FullName.EndsWith('/')) continue;
            string[] segments = entry.FullName.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            int binIndex = Array.FindIndex(segments, segment => segment.Equals("bin", StringComparison.OrdinalIgnoreCase));
            if (binIndex >= 0 && binIndex + 1 < segments.Length)
            {
                string name = segments[^1];
                if (required.Contains(name) || name.Equals("ffplay.exe", StringComparison.OrdinalIgnoreCase))
                {
                    if (!copied.Add(name)) throw new InvalidDataException($"The FFmpeg archive contains duplicate {name} entries.");
                    if (entry.Length <= 0 || entry.Length > 400L * 1024 * 1024)
                        throw new InvalidDataException($"The FFmpeg archive contains an invalid size for {name}.");
                    string target = Path.Combine(stageDirectory, "bin", name);
                    await using Stream source = entry.Open();
                    await using var dest = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1024 * 1024, useAsync: true);
                    await source.CopyToAsync(dest, 1024 * 1024, cancellationToken);
                }
                continue;
            }

            string baseName = segments.Length == 0 ? "" : segments[^1];
            if (baseName.Equals("LICENSE.txt", StringComparison.OrdinalIgnoreCase)
                || baseName.Equals("README.txt", StringComparison.OrdinalIgnoreCase)
                || baseName.Equals("COPYING.txt", StringComparison.OrdinalIgnoreCase)
                || baseName.Equals("COPYING.GPLv3", StringComparison.OrdinalIgnoreCase))
            {
                if (entry.Length <= 0 || entry.Length > 5L * 1024 * 1024) continue;
                string notices = Path.Combine(stageDirectory, "notices");
                Directory.CreateDirectory(notices);
                string safeName = Path.GetFileName(baseName);
                string target = Path.Combine(notices, safeName);
                if (!File.Exists(target))
                {
                    await using Stream source = entry.Open();
                    await using var dest = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, useAsync: true);
                    await source.CopyToAsync(dest, cancellationToken);
                }
            }
        }
        string[] missing = required.Where(name => !copied.Contains(name)).ToArray();
        if (missing.Length > 0)
            throw new InvalidDataException("The FFmpeg ZIP is missing required executable(s): " + string.Join(", ", missing));
    }

    private static async Task<FfmpegCapabilities> ValidateToolsAsync(string ffmpegPath, string ffprobePath, string expectedVersion, CancellationToken cancellationToken)
    {
        ProcessResult ffmpegVersion = await FfTools.RunCaptureAsync(ffmpegPath, ["-hide_banner", "-version"], cancellationToken);
        if (ffmpegVersion.ExitCode != 0 || !ffmpegVersion.StandardOutput.Contains("ffmpeg version", StringComparison.OrdinalIgnoreCase)
            || !ffmpegVersion.StandardOutput.Contains(expectedVersion, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"The extracted ffmpeg.exe failed its version check or did not report expected version {expectedVersion}.");
        ProcessResult ffprobeVersion = await FfTools.RunCaptureAsync(ffprobePath, ["-hide_banner", "-version"], cancellationToken);
        if (ffprobeVersion.ExitCode != 0 || !ffprobeVersion.StandardOutput.Contains("ffprobe version", StringComparison.OrdinalIgnoreCase)
            || !ffprobeVersion.StandardOutput.Contains(expectedVersion, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"The extracted ffprobe.exe failed its version check or did not report expected version {expectedVersion}.");

        ProcessResult encoders = await FfTools.RunCaptureAsync(ffmpegPath, ["-hide_banner", "-encoders"], cancellationToken);
        ProcessResult filters = await FfTools.RunCaptureAsync(ffmpegPath, ["-hide_banner", "-filters"], cancellationToken);
        if (encoders.ExitCode != 0 || filters.ExitCode != 0)
            throw new InvalidDataException("The extracted FFmpeg build could not enumerate its encoders and filters.");
        string encoderText = encoders.StandardOutput + Environment.NewLine + encoders.StandardError;
        string filterText = filters.StandardOutput + Environment.NewLine + filters.StandardError;
        return new FfmpegCapabilities(
            encoderText.Contains("libx265", StringComparison.OrdinalIgnoreCase),
            encoderText.Contains("libx264", StringComparison.OrdinalIgnoreCase),
            encoderText.Contains("ffv1", StringComparison.OrdinalIgnoreCase),
            encoderText.Contains("hevc_nvenc", StringComparison.OrdinalIgnoreCase),
            filterText.Contains("libvmaf", StringComparison.OrdinalIgnoreCase),
            filterText.Contains("ssim", StringComparison.OrdinalIgnoreCase),
            filterText.Contains("loudnorm", StringComparison.OrdinalIgnoreCase));
    }

    private static string BuildThirdPartyNotice(FfmpegBuildInfo build, string sha256) => string.Join(Environment.NewLine,
    new string[]
    {
        "CG VIDEO COMPRESSOR - THIRD-PARTY FFMPEG BUILD",
        "",
        "Component: FFmpeg for Windows x64 (Essentials build)",
        $"FFmpeg version: {build.Version}",
        $"Build publisher: {build.Publisher}",
        $"Archive: {build.ArchiveUrl}",
        $"Archive SHA-256: {sha256}",
        "",
        "This application downloads FFmpeg directly from the upstream build publisher at the user's request.",
        "The upstream Gyan.dev builds page identifies its Windows builds as static GPLv3 builds. The",
        "specific package may include additional third-party libraries; consult any LICENSE/README files",
        "extracted into the notices folder and the FFmpeg legal page below.",
        "",
        $"Upstream Windows builds: {GyanBuildsPage}",
        $"FFmpeg licensing information: {FfmpegLegalPage}",
        $"GNU GPL version 3 text: {GplTextUrl}",
        "FFmpeg source project: https://ffmpeg.org/",
        "",
        "The FFmpeg executables are installed separately under the current user's LocalAppData folder.",
        "They are not embedded in or committed with the CG Video Compressor source repository."
    });

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static void TryDeleteDirectory(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); } catch { }
    }
}
