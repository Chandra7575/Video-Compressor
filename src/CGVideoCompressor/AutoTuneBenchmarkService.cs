using System.Globalization;

namespace CGVideoCompressor;

internal sealed class AutoTuneConfiguration
{
    public int StartCrf { get; init; } = 22;
    public int EndCrf { get; init; } = 28;
    public int CrfStep { get; init; } = 2;
    public int SampleCount { get; init; } = 3;
    public string MetricMode { get; init; } = "Auto (VMAF → SSIM)";
    public double VmafThreshold { get; init; } = 95.0;
    public double SsimThreshold { get; init; } = 0.985;

    public IReadOnlyList<int> GetCandidates()
    {
        if (CrfStep < 1 || StartCrf < 15 || EndCrf > 40 || StartCrf > EndCrf)
            throw new InvalidDataException("The CRF range is invalid.");
        if ((EndCrf - StartCrf) % CrfStep != 0)
            throw new InvalidDataException("The CRF range must divide evenly by the selected step.");
        int count = ((EndCrf - StartCrf) / CrfStep) + 1;
        if (count is < 2 or > 8)
            throw new InvalidDataException("Choose between 2 and 8 CRF candidates.");
        return Enumerable.Range(0, count).Select(index => StartCrf + index * CrfStep).ToArray();
    }
}

internal sealed class AutoTuneCandidateResult
{
    public int Crf { get; init; }
    public string Metric { get; init; } = "";
    public double AverageScore { get; init; }
    public double MinimumScore { get; init; }
    public double Threshold { get; init; }
    public bool MeetsTarget { get; init; }
    public int SampleCount { get; init; }
    public double EstimatedVideoBitrateBps { get; init; }
    public double EstimatedTotalBitrateBps { get; init; }
    public long EstimatedSizeBytes { get; init; }
    public string FailureReason { get; init; } = "";
    public bool IsValid => string.IsNullOrWhiteSpace(FailureReason) && SampleCount > 0 && EstimatedSizeBytes > 0;
    public string ScoreText => IsValid
        ? Metric.Equals("VMAF", StringComparison.OrdinalIgnoreCase)
            ? $"{MinimumScore:0.00} min / {AverageScore:0.00} avg"
            : $"{MinimumScore:0.0000} min / {AverageScore:0.0000} avg"
        : "Failed";
    public string EstimatedSizeText => IsValid ? VideoItem.FormatBytes(EstimatedSizeBytes) : "—";
}

internal sealed class AutoTuneBenchmarkResult
{
    public string Metric { get; init; } = "";
    public double Threshold { get; init; }
    public string X265Preset { get; init; } = "slow";
    public string X265ContentProfile { get; init; } = X265ContentProfiles.Standard;
    public int SampleCount { get; init; }
    public List<AutoTuneCandidateResult> Candidates { get; init; } = [];
    public AutoTuneCandidateResult? Recommendation => Candidates
        .Where(candidate => candidate.IsValid && candidate.MeetsTarget)
        .OrderBy(candidate => candidate.EstimatedSizeBytes)
        .ThenByDescending(candidate => candidate.Crf)
        .FirstOrDefault();
}

internal static class AutoTuneBenchmarkService
{
    private sealed record SampleWindow(double Start, double Duration);
    private sealed record ReferenceSample(string Path, SampleWindow Window, MediaInfo Media);

