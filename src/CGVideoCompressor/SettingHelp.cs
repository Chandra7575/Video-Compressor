namespace CGVideoCompressor;

/// <summary>
/// Shared helper text for global and per-file compression settings.
/// Keep these descriptions aligned with the behavior implemented by the encoder.
/// </summary>
internal static class SettingHelp
{
    internal static IReadOnlyDictionary<string, string> EncoderOptions { get; } = new Dictionary<string, string>
    {
        ["CPU x265"] = "Software HEVC encoding on the CPU. Usually slower than NVENC, but offers strong compression efficiency and detailed preset/CRF control. Choose this when encoding time is less important than file size.",
        ["NVIDIA NVENC"] = "Hardware HEVC encoding on a supported NVIDIA GPU. Usually much faster and reduces CPU load. Uses separate CQ and preset controls; results vary by GPU generation.",
        ["CPU SVT-AV1"] = "Software AV1 encoding on the CPU through FFmpeg libsvtav1. It may produce smaller files at comparable measured quality, but it is CPU-intensive and slower. Uses its own CRF 0–63 and preset 0–11 scales; neither is directly equivalent to x265 or NVENC."
    };

    internal static IReadOnlyDictionary<string, string> ResolutionOptions { get; } = new Dictionary<string, string>
    {
        ["Original"] = "Keep the source video's width and height. No resolution downscale is applied.",
        ["720p"] = "Fit the source inside an orientation-aware 720p limit: 1280×720 landscape, 720×1280 portrait, or 720×720 square. Preserve aspect ratio and never upscale smaller sources."
    };

    internal static IReadOnlyDictionary<string, string> FrameRateOptions { get; } = new Dictionary<string, string>
    {
        [FrameRateModes.Auto] = "Automatic mode: sources above 30 FPS are converted to 29.97 FPS; lower-rate sources keep their original frame cadence.",
        [FrameRateModes.KeepSource] = "Do not apply an FPS conversion filter. Preserve source presentation timestamps and cadence, including variable-frame-rate timing.",
        [FrameRateModes.Force2997] = "Convert to constant 29.97 FPS (30000/1001). Frames may be duplicated or dropped to reach the target cadence."
    };

    internal static IReadOnlyDictionary<string, string> X265ContentOptions { get; } = new Dictionary<string, string>
    {
        [X265ContentProfiles.Standard] = "Use the standard x265 adaptive-quantization behavior. This is the neutral/default choice for mixed content.",
        [X265ContentProfiles.CgLineArt] = "Uses x265 AQ mode 4 with edge information. Intended for CG, animation, and line art; compare previews because results depend on the source.",
        [X265ContentProfiles.DarkScenes] = "Uses x265 AQ mode 3 with a dark-scene bias. Intended for dark or low-light material; compare previews because it is not universally better."
    };

    internal static IReadOnlyDictionary<string, string> AudioModeOptions { get; } = new Dictionary<string, string>
    {
        ["Keep original"] = "Copy each original audio stream when MP4 supports its codec. This avoids audio re-encoding. Incompatible audio may be converted to AAC as a fallback.",
        ["Gain (%)"] = "Scale audio amplitude by a percentage. 100% leaves audio unchanged and can use stream copy; below 100% lowers volume, above 100% raises it and may need peak limiting.",
        ["EBU R128"] = "Measure and normalize integrated loudness in a two-pass process. Audio is re-encoded to AAC using the selected loudness, true-peak, and bitrate settings."
    };

    internal static IReadOnlyDictionary<string, string> QualityMetricOptions { get; } = new Dictionary<string, string>
    {
        ["Auto (VMAF → SSIM)"] = "Try VMAF first when FFmpeg includes libvmaf; fall back to SSIM when it is unavailable. The chosen metric stays consistent for the assessment.",
        ["VMAF only"] = "Use VMAF (typically 0–100). Requires an FFmpeg build with libvmaf; there is no SSIM fallback in this mode.",
        ["SSIM only"] = "Use structural similarity (0–1, with values closer to 1 indicating greater similarity). Does not require libvmaf. SSIM and VMAF scores are not directly comparable."
    };

