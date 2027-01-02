using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CGVideoCompressor;

/// <summary>
/// Crash-resilient, per-source/per-settings checkpoint storage.
/// Writes are replaced atomically in the output folder. Source and output fingerprints
/// combine file length, UTC write time, and hashes of the first/last 64 KiB.
/// </summary>
internal sealed class BatchCheckpointStore
{
    public const string FileName = ".cgvc-batch-checkpoint.json";
    private const int CurrentSchemaVersion = 1;
    private const int FingerprintBlockBytes = 64 * 1024;
    private const string EncodingPipelineVersion = "12.0.0-preview.8-audio";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    private readonly string _checkpointPath;
    private readonly string _inputRoot;
    private readonly string _outputFolder;
    private BatchCheckpointDocument _document;

    public string CheckpointPath => _checkpointPath;

    public BatchCheckpointStore(string outputFolder, string inputRoot)
    {
        _outputFolder = NormalizePath(outputFolder);
        _checkpointPath = Path.Combine(_outputFolder, FileName);
        _inputRoot = NormalizePath(inputRoot);
        _document = new BatchCheckpointDocument { InputRoot = _inputRoot };
    }

    public static string FingerprintSettings(EncodeOptions options)
    {
        string json = JsonSerializer.Serialize(options);
        // SVT-AV1 controls are irrelevant to HEVC. Omit their defaults for x265/NVENC
        // so completed legacy HEVC jobs retain their existing resume fingerprints.
        if (!options.Encoder.Equals("CPU SVT-AV1", StringComparison.OrdinalIgnoreCase))
        {
            JsonObject? settingsNode = JsonNode.Parse(json)?.AsObject();
            settingsNode?.Remove(nameof(EncodeOptions.SvtAv1Crf));
            settingsNode?.Remove(nameof(EncodeOptions.SvtAv1Preset));
            if (settingsNode is not null) json = settingsNode.ToJsonString();
        }
        // This setting only changes CPU x265. Omit the Standard value from the fingerprint
        // to preserve Preview 12 checkpoint compatibility. Keep non-standard values even
        // for an NVENC request because an NVENC initialization failure can fall back to x265.
        if (X265ContentProfiles.Normalize(options.X265ContentProfile) == X265ContentProfiles.Standard)
        {
            JsonObject? settingsNode = JsonNode.Parse(json)?.AsObject();
            settingsNode?.Remove(nameof(EncodeOptions.X265ContentProfile));
            if (settingsNode is not null) json = settingsNode.ToJsonString();
        }
        // The previous UI stored the same pass-through behavior under the label/value
        // "Original". Keep its serialized fingerprint token so existing completed jobs
        // remain reusable after the clearer "Keep source FPS" label is introduced.
        if (FrameRateModes.KeepsSourceTimestamps(options.FrameRateMode))
            json = json.Replace("\"FrameRateMode\":\"Keep source FPS\"", "\"FrameRateMode\":\"Original\"", StringComparison.Ordinal);
        string fingerprintInput = EncodingPipelineVersion + "\n" + json;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprintInput)));
    }

    public void Load(Action<string> log)
    {
        if (!File.Exists(_checkpointPath))
        {
            _document = new BatchCheckpointDocument { InputRoot = _inputRoot };
            log("No batch checkpoint found; starting a new checkpoint history.");
            return;
        }

        try
        {
            BatchCheckpointDocument? loaded = JsonSerializer.Deserialize<BatchCheckpointDocument>(File.ReadAllText(_checkpointPath), JsonOptions);
            if (loaded is null || loaded.SchemaVersion != CurrentSchemaVersion)
                throw new InvalidDataException("The checkpoint is empty or uses an unsupported schema version.");

            if (!NormalizePath(loaded.InputRoot).Equals(_inputRoot, StringComparison.OrdinalIgnoreCase))
            {
                _document = new BatchCheckpointDocument { InputRoot = _inputRoot };
                log("Checkpoint belongs to a different input folder; it will not be reused.");
                return;
            }

            loaded.Records = (loaded.Records ?? new Dictionary<string, BatchCheckpointRecord>())
                .Where(pair => !string.IsNullOrWhiteSpace(pair.Key) && pair.Value is not null)
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
            loaded.InputRoot = _inputRoot;
            _document = loaded;
            log($"Loaded batch checkpoint: {_document.Records.Count} saved item record(s).");
        }
        catch (Exception ex)
        {
            string backup = _checkpointPath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
            try { File.Move(_checkpointPath, backup, overwrite: false); }
            catch { backup = "backup failed"; }
            _document = new BatchCheckpointDocument { InputRoot = _inputRoot };
            log($"Checkpoint could not be read and was ignored ({ex.Message}); {backup}.");
        }
    }

    public BatchCheckpointRecord? Find(string sourcePath, string settingsFingerprint)
    {
        string key = MakeKey(sourcePath, settingsFingerprint);
        return _document.Records.TryGetValue(key, out BatchCheckpointRecord? record) ? record : null;
    }

    public bool TryGetPreviouslyDiscardedNotSmaller(
        string sourcePath, string settingsFingerprint,
        out long candidateBytes, out long sourceBytes, out string actualEncoder, out string details)
    {
        candidateBytes = 0;
        sourceBytes = 0;
        actualEncoder = "";
        details = "";
        BatchCheckpointRecord? found = Find(sourcePath, settingsFingerprint);
        if (found is null || !string.Equals(found.Status, "DiscardedNotSmaller", StringComparison.OrdinalIgnoreCase))
            return false;
        if (!FingerprintMatches(sourcePath, found.SourceFingerprint))
            return false;
        if (found.CandidateOutputSizeBytes <= 0 || found.SourceSizeAtDiscardBytes <= 0 ||
            found.CandidateOutputSizeBytes < found.SourceSizeAtDiscardBytes)
            return false;

        candidateBytes = found.CandidateOutputSizeBytes;
        sourceBytes = found.SourceSizeAtDiscardBytes;
        actualEncoder = found.ActualEncoder;
        details = found.LastError;
        return true;
    }

    public string? GetManagedTemporaryPath(BatchCheckpointRecord record)
    {
        if (!string.IsNullOrWhiteSpace(record.TemporaryOutputPath) && IsOutputInsideFolder(record.TemporaryOutputPath))
            return Path.GetFullPath(record.TemporaryOutputPath);
        if (!string.IsNullOrWhiteSpace(record.OutputPath) && IsOutputInsideFolder(record.OutputPath))
            return Path.GetFullPath(record.OutputPath) + ".partial.mp4";
        return null;
    }

    public bool TryGetReusableCompleted(string sourcePath, string settingsFingerprint, out BatchCheckpointRecord record)
    {
        record = null!;
        BatchCheckpointRecord? found = Find(sourcePath, settingsFingerprint);
        if (found is null || !string.Equals(found.Status, "Completed", StringComparison.OrdinalIgnoreCase)) return false;
        if (!FingerprintMatches(sourcePath, found.SourceFingerprint)) return false;
        if (string.IsNullOrWhiteSpace(found.OutputPath) || !IsOutputInsideFolder(found.OutputPath) || !File.Exists(found.OutputPath)) return false;
        if (!FingerprintMatches(found.OutputPath, found.OutputFingerprint)) return false;
        record = found;
        return true;
    }

    /// <summary>
    /// Detects the narrow crash window where the final MP4 was moved into place but the
    /// process exited before the record could be changed from OutputReady to Completed.
    /// The caller must still FFprobe-validate the candidate before accepting it.
    /// </summary>
    public bool TryGetRecoverableOutput(string sourcePath, string settingsFingerprint, out BatchCheckpointRecord record)
    {
        record = null!;
        BatchCheckpointRecord? found = Find(sourcePath, settingsFingerprint);
        if (found is null || !(string.Equals(found.Status, "Encoding", StringComparison.OrdinalIgnoreCase)
            || string.Equals(found.Status, "OutputReady", StringComparison.OrdinalIgnoreCase))) return false;
        if (!FingerprintMatches(sourcePath, found.SourceFingerprint)) return false;
        if (string.IsNullOrWhiteSpace(found.OutputPath) || !IsOutputInsideFolder(found.OutputPath) || !File.Exists(found.OutputPath)) return false;

        try
        {
            if (!found.AttemptStartedUtc.HasValue) return false;
            DateTime started = found.AttemptStartedUtc.Value;
            if (File.GetLastWriteTimeUtc(found.OutputPath) < started.AddSeconds(-2)) return false;
            record = found;
            return true;
        }
        catch { return false; }
    }

    public bool SourceChangedSinceAttempt(string sourcePath, string settingsFingerprint)
    {
        BatchCheckpointRecord? record = Find(sourcePath, settingsFingerprint);
        if (record is null || string.IsNullOrWhiteSpace(record.SourceFingerprint)) return false;
        return !FingerprintMatches(sourcePath, record.SourceFingerprint);
    }

    public void MarkStarted(string sourcePath, string settingsFingerprint, string outputPath, string temporaryOutputPath, string encoder)
    {
        if (!IsOutputInsideFolder(outputPath) || !IsOutputInsideFolder(temporaryOutputPath))
            throw new InvalidDataException("Checkpoint output paths must remain inside the configured output folder.");
        string key = MakeKey(sourcePath, settingsFingerprint);
        _document.Records[key] = new BatchCheckpointRecord
        {
            SourcePath = NormalizePath(sourcePath),
            SourceFingerprint = CreateFingerprint(sourcePath),
            SettingsFingerprint = settingsFingerprint,
            Status = "Encoding",
            OutputPath = Path.GetFullPath(outputPath),
            TemporaryOutputPath = Path.GetFullPath(temporaryOutputPath),
            ActualEncoder = encoder,
            AttemptStartedUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow
        };
        _document.UpdatedAtUtc = DateTime.UtcNow;
    }

    public bool MarkOutputReady(string sourcePath, string settingsFingerprint, string outputPath, string encoder)
    {
        if (!IsOutputInsideFolder(outputPath)) return false;
        string key = MakeKey(sourcePath, settingsFingerprint);
        if (!_document.Records.TryGetValue(key, out BatchCheckpointRecord? record) || record is null || string.IsNullOrWhiteSpace(record.SourceFingerprint))
            return false;
        record.Status = "OutputReady";
        record.OutputPath = Path.GetFullPath(outputPath);
        record.ActualEncoder = encoder;
        record.UpdatedAtUtc = DateTime.UtcNow;
        _document.UpdatedAtUtc = DateTime.UtcNow;
        return true;
    }

    public bool MarkCompleted(string sourcePath, string settingsFingerprint, string outputPath, string encoder)
    {
        if (!IsOutputInsideFolder(outputPath)) return false;
        string key = MakeKey(sourcePath, settingsFingerprint);
        if (!_document.Records.TryGetValue(key, out BatchCheckpointRecord? record) || record is null || string.IsNullOrWhiteSpace(record.SourceFingerprint))
            return false;
        record.SourcePath = NormalizePath(sourcePath);
        record.SettingsFingerprint = settingsFingerprint;
        record.Status = "Completed";
        record.OutputPath = Path.GetFullPath(outputPath);
        record.OutputFingerprint = CreateFingerprint(outputPath);
        record.TemporaryOutputPath = "";
        record.ActualEncoder = encoder;
        record.CompletedAtUtc = DateTime.UtcNow;
        record.UpdatedAtUtc = DateTime.UtcNow;
        record.LastError = "";
        _document.UpdatedAtUtc = DateTime.UtcNow;
        return true;
    }

    public void MarkDiscardedNotSmaller(
        string sourcePath, string settingsFingerprint, long candidateBytes, long sourceBytes,
        string encoder, string details)
    {
        string key = MakeKey(sourcePath, settingsFingerprint);
        if (!_document.Records.TryGetValue(key, out BatchCheckpointRecord? record) || record is null)
        {
            record = new BatchCheckpointRecord
            {
                SourcePath = NormalizePath(sourcePath),
                SourceFingerprint = TryCreateFingerprint(sourcePath),
                SettingsFingerprint = settingsFingerprint,
                AttemptStartedUtc = DateTime.UtcNow
            };
            _document.Records[key] = record;
        }

        record.SourcePath = NormalizePath(sourcePath);
        record.Status = "DiscardedNotSmaller";
        record.OutputPath = "";
        record.TemporaryOutputPath = "";
        record.OutputFingerprint = null;
        record.ActualEncoder = encoder;
        record.CandidateOutputSizeBytes = candidateBytes;
        record.SourceSizeAtDiscardBytes = sourceBytes;
        record.LastError = details;
        record.CompletedAtUtc = null;
        record.UpdatedAtUtc = DateTime.UtcNow;
        _document.UpdatedAtUtc = DateTime.UtcNow;
    }

    public void MarkAttemptFailed(string sourcePath, string settingsFingerprint, string error, string status = "Failed")
    {
        string key = MakeKey(sourcePath, settingsFingerprint);
        if (!_document.Records.TryGetValue(key, out BatchCheckpointRecord? record) || record is null)
        {
            record = new BatchCheckpointRecord
            {
                SourcePath = NormalizePath(sourcePath),
                SourceFingerprint = TryCreateFingerprint(sourcePath),
                SettingsFingerprint = settingsFingerprint,
                AttemptStartedUtc = DateTime.UtcNow
            };
            _document.Records[key] = record;
        }
        record.Status = status;
        record.LastError = error;
        record.UpdatedAtUtc = DateTime.UtcNow;
        _document.UpdatedAtUtc = DateTime.UtcNow;
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_checkpointPath)!);
        _document.SchemaVersion = CurrentSchemaVersion;
        _document.InputRoot = _inputRoot;
        _document.UpdatedAtUtc = DateTime.UtcNow;
        string temporaryPath = _checkpointPath + ".tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(_document, JsonOptions), new UTF8Encoding(false));
            File.Move(temporaryPath, _checkpointPath, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(temporaryPath)) File.Delete(temporaryPath); } catch { }
        }
    }

    public void Reset()
    {
        if (File.Exists(_checkpointPath)) File.Delete(_checkpointPath);
        _document = new BatchCheckpointDocument { InputRoot = _inputRoot };
    }

    private static bool FingerprintMatches(string path, string? expected)
    {
        if (string.IsNullOrWhiteSpace(expected)) return false;
        try { return CreateFingerprint(path).Equals(expected, StringComparison.Ordinal); }
        catch { return false; }
    }

    private static string CreateFingerprint(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists) throw new FileNotFoundException("File is missing while creating a checkpoint fingerprint.", path);
        long initialLength = info.Length;
        long initialWriteTicks = info.LastWriteTimeUtc.Ticks;

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length != initialLength)
            throw new IOException("File size changed while its checkpoint fingerprint was being calculated.");

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[FingerprintBlockBytes];
        int firstRead = ReadBlock(stream, buffer);
        hash.AppendData(buffer, 0, firstRead);
        if (stream.Length > FingerprintBlockBytes)
        {
            stream.Seek(Math.Max(FingerprintBlockBytes, stream.Length - FingerprintBlockBytes), SeekOrigin.Begin);
            int read = ReadBlock(stream, buffer);
            hash.AppendData(buffer, 0, read);
        }
        string sampleHash = Convert.ToHexString(hash.GetHashAndReset());

        info.Refresh();
        if (!info.Exists || info.Length != initialLength || info.LastWriteTimeUtc.Ticks != initialWriteTicks)
            throw new IOException("File changed while its checkpoint fingerprint was being calculated.");

        return $"{initialLength}:{initialWriteTicks}:{sampleHash}";
    }

    private static int ReadBlock(Stream stream, byte[] buffer)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int read = stream.Read(buffer, total, buffer.Length - total);
            if (read <= 0) break;
            total += read;
        }
        return total;
    }

    private static string? TryCreateFingerprint(string path)
    {
        try { return CreateFingerprint(path); }
        catch { return null; }
    }

    private static string MakeKey(string sourcePath, string settingsFingerprint) => NormalizePath(sourcePath) + "\n" + settingsFingerprint;

    private bool IsOutputInsideFolder(string path)
    {
        try
        {
            string fullPath = NormalizePath(path);
            // All application-generated outputs and partials are direct children of the
            // output folder. Restricting to direct children prevents a crafted checkpoint
            // from using a nested junction/symlink path for output validation or cleanup.
            string? parent = Path.GetDirectoryName(fullPath);
            return !string.IsNullOrWhiteSpace(parent)
                && NormalizePath(parent).Equals(_outputFolder, StringComparison.OrdinalIgnoreCase)
                && !Path.GetFileName(fullPath).Equals(".", StringComparison.Ordinal)
                && !Path.GetFileName(fullPath).Equals("..", StringComparison.Ordinal);
        }
        catch { return false; }
    }

    private static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }
}

internal sealed class BatchCheckpointDocument
{
    public int SchemaVersion { get; set; } = 1;
    public string InputRoot { get; set; } = "";
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public Dictionary<string, BatchCheckpointRecord> Records { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

internal sealed class BatchCheckpointRecord
{
    public string SourcePath { get; set; } = "";
    public string? SourceFingerprint { get; set; }
    public string SettingsFingerprint { get; set; } = "";
    public string Status { get; set; } = "Queued";
    public string OutputPath { get; set; } = "";
    public string TemporaryOutputPath { get; set; } = "";
    public string? OutputFingerprint { get; set; }
    public long CandidateOutputSizeBytes { get; set; }
    public long SourceSizeAtDiscardBytes { get; set; }
    public string ActualEncoder { get; set; } = "";
    public DateTime? AttemptStartedUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
    public string LastError { get; set; } = "";
}