    public static async Task<AutoTuneBenchmarkResult> RunAsync(
        string ffmpegPath,
        string ffprobePath,
        string sourcePath,
        MediaInfo sourceMedia,
        EncodeOptions baseOptions,
        AutoTuneConfiguration configuration,
        IProgress<double> progress,
        Action<string> diagnostic,
        CancellationToken cancellationToken)
    {
        if (sourceMedia.DurationSeconds <= 0 || sourceMedia.Width <= 0 || sourceMedia.Height <= 0)
            throw new InvalidDataException("A valid analyzed video is required before benchmarking.");
        if (!baseOptions.Encoder.Equals("CPU x265", StringComparison.OrdinalIgnoreCase) &&
            !baseOptions.Encoder.Equals("NVIDIA NVENC", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The selected encoder is not supported by the benchmark.");

        IReadOnlyList<int> candidates = configuration.GetCandidates();
        int sampleCount = Math.Clamp(configuration.SampleCount, 1, 3);
        HashSet<string> availableFilters = await FfTools.GetAvailableFiltersAsync(ffmpegPath, cancellationToken);
        bool autoMetric = configuration.MetricMode.StartsWith("Auto", StringComparison.OrdinalIgnoreCase);
        bool requestVmaf = autoMetric || configuration.MetricMode.StartsWith("VMAF", StringComparison.OrdinalIgnoreCase);
        bool requestSsim = configuration.MetricMode.StartsWith("SSIM", StringComparison.OrdinalIgnoreCase);
        if (requestVmaf && !availableFilters.Contains("libvmaf") && !autoMetric)
            throw new NotSupportedException("This FFmpeg build does not provide libvmaf. Select Auto or SSIM only.");
        if (requestSsim && !availableFilters.Contains("ssim"))
            throw new NotSupportedException("This FFmpeg build does not provide the SSIM filter.");
        if (autoMetric && !availableFilters.Contains("libvmaf") && !availableFilters.Contains("ssim"))
            throw new NotSupportedException("This FFmpeg build provides neither libvmaf nor ssim.");

        List<SampleWindow> windows = BuildWindows(sourceMedia.DurationSeconds, sampleCount);
        string tempFolder = Path.Combine(Path.GetTempPath(), "CGVideoCompressor", "AutoTune");
        Directory.CreateDirectory(tempFolder);
        var referenceSamples = new List<ReferenceSample>();
        var results = new List<AutoTuneCandidateResult>();
        string selectedMetricName = requestVmaf && availableFilters.Contains("libvmaf") ? "VMAF" : "SSIM";
        double selectedThreshold = selectedMetricName == "VMAF" ? configuration.VmafThreshold : configuration.SsimThreshold;
        int totalUnits = windows.Count + (candidates.Count * windows.Count * 2);
        int completedUnits = 0;

        try
        {
            diagnostic($"Auto-Tune: preparing {windows.Count} synchronized lossless reference sample(s) for {Path.GetFileName(sourcePath)}.");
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
                    diagnostic($"Auto-Tune: reference sample {index + 1}/{windows.Count} ready ({referenceMedia.Width}×{referenceMedia.Height}, {referenceMedia.DurationText}, {referenceMedia.FpsText} FPS).");
                }
                catch
                {
                    TryDelete(referencePath);
                    throw;
                }
                completedUnits++;
                progress.Report(completedUnits * 100d / totalUnits);
            }

            string? resolvedMetric = null;
            foreach (int crf in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                diagnostic($"Auto-Tune: testing x265 CRF {crf}, preset {baseOptions.X265Preset}, profile {X265ContentProfiles.Normalize(baseOptions.X265ContentProfile)}.");
                var scores = new List<double>();
                var videoRates = new List<double>();
                string failure = "";
                string metricForCandidate = resolvedMetric ?? selectedMetricName;

                for (int sampleIndex = 0; sampleIndex < referenceSamples.Count; sampleIndex++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    ReferenceSample reference = referenceSamples[sampleIndex];
                    string encodedPath = Path.Combine(tempFolder, $"candidate_{crf}_{Guid.NewGuid():N}.mp4");
                    try
                    {
                        EncodeOptions candidateOptions = CloneAsX265(baseOptions, crf);
                        MediaInfo videoOnlyMedia = CloneWithoutAudio(sourceMedia);
                        double baseProgress = (completedUnits / (double)totalUnits) * 100d;
                        double encodeWeight = 100d / totalUnits;
                        var encodeProgress = new Progress<double>(value =>
                            progress.Report(Math.Clamp(baseProgress + encodeWeight * Math.Clamp(value, 0, 100) / 100d, 0, 99.5)));
                        await FfTools.EncodeAsync(
                            ffmpegPath, sourcePath, encodedPath, videoOnlyMedia, candidateOptions, audioCopy: false,
                            encodeProgress, diagnostic, cancellationToken, reference.Window.Start, reference.Window.Duration);
                        completedUnits++;
                        progress.Report(completedUnits * 100d / totalUnits);

                        MediaInfo encodedMedia = await FfTools.ProbeAsync(ffprobePath, encodedPath, cancellationToken);
                        if (encodedMedia.Width <= 0 || encodedMedia.Height <= 0 || encodedMedia.DurationSeconds <= 0)
                            throw new InvalidDataException("Encoded benchmark sample has invalid video metadata.");
                        await EnsureVideoFramesAsync(ffprobePath, encodedPath, cancellationToken);
                        if (encodedMedia.Width != reference.Media.Width || encodedMedia.Height != reference.Media.Height)
                            throw new InvalidDataException("Encoded and reference sample dimensions do not match.");

                        string currentMetricMode = resolvedMetric switch
                        {
                            "VMAF" => "VMAF only",
                            "SSIM" => "SSIM only",
                            _ => configuration.MetricMode
                        };
                        double qualityStart = completedUnits / (double)totalUnits * 100d;
                        var qualityProgress = new Progress<double>(value =>
                        {
                            double remaining = 100d / totalUnits;
                            progress.Report(Math.Clamp(qualityStart + remaining * Math.Clamp(value, 0, 100) / 100d, 0, 99.5));
                        });
                        QualityAssessmentResult quality = await FfTools.MeasureQualityAsync(
                            ffmpegPath, reference.Path, encodedPath, encodedMedia, currentMetricMode,
                            availableFilters, qualityProgress, diagnostic, cancellationToken);

                        if (resolvedMetric is null)
                        {
                            resolvedMetric = quality.Metric;
                            selectedMetricName = quality.Metric;
                            selectedThreshold = selectedMetricName == "VMAF" ? configuration.VmafThreshold : configuration.SsimThreshold;
                            metricForCandidate = resolvedMetric;
                            diagnostic($"Auto-Tune: using {resolvedMetric} with target {selectedThreshold.ToString("0.####", CultureInfo.InvariantCulture)}.");
                        }
                        else if (!quality.Metric.Equals(resolvedMetric, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidDataException($"Quality metric changed from {resolvedMetric} to {quality.Metric}; candidate scores cannot be compared safely.");
                        }

                        scores.Add(quality.Score);
                        completedUnits++;
                        progress.Report(completedUnits * 100d / totalUnits);
                        double sampleDuration = encodedMedia.DurationSeconds > 0 ? encodedMedia.DurationSeconds : reference.Window.Duration;
                        long sampleBytes = new FileInfo(encodedPath).Length;
                        // Prefer FFprobe's video-stream bitrate to avoid extrapolating the
                        // per-file MP4 header/index overhead from a short sample. Fall back
                        // to video-only file bytes when the muxer does not report stream rate.
                        double measuredVideoRate = encodedMedia.Bitrate > 0
                            ? encodedMedia.Bitrate
                            : sampleBytes * 8d / sampleDuration;
                        videoRates.Add(measuredVideoRate);
                        diagnostic($"Auto-Tune: CRF {crf}, sample {sampleIndex + 1}: {quality.DisplayText}, video-only sample rate {SampleEstimate.FormatBitrate(videoRates[^1])}.");
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        failure = ex.Message;
                        diagnostic($"Auto-Tune: CRF {crf} sample {sampleIndex + 1} failed: {ex.Message}");
                        completedUnits++;
                        progress.Report(completedUnits * 100d / totalUnits);
                        break;
                    }
                    finally { TryDelete(encodedPath); }
                }

                if (string.IsNullOrWhiteSpace(failure) && scores.Count == referenceSamples.Count && videoRates.Count == referenceSamples.Count)
                {
                    double averageScore = scores.Average();
                    double minimumScore = scores.Min();
                    double videoBitrate = Median(videoRates);
                    double audioBitrate = EstimateAudioBitrate(sourceMedia, baseOptions);
                    double totalBitrate = videoBitrate + audioBitrate;
                    long sizeBytes = SafeToLong(totalBitrate * sourceMedia.DurationSeconds / 8d * 1.012d);
                    results.Add(new AutoTuneCandidateResult
                    {
                        Crf = crf,
                        Metric = metricForCandidate,
                        AverageScore = averageScore,
                        MinimumScore = minimumScore,
                        Threshold = selectedThreshold,
                        MeetsTarget = minimumScore >= selectedThreshold,
                        SampleCount = scores.Count,
                        EstimatedVideoBitrateBps = videoBitrate,
                        EstimatedTotalBitrateBps = totalBitrate,
                        EstimatedSizeBytes = sizeBytes
                    });
                }
                else
                {
                    results.Add(new AutoTuneCandidateResult { Crf = crf, Metric = resolvedMetric ?? selectedMetricName, FailureReason = failure.Length == 0 ? "One or more samples failed." : failure });
                }
            }

            if (resolvedMetric is null)
                throw new InvalidOperationException("No benchmark candidate produced a valid quality score. Check the FFmpeg quality-filter support and diagnostics.");
            if (results.All(candidate => !candidate.IsValid))
                throw new InvalidOperationException("All x265 benchmark candidates failed. See the Activity / diagnostics log for details.");

            progress.Report(100d);
            return new AutoTuneBenchmarkResult
            {
                Metric = resolvedMetric,
                Threshold = selectedThreshold,
                X265Preset = baseOptions.X265Preset,
                X265ContentProfile = X265ContentProfiles.Normalize(baseOptions.X265ContentProfile),
                SampleCount = referenceSamples.Count,
                Candidates = results
            };
        }
        finally
        {
            foreach (ReferenceSample sample in referenceSamples) TryDelete(sample.Path);
        }
    }

    public static EncodeOptions WithRecommendation(EncodeOptions source, int crf) => CloneAsX265(source, crf);

    private static EncodeOptions CloneAsX265(EncodeOptions source, int crf) => new()
    {
        Encoder = "CPU x265",
        Resolution = source.Resolution,
        FrameRateMode = source.FrameRateMode,
        Crf = Math.Clamp(crf, 15, 40),
        NvencCq = source.NvencCq,
        SvtAv1Crf = source.SvtAv1Crf,
        SvtAv1Preset = source.SvtAv1Preset,
        X265Preset = source.X265Preset,
        X265ContentProfile = X265ContentProfiles.Normalize(source.X265ContentProfile),
        NvencPreset = source.NvencPreset,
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
        args.AddRange([
            "-t", window.Duration.ToString("0.###", CultureInfo.InvariantCulture),
            "-map", "0:v:0", "-an"
        ]);
        string filters = BuildVideoFilters(sourceMedia, options);
        if (!string.IsNullOrWhiteSpace(filters)) args.AddRange(["-vf", filters + ",format=yuv420p"]);
        else args.AddRange(["-vf", "format=yuv420p"]);
        bool force2997 = FrameRateModes.ShouldForce2997(options.FrameRateMode, sourceMedia.FrameRate);
        args.AddRange(["-fps_mode", force2997 ? "cfr" : "passthrough", "-c:v", "ffv1", "-level", "3", "-pix_fmt", "yuv420p", "-f", "matroska", outputPath]);
        ProcessResult result = await FfTools.RunCaptureAsync(ffmpegPath, args, cancellationToken);
        if (result.ExitCode != 0)
            throw new FfmpegException(FirstUsefulLine(result.StandardError, "Could not create lossless benchmark reference sample."), result.ExitCode, result.StandardError);
    }

    private static string BuildVideoFilters(MediaInfo media, EncodeOptions options)
    {
        var filters = new List<string>();
        if (options.Resolution.Equals("720p", StringComparison.OrdinalIgnoreCase))
            filters.Add("scale=w='if(gte(iw,ih),min(1280,iw),min(720,iw))':h='if(gte(iw,ih),min(720,ih),min(1280,ih))':force_original_aspect_ratio=decrease:force_divisible_by=2:flags=lanczos");
        if (FrameRateModes.ShouldForce2997(options.FrameRateMode, media.FrameRate)) filters.Add("fps=30000/1001");
        return string.Join(",", filters);
    }

    private static async Task EnsureVideoFramesAsync(string ffprobePath, string path, CancellationToken cancellationToken)
    {
        ProcessResult result = await FfTools.RunCaptureAsync(ffprobePath,
        ["-v", "error", "-select_streams", "v:0", "-count_frames", "-show_entries", "stream=nb_read_frames", "-of", "default=noprint_wrappers=1:nokey=1", path],
            cancellationToken);
        if (result.ExitCode != 0 || !long.TryParse(result.StandardOutput.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long frames) || frames <= 0)
            throw new InvalidDataException("A benchmark sample contains no decodable video frames.");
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
        double[] ordered = values.OrderBy(value => value).ToArray();
        if (ordered.Length == 0) return 0;
        return ordered.Length % 2 == 1 ? ordered[ordered.Length / 2] : (ordered[ordered.Length / 2 - 1] + ordered[ordered.Length / 2]) / 2d;
    }

    private static long SafeToLong(double value)
    {
        if (!double.IsFinite(value) || value <= 0) return 0;
        return value >= long.MaxValue ? long.MaxValue : (long)Math.Round(value);
    }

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
