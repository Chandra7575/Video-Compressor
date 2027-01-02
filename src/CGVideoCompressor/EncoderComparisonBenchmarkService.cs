using System.Diagnostics;
using System.Globalization;

namespace CGVideoCompressor;

internal sealed class EncoderComparisonConfiguration
{
    public bool IncludeX265 { get; init; } = true;
    public bool IncludeNvenc { get; init; } = true;
    public bool IncludeSvtAv1 { get; init; } = true;
    public int X265StartCrf { get; init; } = 24;
    public int X265EndCrf { get; init; } = 28;
    public int NvencStartCq { get; init; } = 22;
    public int NvencEndCq { get; init; } = 26;
    public int SvtAv1StartCrf { get; init; } = 26;
    public int SvtAv1EndCrf { get; init; } = 34;
    public int SampleCount { get; init; } = 2;
    public string MetricMode { get; init; } = "Auto (VMAF → SSIM)";
    public double VmafThreshold { get; init; } = 95.0;
    public double SsimThreshold { get; init; } = 0.985;

    public IReadOnlyList<EncoderComparisonPlan> BuildPlans()
    {
        if (!IncludeX265 && !IncludeNvenc && !IncludeSvtAv1)
            throw new InvalidDataException("Select at least two encoders to compare.");
        if ((IncludeX265 ? 1 : 0) + (IncludeNvenc ? 1 : 0) + (IncludeSvtAv1 ? 1 : 0) < 2)
            throw new InvalidDataException("Select at least two encoders to compare.");
        if (SampleCount is < 1 or > 3)
            throw new InvalidDataException("Choose one to three sample windows.");

        var plans = new List<EncoderComparisonPlan>();
        if (IncludeX265)
            plans.Add(new EncoderComparisonPlan("CPU x265", BuildRange(X265StartCrf, X265EndCrf, 15, 40, 2, "x265 CRF")));
        if (IncludeNvenc)
            plans.Add(new EncoderComparisonPlan("NVIDIA NVENC", BuildRange(NvencStartCq, NvencEndCq, 15, 35, 2, "NVENC CQ")));
        if (IncludeSvtAv1)
            plans.Add(new EncoderComparisonPlan("CPU SVT-AV1", BuildRange(SvtAv1StartCrf, SvtAv1EndCrf, 0, 63, 4, "SVT-AV1 CRF")));
        return plans;
    }

    private static IReadOnlyList<int> BuildRange(int start, int end, int minimum, int maximum, int step, string name)
    {
        if (start < minimum || end > maximum || start >= end || (end - start) % step != 0)
            throw new InvalidDataException($"{name} must be a valid increasing range using steps of {step}.");
        int count = ((end - start) / step) + 1;
        if (count is < 2 or > 5)
            throw new InvalidDataException($"{name} must contain between two and five candidates.");
        return Enumerable.Range(0, count).Select(index => start + index * step).ToArray();
    }
}

internal sealed record EncoderComparisonPlan(string Encoder, IReadOnlyList<int> QualityValues);

internal sealed class EncoderComparisonCandidateResult
{
    public string Encoder { get; init; } = "";
    public int QualityValue { get; init; }
    public string Metric { get; init; } = "";
    public double MinimumScore { get; init; }
    public double AverageScore { get; init; }
    public double Threshold { get; init; }
    public bool MeetsTarget { get; init; }
    public int SampleCount { get; init; }
    public double EstimatedVideoBitrateBps { get; init; }
    public double EstimatedTotalBitrateBps { get; init; }
    public long EstimatedSizeBytes { get; init; }
    public double EncodingSeconds { get; init; }
    public double RealtimeSpeed { get; init; }
    public string Preset { get; init; } = "";
    public string FailureReason { get; init; } = "";

    public bool IsValid => string.IsNullOrWhiteSpace(FailureReason) && SampleCount > 0 && EstimatedSizeBytes > 0;
    public string QualityLabel => Encoder switch
    {
        "NVIDIA NVENC" => $"CQ {QualityValue}",
        "CPU SVT-AV1" => $"CRF {QualityValue}",
        _ => $"CRF {QualityValue}"
    };
    public string EstimatedSizeText => IsValid ? VideoItem.FormatBytes(EstimatedSizeBytes) : "—";
    public string ScoreText => !IsValid ? "Failed" : Metric.Equals("VMAF", StringComparison.OrdinalIgnoreCase)
        ? $"{MinimumScore:0.00} min / {AverageScore:0.00} avg"
        : $"{MinimumScore:0.0000} min / {AverageScore:0.0000} avg";
}