    internal const string InputFolder = "Folder containing the source MP4 or MPEG-TS videos. Scanning reads media metadata and does not modify source files.";
    internal const string Recursive = "Include videos in all nested subfolders under the selected source folder.";
    internal const string OutputFolderName = "Name of the output folder created inside the source folder. Compressed files and batch reports are written there.";
    internal const string Crf = "x265 Constant Rate Factor. Lower values target higher visual quality and usually create larger files; higher values target lower quality and usually create smaller files. The best value depends on the source.";
    internal const string SvtAv1Crf = "SVT-AV1 Constant Rate Factor (CRF), 0–63. Lower values target higher quality and usually larger files; higher values target lower quality and usually smaller files. This scale is not numerically equivalent to x265 CRF or NVENC CQ.";
    internal const string SvtAv1Preset = "SVT-AV1 speed/efficiency preset, 0–11 for normal VOD encoding. Lower presets use more analysis and are slower but may compress more efficiently; higher presets are faster. Preset 8 is a practical starting point, while presets 4–6 are slower quality-oriented choices.";
    internal const string NvencCq = "NVENC Constant Quality value. Lower values target higher quality and usually larger files; higher values target lower quality and usually smaller files. It is not numerically equivalent to x265 CRF.";
    internal const string X265Preset = "x265 preset guide (fastest to slowest): ultrafast = minimum encoding time; superfast = very fast; veryfast = fast; faster = faster than balanced; fast = slightly faster than balanced; medium = balanced default; slow = slower with more compression analysis; slower = further compression analysis; veryslow = maximum analysis and the longest encode time. Presets change speed/compression efficiency, not the CRF quality target.";
    internal const string NvencPreset = "NVENC preset guide: p1 = fastest throughput; p2 = very fast; p3 = fast; p4 = balanced; p5 = slower with more analysis; p6 = further compression analysis; p7 = slowest and most thorough. Higher presets trade encoding speed for compression efficiency. Available behavior can vary by GPU generation and driver.";
    internal const string Gop = "Maximum keyframe interval in seconds. Shorter intervals improve seeking and recovery but can increase file size; longer intervals can improve compression efficiency but make seeking less frequent.";
    internal const string FastStart = "Move MP4 index metadata to the beginning of the file. Helps playback start before the whole file is downloaded; does not change encoded video quality.";
    internal const string AudioGain = "Audio amplitude as a percentage: 90% is about -0.92 dB, 100% is unchanged, and 110% is about +0.83 dB. Any value other than 100% requires AAC re-encoding.";
    internal const string PeakLimiter = "When Gain (%) exceeds 100%, enable oversampled look-ahead peak limiting to reduce clipping risk. It adds processing and headroom before AAC encoding; decoded AAC peaks can still vary.";
    internal const string LoudnessTarget = "Target integrated loudness for EBU R128 normalization. A value closer to 0 LUFS is louder; more-negative values are quieter. -16 LUFS is a common online-video target, not a universal delivery standard.";
    internal const string TruePeakTarget = "Maximum target peak level in dBTP for loudness normalization or gain limiting. More-negative values leave more peak headroom.";
    internal const string AudioBitrate = "AAC bitrate for each audio track when re-encoding is required. Higher bitrates use more space and generally preserve more audio detail.";
    internal const string QualityAssessment = "Run an additional decode/comparison pass after encoding to compare the output with the source. This takes extra time. An assessment failure does not invalidate an otherwise successful output.";
    internal const string ResumeBatch = "Save a checkpoint in the output folder. On the next run, skip only files whose source, settings, and output still pass validation. Failed or interrupted items are retried.";
    internal const string DiscardIfNotSmaller = "After a new temporary MP4 is fully encoded and validated, discard it when its final size is equal to or larger than the source. Only the uncommitted temporary candidate is deleted; source files and existing outputs are not removed.";
    internal const string ResetCheckpoint = "Delete the resume manifest only. Existing MP4 outputs are not deleted or overwritten.";
    internal const string Compare = "Create a short synchronized side-by-side MP4: original on the left and encoded preview on the right. Uses the selected video's Global or Custom profile and does not change batch outputs.";
    internal const string Benchmark = "Test several CPU x265 CRF values on samples from the selected video. VMAF/SSIM checks the worst sample against your threshold. The recommendation is the smallest estimated output among candidates that pass. It changes settings only when you apply it.";
    internal const string EncoderComparison = "Compare x265, NVENC and SVT-AV1 on identical sample windows. Each encoder has its own quality range. The report shows measured VMAF/SSIM, estimated full-file size, and sample encoding speed; it recommends the smallest candidate that meets the quality threshold.";
    internal const string AutoTuneSampleCount = "More samples examine more parts of the video and make the recommendation more representative, but increase benchmark time.";
}
