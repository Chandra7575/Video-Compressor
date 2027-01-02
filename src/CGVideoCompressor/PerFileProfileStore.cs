using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CGVideoCompressor;

/// <summary>
/// Stores per-file EncodeOptions snapshots under the current input root.
/// Profiles are kept in AppData, not next to the source videos or in the output folder.
/// </summary>
internal sealed class PerFileProfileStore
{
    private const int CurrentSchemaVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _inputRoot;
    private readonly string _profilePath;
    private readonly Dictionary<string, EncodeOptions> _profiles = new(StringComparer.OrdinalIgnoreCase);

    public string ProfilePath => _profilePath;
    public int Count => _profiles.Count;

    public PerFileProfileStore(string inputRoot)
    {
        _inputRoot = NormalizePath(inputRoot);
        string rootHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_inputRoot.ToUpperInvariant())))[..24];
        string profileDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "CGVideoCompressor", "Profiles");
        _profilePath = Path.Combine(profileDirectory, rootHash + ".json");
    }

    public void Load(Action<string> log)
    {
        _profiles.Clear();
        if (!File.Exists(_profilePath))
        {
            log("No per-file profiles exist for this input folder; all videos use Global settings.");
            return;
        }

        try
        {
            ProfileDocument? document = JsonSerializer.Deserialize<ProfileDocument>(File.ReadAllText(_profilePath), JsonOptions);
            if (document is null || document.SchemaVersion != CurrentSchemaVersion)
                throw new InvalidDataException("The profile file is empty or has an unsupported schema version.");
            if (!NormalizePath(document.InputRoot).Equals(_inputRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The profile file belongs to a different input folder.");

            Dictionary<string, EncodeOptions> savedProfiles = document.Profiles ?? new Dictionary<string, EncodeOptions>();
            foreach (KeyValuePair<string, EncodeOptions> entry in savedProfiles)
            {
                try
                {
                    if (entry.Value is null) continue;
                    string normalized = NormalizePath(entry.Key);
                    if (!IsInsideInputRoot(normalized) || !IsValid(entry.Value)) continue;
                    _profiles[normalized] = entry.Value;
                }
                catch { /* Ignore individual malformed or out-of-root profile records. */ }
            }
            log($"Loaded {_profiles.Count} per-file profile(s) from {Path.GetFileName(_profilePath)}.");
        }
        catch (Exception ex)
        {
            string backup = _profilePath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
            try { File.Move(_profilePath, backup, overwrite: false); }
            catch { backup = "backup failed"; }
            _profiles.Clear();
            log($"Per-file profiles could not be loaded and were ignored ({ex.Message}); {backup}.");
        }
    }

    public EncodeOptions? Get(string sourcePath)
    {
        try
        {
            string normalized = NormalizePath(sourcePath);
            return _profiles.TryGetValue(normalized, out EncodeOptions? options) ? options : null;
        }
        catch { return null; }
    }

    public void Set(string sourcePath, EncodeOptions options)
    {
        string normalized = NormalizePath(sourcePath);
        if (!IsInsideInputRoot(normalized))
            throw new InvalidDataException("The selected video is outside the active input folder.");
        if (!IsValid(options))
            throw new InvalidDataException("The per-file settings are invalid.");

        bool existed = _profiles.TryGetValue(normalized, out EncodeOptions? previous);
        _profiles[normalized] = options;
        try { Save(); }
        catch
        {
            if (existed && previous is not null) _profiles[normalized] = previous;
            else _profiles.Remove(normalized);
            throw;
        }
    }

    public void Remove(string sourcePath)
    {
        string normalized = NormalizePath(sourcePath);
        if (!_profiles.Remove(normalized)) return;
        try { Save(); }
        catch (Exception ex)
        {
            // Restore the in-memory copy from disk so the grid never claims a reset
            // that was not persisted.
            Load(_ => { });
            throw new IOException("Could not save the profile removal: " + ex.Message, ex);
        }
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_profilePath)!);
        var document = new ProfileDocument
        {
            SchemaVersion = CurrentSchemaVersion,
            InputRoot = _inputRoot,
            UpdatedAtUtc = DateTime.UtcNow,
            Profiles = new Dictionary<string, EncodeOptions>(_profiles, StringComparer.OrdinalIgnoreCase)
        };
        string tempPath = _profilePath + ".tmp";
        try
        {
            File.WriteAllText(tempPath, JsonSerializer.Serialize(document, JsonOptions), new UTF8Encoding(false));
            if (File.Exists(_profilePath)) File.Move(tempPath, _profilePath, overwrite: true);
            else File.Move(tempPath, _profilePath);
        }
        finally
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
        }
    }

    private bool IsInsideInputRoot(string path)
    {
        try
        {
            string relative = Path.GetRelativePath(_inputRoot, path);
            return !Path.IsPathRooted(relative)
                && relative != "."
                && relative != ".."
                && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                && !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal);
        }
        catch { return false; }
    }

    private static bool IsValid(EncodeOptions? options)
    {
        if (options is null) return false;
        bool encoderValid = options.Encoder is "CPU x265" or "NVIDIA NVENC" or "CPU SVT-AV1";
        bool resolutionValid = options.Resolution is "Original" or "720p";
        bool fpsValid = FrameRateModes.IsValid(options.FrameRateMode);
        bool x265PresetValid = options.X265Preset is "ultrafast" or "superfast" or "veryfast" or "faster" or "fast" or "medium" or "slow" or "slower" or "veryslow";
        bool x265ContentProfileValid = X265ContentProfiles.IsValid(options.X265ContentProfile);
        bool nvencPresetValid = options.NvencPreset is "p1" or "p2" or "p3" or "p4" or "p5" or "p6" or "p7";
        bool audioModeValid = options.AudioMode is "Keep original" or "Gain (%)" or "EBU R128";
        return encoderValid && resolutionValid && fpsValid && audioModeValid
            && options.Crf is >= 15 and <= 40
            && options.NvencCq is >= 15 and <= 35
            && options.SvtAv1Crf is >= 0 and <= 63
            && options.SvtAv1Preset is >= 0 and <= 11
            && x265PresetValid && x265ContentProfileValid && nvencPresetValid
            && options.GopSeconds is >= 1 and <= 10
            && options.AudioGainPercent is >= 0 and <= 200
            && double.IsFinite(options.LoudnessTargetLufs) && options.LoudnessTargetLufs is >= -24 and <= -10
            && double.IsFinite(options.TruePeakTargetDbtp) && options.TruePeakTargetDbtp is >= -9 and <= 0
            && options.AudioBitrateKbps is >= 64 and <= 512;
    }

    private static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Path is empty.", nameof(path));
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
}

internal sealed class ProfileDocument
{
    public int SchemaVersion { get; set; } = 1;
    public string InputRoot { get; set; } = "";
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public Dictionary<string, EncodeOptions> Profiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
