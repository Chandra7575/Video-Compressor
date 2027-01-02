using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace CGVideoCompressor;

internal sealed class VideoItem : INotifyPropertyChanged
{
    private string _status = "Queued";
    private string _codec = "—";
    private string _resolution = "—";
    private string _fps = "—";
    private string _duration = "—";
    private string _audio = "—";
    private string _bitrate = "—";
    private string _predictedSize = "—";
    private string _predictedBitrate = "—";
    private string _estimateStatus = "Not estimated";
    private string _qualityText = "—";
    private string _qualityStatus = "Not requested";
    private string _profileLabel = "Global";

    public required string FullPath { get; init; }
    public string FileName => Path.GetFileName(FullPath);
    public long FileSize => SafeFileSize(FullPath);
    public string SizeText => FormatBytes(FileSize);
    public string Extension => Path.GetExtension(FullPath).TrimStart('.').ToUpperInvariant();
    public string Codec { get => _codec; set => SetField(ref _codec, value); }
    public string Resolution { get => _resolution; set => SetField(ref _resolution, value); }
    public string Fps { get => _fps; set => SetField(ref _fps, value); }
    public string Duration { get => _duration; set => SetField(ref _duration, value); }
    public string Audio { get => _audio; set => SetField(ref _audio, value); }
    public string Bitrate { get => _bitrate; set => SetField(ref _bitrate, value); }
    public string PredictedSize { get => _predictedSize; set => SetField(ref _predictedSize, value); }
    public string PredictedBitrate { get => _predictedBitrate; set => SetField(ref _predictedBitrate, value); }
    public string EstimateStatus { get => _estimateStatus; set => SetField(ref _estimateStatus, value); }
    public string QualityText { get => _qualityText; set => SetField(ref _qualityText, value); }
    public string QualityStatus { get => _qualityStatus; set => SetField(ref _qualityStatus, value); }
    public string ProfileLabel { get => _profileLabel; private set => SetField(ref _profileLabel, value); }
    public EncodeOptions? CustomOptions { get; private set; }
    public QualityAssessmentResult? QualityAssessment { get; set; }
    public string OutputPath { get; set; } = "";
    public string ActualEncoder { get; set; } = "";
    public SampleEstimate? Estimate { get; set; }

    // Per-run report metrics. These are intentionally not checkpoint state: each batch writes
    // a fresh report describing what happened during that invocation.
    public string BatchResult { get; set; } = "Not processed";
    public string BatchResultDetails { get; set; } = "";
    public bool WasResumed { get; set; }
    public double ProcessingSeconds { get; set; }
    public double EncodingSeconds { get; set; }
    public double QualityAssessmentSeconds { get; set; }
    public long SourceBitrateBps { get; set; }
    public long OutputSizeBytes { get; set; }
    public long RejectedOutputSizeBytes { get; set; }
    public long OutputBitrateBps { get; set; }
    public string OutputCodecName { get; set; } = "";
    public int OutputWidth { get; set; }
    public int OutputHeight { get; set; }
    public double OutputFrameRate { get; set; }
    public double OutputDurationSeconds { get; set; }