internal sealed class EncoderComparisonBenchmarkResult
{
    public string Metric { get; init; } = "";
    public double Threshold { get; init; }
    public int SampleCount { get; init; }
    public List<EncoderComparisonCandidateResult> Candidates { get; init; } = [];
    public EncoderComparisonCandidateResult? Recommendation => Candidates
        .Where(candidate => candidate.IsValid && candidate.MeetsTarget)
        .OrderBy(candidate => candidate.EstimatedSizeBytes)
        .ThenBy(candidate => candidate.EncodingSeconds)
        .FirstOrDefault();
}

internal static class EncoderComparisonBenchmarkService
{
    private sealed record SampleWindow(double Start, double Duration);
    private sealed record ReferenceSample(string Path, SampleWindow Window, MediaInfo Media);

    public static async Task<EncoderComparisonBenchmarkResult> RunAsync(
        string ffmpegPath,
        string ffprobePath,
        string sourcePath,
        MediaInfo sourceMedia,
        EncodeOptions baseOptions,
        EncoderComparisonConfiguration configuration,
        IProgress<double> progress,
        Action<string> diagnostic,
        CancellationToken cancellationToken)
    {
        if (sourceMedia.DurationSeconds <= 0 || sourceMedia.Width <= 0 || sourceMedia.Height <= 0)
            throw new InvalidDataException("A valid analyzed video is required before comparing encoders.");

        IReadOnlyList<EncoderComparisonPlan> requestedPlans = configuration.BuildPlans();
        var availablePlans = new List<EncoderComparisonPlan>();
        foreach (EncoderComparisonPlan plan in requestedPlans)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string encoderName = plan.Encoder switch
            {
                "NVIDIA NVENC" => "hevc_nvenc",
                "CPU SVT-AV1" => "libsvtav1",
                _ => "libx265"
            };
            if (await FfTools.HasEncoderAsync(ffmpegPath, encoderName, cancellationToken))
                availablePlans.Add(plan);
            else
                diagnostic($"Encoder comparison: skipping {plan.Encoder}; this FFmpeg build does not list {encoderName}.");
        }

        if (availablePlans.Count < 2)
            throw new NotSupportedException("At least two selected encoders must be available in the installed FFmpeg build. Check the Activity log for missing encoder names.");

        HashSet<string> availableFilters = await FfTools.GetAvailableFiltersAsync(ffmpegPath, cancellationToken);
        bool autoMetric = configuration.MetricMode.StartsWith("Auto", StringComparison.OrdinalIgnoreCase);
        bool requestVmaf = autoMetric || configuration.MetricMode.StartsWith("VMAF", StringComparison.OrdinalIgnoreCase);
        bool requestSsim = autoMetric || configuration.MetricMode.StartsWith("SSIM", StringComparison.OrdinalIgnoreCase);
        if (requestVmaf && !availableFilters.Contains("libvmaf") && !autoMetric)
            throw new NotSupportedException("This FFmpeg build does not provide libvmaf. Select Auto or SSIM only.");
        if (requestSsim && !availableFilters.Contains("ssim") && !autoMetric)
            throw new NotSupportedException("This FFmpeg build does not provide the SSIM filter.");
        if (autoMetric && !availableFilters.Contains("libvmaf") && !availableFilters.Contains("ssim"))
            throw new NotSupportedException("This FFmpeg build provides neither libvmaf nor ssim.");

        List<SampleWindow> windows = BuildWindows(sourceMedia.DurationSeconds, configuration.SampleCount);
        string tempFolder = Path.Combine(Path.GetTempPath(), "CGVideoCompressor", "EncoderComparison");
        Directory.CreateDirectory(tempFolder);
        var referenceSamples = new List<ReferenceSample>();
        var results = new List<EncoderComparisonCandidateResult>();
        int candidateCount = availablePlans.Sum(plan => plan.QualityValues.Count);
        int totalUnits = windows.Count + candidateCount * windows.Count * 2;
        int completedUnits = 0;
        string selectedMetric = requestVmaf && availableFilters.Contains("libvmaf") ? "VMAF" : "SSIM";
        double threshold = selectedMetric == "VMAF" ? configuration.VmafThreshold : configuration.SsimThreshold;
        string? resolvedMetric = null;