    public string Status { get => _status; set => SetField(ref _status, value); }
    public double DurationSeconds { get; set; }
    public double FrameRate { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public int AudioStreamCount { get; set; }
    public List<AudioStreamInfo> AudioStreams { get; set; } = [];
    public string? VideoCodecName { get; set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public void SetCustomOptions(EncodeOptions? options)
    {
        CustomOptions = options;
        if (options is null)
        {
            ProfileLabel = "Global";
            return;
        }

        string encoder = options.Encoder switch
        {
            "NVIDIA NVENC" => "NVENC",
            "CPU SVT-AV1" => "SVT-AV1",
            _ => "x265"
        };
        string quality = options.Encoder switch
        {
            "NVIDIA NVENC" => $"CQ {options.NvencCq}",
            "CPU SVT-AV1" => $"AV1 CRF {options.SvtAv1Crf}",
            _ => $"CRF {options.Crf}"
        };
        string audio = options.AudioMode switch
        {
            "Gain (%)" when options.AudioGainPercent != 100 => $"Audio {options.AudioGainPercent}%",
            "EBU R128" => $"EBU {options.LoudnessTargetLufs:0.#} LUFS",
            _ => "Audio copy"
        };
        string selectedContentProfile = X265ContentProfiles.Normalize(options.X265ContentProfile);
        string contentProfile = selectedContentProfile != X265ContentProfiles.Standard
            ? encoder == "NVENC"
                ? $" · x265 fallback: {selectedContentProfile}"
                : encoder == "x265"
                    ? $" · {selectedContentProfile}"
                    : ""
            : "";
        ProfileLabel = $"Custom · {encoder} · {options.Resolution} · {quality}{contentProfile} · {audio}";
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private static long SafeFileSize(string path)
    {
        try { return new FileInfo(path).Length; }
        catch { return 0; }
    }

    internal static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double size = Math.Max(0, bytes);
        int unit = 0;
        while (size >= 1024 && unit < units.Length - 1) { size /= 1024; unit++; }
        return $"{size:0.##} {units[unit]}";
    }
}

internal sealed class MediaInfo
{
    public string VideoCodec { get; init; } = "unknown";
    public int Width { get; init; }
    public int Height { get; init; }
    public double FrameRate { get; init; }
    public double DurationSeconds { get; init; }
    public long Bitrate { get; init; }
    public int AudioStreamCount { get; init; }
    public List<AudioStreamInfo> AudioStreams { get; init; } = [];

    public string ResolutionText => Width > 0 && Height > 0 ? $"{Width}×{Height}" : "Unknown";
    public string FpsText => FrameRate > 0 ? $"{FrameRate:0.###}" : "Unknown";
    public string DurationText => TimeSpan.FromSeconds(Math.Max(0, DurationSeconds)).ToString(DurationSeconds >= 3600 ? @"h\:mm\:ss" : @"m\:ss");
    public string BitrateText => Bitrate > 0 ? $"{Bitrate / 1_000_000d:0.##} Mbps" : "Unknown";
}

internal sealed class AudioStreamInfo
{
    /// <summary>Zero-based ordinal among audio streams (not the global FFprobe stream index).</summary>
    public int AudioOrdinal { get; init; }
    public int SampleRate { get; init; } = 48_000;
    public int Channels { get; init; }
    public string ChannelLayout { get; init; } = "";
    public long BitrateBps { get; init; }
}

internal sealed class LoudnessMeasurement
{
    public double InputIntegratedLufs { get; init; }
    public double InputTruePeakDbtp { get; init; }
    public double InputLra { get; init; }
    public double InputThreshold { get; init; }
    public double TargetOffset { get; init; }
    public bool IsUsable { get; init; }
}

internal sealed class SampleEstimate
{
    public int SampleCount { get; init; }
    public double EstimatedBitrateBps { get; init; }
    public double MinimumSampleBitrateBps { get; init; }
    public double MaximumSampleBitrateBps { get; init; }
    public long EstimatedSizeBytes { get; init; }
    public long MinimumSizeBytes { get; init; }
    public long MaximumSizeBytes { get; init; }
    public string EncoderUsed { get; init; } = "CPU x265";
    public bool UsedAacFallback { get; init; }
    public string Method { get; init; } = "Sample-based estimate";

    public string EstimatedSizeText => VideoItem.FormatBytes(EstimatedSizeBytes);
    public string SizeRangeText => MinimumSizeBytes == MaximumSizeBytes
        ? EstimatedSizeText
        : $"{VideoItem.FormatBytes(MinimumSizeBytes)}–{VideoItem.FormatBytes(MaximumSizeBytes)}";
    public string BitrateText => FormatBitrate(EstimatedBitrateBps);

    public static string FormatBitrate(double bitsPerSecond)
    {
        if (bitsPerSecond >= 1_000_000) return $"{bitsPerSecond / 1_000_000d:0.##} Mbps";
        if (bitsPerSecond >= 1_000) return $"{bitsPerSecond / 1_000d:0} kbps";
        return $"{bitsPerSecond:0} bps";
    }
}


internal static class FrameRateModes
{
    public const string Auto = "Auto (>30 → 29.97)";
    public const string KeepSource = "Keep source FPS";
    public const string Force2997 = "29.97 FPS";

    public static string Normalize(string? value)
    {
        string mode = (value ?? string.Empty).Trim();
        return mode.Equals("Original", StringComparison.OrdinalIgnoreCase)
            || mode.Equals("Keep source FPS (no conversion)", StringComparison.OrdinalIgnoreCase)
            || mode.Equals(KeepSource, StringComparison.OrdinalIgnoreCase)
                ? KeepSource
                : mode;
    }

    public static bool IsValid(string? value)
    {
        string mode = Normalize(value);
        return mode is Auto or KeepSource or Force2997;
    }

    public static bool ShouldForce2997(string? value, double sourceFps)
    {
        string mode = Normalize(value);
        return mode.Equals(Force2997, StringComparison.OrdinalIgnoreCase)
            || (mode.Equals(Auto, StringComparison.OrdinalIgnoreCase) && sourceFps > 30.05);
    }

    public static bool KeepsSourceTimestamps(string? value) =>
        Normalize(value).Equals(KeepSource, StringComparison.OrdinalIgnoreCase);
}

internal static class X265ContentProfiles
{
    public const string Standard = "Standard (x265 defaults)";
    public const string CgLineArt = "CG / line art (edge-aware AQ)";
    public const string DarkScenes = "Dark scenes / 8-bit (dark-scene AQ)";

    public static string Normalize(string? value)
    {
        string profile = (value ?? string.Empty).Trim();
        return profile switch
        {
            CgLineArt => CgLineArt,
            DarkScenes => DarkScenes,
            _ => Standard
        };
    }

    public static bool IsValid(string? value) => Normalize(value) == value;

    public static string BuildX265Params(string? value)
    {
        // x265 AQ mode 4 adds edge information to auto-variance AQ; useful to test on
        // illustrations/line art, but it is an optional profile, not a quality guarantee.
        // AQ mode 3 biases AQ toward dark scenes and can help avoid banding/blocking in
        // darker 8-bit or low-bitrate content. Standard retains the encoder defaults.
        return Normalize(value) switch
        {
            CgLineArt => "open-gop=0:aq-mode=4:aq-strength=1.0",
            DarkScenes => "open-gop=0:aq-mode=3:aq-strength=1.0",
            _ => "open-gop=0"
        };
    }

    public static string ReportValue(string? value, string? encoder) =>
        encoder?.Equals("CPU x265", StringComparison.OrdinalIgnoreCase) == true
            ? Normalize(value)
            : "Not applicable";
}

internal static class EncoderModes
{
    public const string X265 = "CPU x265";
    public const string Nvenc = "NVIDIA NVENC";
    public const string SvtAv1 = "CPU SVT-AV1";
}

internal sealed class AppSettings
{
    public string LastInputFolder { get; set; } = "";
    public bool RecursiveScan { get; set; }
    public string OutputFolderName { get; set; } = "Compressed";
    public string Encoder { get; set; } = "CPU x265";
    public string Resolution { get; set; } = "Original";
    private string _frameRateMode = FrameRateModes.Auto;
    public string FrameRateMode
    {
        get => _frameRateMode;
        set => _frameRateMode = FrameRateModes.Normalize(value);
    }
    public int Crf { get; set; } = 27;
    public int NvencCq { get; set; } = 24;
    public int SvtAv1Crf { get; set; } = 30;
    public int SvtAv1Preset { get; set; } = 8;
    public string X265Preset { get; set; } = "slow";
    public string X265ContentProfile { get; set; } = X265ContentProfiles.Standard;
    public string NvencPreset { get; set; } = "p6";
    public int GopSeconds { get; set; } = 2;
    public bool FastStart { get; set; } = true;
    public bool QualityAssessmentEnabled { get; set; }
    public string QualityMetricMode { get; set; } = "Auto (VMAF → SSIM)";
    public bool ResumeBatch { get; set; } = true;
    // Output policy only; does not affect encoded bytes or resume encode fingerprints.
    public bool DiscardOutputIfNotSmaller { get; set; } = false;
    public string AudioMode { get; set; } = "Keep original";
    public int AudioGainPercent { get; set; } = 100;
    public bool PeakLimiterEnabled { get; set; } = true;
    public double LoudnessTargetLufs { get; set; } = -16.0;
    public double TruePeakTargetDbtp { get; set; } = -1.5;
    public int AudioBitrateKbps { get; set; } = 256;
}

internal sealed class EncodeOptions
{
    public required string Encoder { get; init; }
    public required string Resolution { get; init; }
    private string _frameRateMode = FrameRateModes.Auto;
    public required string FrameRateMode
    {
        get => _frameRateMode;
        init => _frameRateMode = FrameRateModes.Normalize(value);
    }
    public required int Crf { get; init; }
    public required int NvencCq { get; init; }
    public int SvtAv1Crf { get; init; } = 30;
    public int SvtAv1Preset { get; init; } = 8;
    public required string X265Preset { get; init; }
    public string X265ContentProfile { get; init; } = X265ContentProfiles.Standard;
    public required string NvencPreset { get; init; }
    public required int GopSeconds { get; init; }
    public required bool FastStart { get; init; }
    public string AudioMode { get; init; } = "Keep original";
    public int AudioGainPercent { get; init; } = 100;
    public bool PeakLimiterEnabled { get; init; } = true;
    public double LoudnessTargetLufs { get; init; } = -16.0;
    public double TruePeakTargetDbtp { get; init; } = -1.5;
    public int AudioBitrateKbps { get; init; } = 256;

    [JsonIgnore]
    public bool RequiresAudioProcessing => AudioMode switch
    {
        "Gain (%)" => AudioGainPercent != 100,
        "EBU R128" => true,
        _ => false
    };

    [JsonIgnore]
    public bool CanCopyAudio => !RequiresAudioProcessing;
}


internal static class CompressionOutputPolicy
{
    /// <summary>Returns true only when the opt-in policy is enabled and the encoded candidate is
    /// equal to or larger than the source. A missing/unknown source size fails open (keep candidate).</summary>
    public static bool ShouldDiscardIfNotSmaller(bool enabled, long sourceBytes, long candidateBytes) =>
        enabled && sourceBytes > 0 && candidateBytes >= sourceBytes;
}


internal sealed class QualityAssessmentResult
{
    public string Metric { get; init; } = "Unknown";
    public double Score { get; init; }
    public string OutputPath { get; init; } = "";
    public string MetricScale => Metric.Equals("VMAF", StringComparison.OrdinalIgnoreCase) ? "0–100" : "0–1";
    public string DisplayText => Metric.Equals("VMAF", StringComparison.OrdinalIgnoreCase)
        ? $"VMAF {Score:0.00}/100"
        : $"SSIM {Score:0.0000}";
}

internal sealed class ProcessResult
{
    public int ExitCode { get; init; }
    public string StandardOutput { get; init; } = "";
    public string StandardError { get; init; } = "";
}

internal sealed class FfmpegException : Exception
{
    public int ExitCode { get; }
    public string Diagnostics { get; }

    public FfmpegException(string message, int exitCode, string diagnostics) : base(message)
    {
        ExitCode = exitCode;
        Diagnostics = diagnostics;
    }
}