        void ReportUnitProgress(double percent = 0)
        {
            double value = (completedUnits + Math.Clamp(percent, 0, 100) / 100d) * 100d / totalUnits;
            progress.Report(Math.Clamp(value, 0, 99.5));
        }

        try
        {
            diagnostic($"Encoder comparison: preparing {windows.Count} identical lossless reference sample(s) for {Path.GetFileName(sourcePath)}.");
            for (int index = 0; index < windows.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                SampleWindow window = windows[index];
                string referencePath = Path.Combine(tempFolder, $"reference_{Guid.NewGuid():N}.mkv");
                try
                {
                    await ExtractReferenceSampleAsync(ffmpegPath, sourcePath, sourceMedia, baseOptions, window, referencePath, cancellationToken);
                    MediaInfo referenceMedia = await FfTools.ProbeAsync(ffprobePath, referencePath, cancellationToken);
                    if (referenceMedia.Width <= 0 || referenceMedia.Height <= 0 || referenceMedia.DurationSeconds <= 0)
                        throw new InvalidDataException($"Reference sample {index + 1} has invalid video metadata.");
                    await EnsureVideoFramesAsync(ffprobePath, referencePath, cancellationToken);
                    referenceSamples.Add(new ReferenceSample(referencePath, window, referenceMedia));
                    diagnostic($"Encoder comparison: reference {index + 1}/{windows.Count} ready ({referenceMedia.ResolutionText}, {referenceMedia.DurationText}, {referenceMedia.FpsText} FPS).");
                }
                catch
                {
                    TryDelete(referencePath);
                    throw;
                }
                completedUnits++;
                ReportUnitProgress();
            }

            foreach (EncoderComparisonPlan plan in availablePlans)
            {
                foreach (int qualityValue in plan.QualityValues)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    EncodeOptions candidateOptions = WithQualityValue(baseOptions, plan.Encoder, qualityValue);
                    string preset = plan.Encoder switch
                    {
                        "NVIDIA NVENC" => $"NVENC {candidateOptions.NvencPreset}",
                        "CPU SVT-AV1" => $"SVT-AV1 preset {candidateOptions.SvtAv1Preset}",
                        _ => $"x265 {candidateOptions.X265Preset}"
                    };
                    diagnostic($"Encoder comparison: testing {plan.Encoder} {QualityLabel(plan.Encoder, qualityValue)} using {preset}.");
                    var scores = new List<double>();
                    var videoRates = new List<double>();
                    double encodeSeconds = 0;
                    double testedMediaSeconds = 0;
                    string failure = "";

                    for (int sampleIndex = 0; sampleIndex < referenceSamples.Count; sampleIndex++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        ReferenceSample reference = referenceSamples[sampleIndex];
                        string encodedPath = Path.Combine(tempFolder, $"candidate_{Guid.NewGuid():N}.mp4");
                        try
                        {
                            MediaInfo videoOnlyMedia = CloneWithoutAudio(sourceMedia);
                            var encodeProgress = new Progress<double>(ReportUnitProgress);
                            Stopwatch encodeWatch = Stopwatch.StartNew();
                            await FfTools.EncodeAsync(
                                ffmpegPath, sourcePath, encodedPath, videoOnlyMedia, candidateOptions, audioCopy: false,
                                encodeProgress, diagnostic, cancellationToken, reference.Window.Start, reference.Window.Duration);
                            encodeWatch.Stop();
                            encodeSeconds += encodeWatch.Elapsed.TotalSeconds;
                            completedUnits++;
                            ReportUnitProgress();

                            MediaInfo encodedMedia = await FfTools.ProbeAsync(ffprobePath, encodedPath, cancellationToken);
                            if (encodedMedia.Width <= 0 || encodedMedia.Height <= 0 || encodedMedia.DurationSeconds <= 0)
                                throw new InvalidDataException("Encoded comparison sample has invalid video metadata.");
                            await EnsureVideoFramesAsync(ffprobePath, encodedPath, cancellationToken);
                            if (encodedMedia.Width != reference.Media.Width || encodedMedia.Height != reference.Media.Height)
                                throw new InvalidDataException("Encoded and reference sample dimensions do not match.");

                            string currentMetricMode = resolvedMetric switch
                            {
                                "VMAF" => "VMAF only",
                                "SSIM" => "SSIM only",
                                _ => configuration.MetricMode
                            };
                            var qualityProgress = new Progress<double>(ReportUnitProgress);
                            QualityAssessmentResult quality = await FfTools.MeasureQualityAsync(
                                ffmpegPath, reference.Path, encodedPath, encodedMedia, currentMetricMode,
                                availableFilters, qualityProgress, diagnostic, cancellationToken);
                            if (resolvedMetric is null)
                            {
                                resolvedMetric = quality.Metric;
                                selectedMetric = resolvedMetric;
                                threshold = selectedMetric == "VMAF" ? configuration.VmafThreshold : configuration.SsimThreshold;
                                diagnostic($"Encoder comparison: using {resolvedMetric}; minimum score target is {threshold.ToString("0.####", CultureInfo.InvariantCulture)}.");
                            }
                            else if (!quality.Metric.Equals(resolvedMetric, StringComparison.OrdinalIgnoreCase))
                            {
                                throw new InvalidDataException($"Quality metric changed from {resolvedMetric} to {quality.Metric}; encoder scores cannot be compared safely.");
                            }

                            scores.Add(quality.Score);
                            double sampleDuration = encodedMedia.DurationSeconds > 0 ? encodedMedia.DurationSeconds : reference.Window.Duration;
                            testedMediaSeconds += sampleDuration;
                            long sampleBytes = new FileInfo(encodedPath).Length;
                            double measuredVideoRate = encodedMedia.Bitrate > 0
                                ? encodedMedia.Bitrate
                                : sampleDuration > 0 ? sampleBytes * 8d / sampleDuration : 0;
                            if (measuredVideoRate <= 0)
                                throw new InvalidDataException("The benchmark sample did not report a usable video bitrate or file size.");
                            videoRates.Add(measuredVideoRate);
                            diagnostic($"Encoder comparison: {plan.Encoder} {QualityLabel(plan.Encoder, qualityValue)}, sample {sampleIndex + 1}: {quality.DisplayText}, {SampleEstimate.FormatBitrate(measuredVideoRate)}.");
                        }
                        catch (OperationCanceledException) { throw; }
                        catch (Exception ex)
                        {
                            failure = ex.Message;
                            diagnostic($"Encoder comparison: {plan.Encoder} {QualityLabel(plan.Encoder, qualityValue)}, sample {sampleIndex + 1} failed: {ex.Message}");
                            break;
                        }
                        finally
                        {
                            completedUnits += scores.Count > sampleIndex ? 1 : 0;
                            ReportUnitProgress();
                            TryDelete(encodedPath);
                        }
                    }

                    if (string.IsNullOrWhiteSpace(failure) &&
                        scores.Count == referenceSamples.Count &&
                        videoRates.Count == referenceSamples.Count)
                    {
                        double videoBitrate = Median(videoRates);
                        double audioBitrate = EstimateAudioBitrate(sourceMedia, baseOptions);
                        double totalBitrate = videoBitrate + audioBitrate;
                        long estimatedSize = SafeToLong(totalBitrate * sourceMedia.DurationSeconds / 8d * 1.012d);
                        double average = scores.Average();
                        double minimum = scores.Min();
                        results.Add(new EncoderComparisonCandidateResult
                        {
                            Encoder = plan.Encoder,
                            QualityValue = qualityValue,
                            Metric = resolvedMetric ?? selectedMetric,
                            MinimumScore = minimum,
                            AverageScore = average,
                            Threshold = threshold,
                            MeetsTarget = minimum >= threshold,
                            SampleCount = scores.Count,
                            EstimatedVideoBitrateBps = videoBitrate,
                            EstimatedTotalBitrateBps = totalBitrate,
                            EstimatedSizeBytes = estimatedSize,
                            EncodingSeconds = encodeSeconds,
                            RealtimeSpeed = encodeSeconds > 0 ? testedMediaSeconds / encodeSeconds : 0,
                            Preset = preset
                        });
                    }
                    else
                    {
                        results.Add(new EncoderComparisonCandidateResult
                        {
                            Encoder = plan.Encoder,
                            QualityValue = qualityValue,
                            Metric = resolvedMetric ?? selectedMetric,
                            Preset = preset,
                            EncodingSeconds = encodeSeconds,
                            FailureReason = string.IsNullOrWhiteSpace(failure) ? "One or more sample windows failed." : failure
                        });
                    }
                }
            }

            if (resolvedMetric is null || results.All(candidate => !candidate.IsValid))
                throw new InvalidOperationException("No encoder produced a valid quality score. Check the Activity log for FFmpeg diagnostics.");

            progress.Report(100);
            return new EncoderComparisonBenchmarkResult
            {
                Metric = resolvedMetric,
                Threshold = threshold,
                SampleCount = referenceSamples.Count,
                Candidates = results
            };
        }
        finally
        {
            foreach (ReferenceSample sample in referenceSamples) TryDelete(sample.Path);
        }
    }

    public static EncodeOptions WithCandidate(EncodeOptions source, EncoderComparisonCandidateResult candidate) =>
        WithQualityValue(source, candidate.Encoder, candidate.QualityValue);

    private static EncodeOptions WithQualityValue(EncodeOptions source, string encoder, int value) => new()
    {
        Encoder = encoder,
        Resolution = source.Resolution,
        FrameRateMode = source.FrameRateMode,
        Crf = encoder == "CPU x265" ? Math.Clamp(value, 15, 40) : source.Crf,
        NvencCq = encoder == "NVIDIA NVENC" ? Math.Clamp(value, 15, 35) : source.NvencCq,
        SvtAv1Crf = encoder == "CPU SVT-AV1" ? Math.Clamp(value, 0, 63) : source.SvtAv1Crf,
        X265Preset = source.X265Preset,
        X265ContentProfile = source.X265ContentProfile,
        NvencPreset = source.NvencPreset,
        SvtAv1Preset = source.SvtAv1Preset,
        GopSeconds = source.GopSeconds,
        FastStart = source.FastStart,
        AudioMode = source.AudioMode,
        AudioGainPercent = source.AudioGainPercent,
        PeakLimiterEnabled = source.PeakLimiterEnabled,
        LoudnessTargetLufs = source.LoudnessTargetLufs,
        TruePeakTargetDbtp = source.TruePeakTargetDbtp,
        AudioBitrateKbps = source.AudioBitrateKbps
    };

    private static MediaInfo CloneWithoutAudio(MediaInfo media) => new()
    {
        VideoCodec = media.VideoCodec,
        Width = media.Width,
        Height = media.Height,
        FrameRate = media.FrameRate,
        DurationSeconds = media.DurationSeconds,
        Bitrate = media.Bitrate,
        AudioStreamCount = 0,
        AudioStreams = []
    };

    private static double EstimateAudioBitrate(MediaInfo media, EncodeOptions options)
    {
        if (media.AudioStreamCount <= 0) return 0;
        if (options.RequiresAudioProcessing)
            return Math.Max(0, media.AudioStreamCount * Math.Clamp(options.AudioBitrateKbps, 64, 512) * 1000d);
        double measured = media.AudioStreams.Sum(track => Math.Max(0, track.BitrateBps));
        int missing = Math.Max(0, media.AudioStreamCount - media.AudioStreams.Count(track => track.BitrateBps > 0));
        return measured + missing * 160_000d;
    }

    private static async Task ExtractReferenceSampleAsync(
        string ffmpegPath,
        string sourcePath,
        MediaInfo sourceMedia,
        EncodeOptions options,
        SampleWindow window,
        string outputPath,
        CancellationToken cancellationToken)
    {
        var args = new List<string> { "-hide_banner", "-loglevel", "error", "-y" };
        bool accurateTsSeek = window.Start > 0 && Path.GetExtension(sourcePath).Equals(".ts", StringComparison.OrdinalIgnoreCase);
        if (window.Start > 0 && !accurateTsSeek)
            args.AddRange(["-ss", window.Start.ToString("0.###", CultureInfo.InvariantCulture)]);
        args.AddRange(["-i", sourcePath]);
        if (window.Start > 0 && accurateTsSeek)
            args.AddRange(["-ss", window.Start.ToString("0.###", CultureInfo.InvariantCulture)]);
        args.AddRange(["-t", window.Duration.ToString("0.###", CultureInfo.InvariantCulture), "-map", "0:v:0", "-an"]);
        string filters = BuildVideoFilters(sourceMedia, options);
        args.AddRange(["-vf", string.IsNullOrWhiteSpace(filters) ? "format=yuv420p" : filters + ",format=yuv420p"]);
        bool force2997 = FrameRateModes.ShouldForce2997(options.FrameRateMode, sourceMedia.FrameRate);
        args.AddRange([
            "-fps_mode", force2997 ? "cfr" : "passthrough",
            "-c:v", "ffv1", "-level", "3", "-pix_fmt", "yuv420p",
            "-f", "matroska", outputPath
        ]);
        ProcessResult result = await FfTools.RunCaptureAsync(ffmpegPath, args, cancellationToken);
        if (result.ExitCode != 0)
            throw new FfmpegException(FirstUsefulLine(result.StandardError, "Could not create the lossless encoder-comparison reference sample."),
                result.ExitCode, result.StandardError);
    }

    private static string BuildVideoFilters(MediaInfo media, EncodeOptions options)
    {
        var filters = new List<string>();
        if (options.Resolution.Equals("720p", StringComparison.OrdinalIgnoreCase))
            filters.Add("scale=w='if(gte(iw,ih),min(1280,iw),min(720,iw))':h='if(gte(iw,ih),min(720,ih),min(1280,ih))':force_original_aspect_ratio=decrease:force_divisible_by=2:flags=lanczos");
        if (FrameRateModes.ShouldForce2997(options.FrameRateMode, media.FrameRate))
            filters.Add("fps=30000/1001");
        return string.Join(",", filters);
    }

    private static async Task EnsureVideoFramesAsync(string ffprobePath, string path, CancellationToken cancellationToken)
    {
        ProcessResult result = await FfTools.RunCaptureAsync(ffprobePath,
            ["-v", "error", "-select_streams", "v:0", "-count_frames", "-show_entries", "stream=nb_read_frames", "-of", "default=noprint_wrappers=1:nokey=1", path],
            cancellationToken);
        if (result.ExitCode != 0 ||
            !long.TryParse(result.StandardOutput.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long frames) ||
            frames <= 0)
            throw new InvalidDataException("A comparison sample contains no decodable video frames.");
    }

    private static List<SampleWindow> BuildWindows(double duration, int requestedCount)
    {
        double sampleDuration = Math.Min(4.0, duration);
        if (duration <= 4.05) return [new SampleWindow(0, duration)];
        double[] positions = requestedCount switch
        {
            1 => [0.50],
            2 => [0.20, 0.80],
            _ => [0.10, 0.50, 0.90]
        };
        var windows = new List<SampleWindow>();
        foreach (double position in positions)
        {
            double start = Math.Clamp(duration * position - sampleDuration / 2d, 0d, Math.Max(0d, duration - sampleDuration));
            if (windows.Any(window => Math.Abs(window.Start - start) < sampleDuration * 0.75d)) continue;
            windows.Add(new SampleWindow(start, sampleDuration));
        }
        return windows.Count > 0 ? windows : [new SampleWindow(0, sampleDuration)];
    }

    private static double Median(List<double> values)
    {
        double[] sorted = values.OrderBy(value => value).ToArray();
        if (sorted.Length == 0) return 0;
        return sorted.Length % 2 == 1 ? sorted[sorted.Length / 2] : (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2d;
    }

    private static long SafeToLong(double value)
    {
        if (!double.IsFinite(value) || value <= 0) return 0;
        return value >= long.MaxValue ? long.MaxValue : (long)Math.Round(value);
    }

    private static string QualityLabel(string encoder, int value) => encoder == "NVIDIA NVENC" ? $"CQ {value}" : $"CRF {value}";

    private static string FirstUsefulLine(string text, string fallback)
    {
        foreach (string line in text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (line.Length > 0 && !line.StartsWith("[", StringComparison.Ordinal))
                return line.Length > 240 ? line[..240] : line;
        }
        return fallback;
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }
}
