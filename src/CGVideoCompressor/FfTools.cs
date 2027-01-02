using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CGVideoCompressor;

internal static class FfTools
{
    public static string? ResolveExecutable(string name)
    {
        string exeName = OperatingSystem.IsWindows() ? $"{name}.exe" : name;
        string baseDir = AppContext.BaseDirectory;

        // Prefer a complete app-local pair, then a complete per-user managed pair.
        // Avoid mixing an app-local ffmpeg.exe with a managed ffprobe.exe after a partial manual copy.
        string appLocalBin = Path.Combine(baseDir, "tools", "ffmpeg", "bin");
        if (File.Exists(Path.Combine(appLocalBin, "ffmpeg.exe")) && File.Exists(Path.Combine(appLocalBin, "ffprobe.exe")))
        {
            string localCandidate = Path.Combine(appLocalBin, exeName);
            if (File.Exists(localCandidate)) return localCandidate;
        }

        string managedBin = FfmpegDependencyManager.ManagedBinDirectory;
        if (File.Exists(Path.Combine(managedBin, "ffmpeg.exe")) && File.Exists(Path.Combine(managedBin, "ffprobe.exe")))
        {
            string managedCandidate = Path.Combine(managedBin, exeName);
            if (File.Exists(managedCandidate)) return managedCandidate;
        }

        string[] candidates =
        [
            Path.Combine(baseDir, exeName),
            Path.Combine(baseDir, "tools", exeName),
            Path.Combine(baseDir, "ffmpeg", "bin", exeName)
        ];
        foreach (string candidate in candidates)
            if (File.Exists(candidate)) return candidate;

        string? pathValue = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathValue))
        {
            foreach (string part in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    string candidate = Path.Combine(part.Trim().Trim('"'), exeName);
                    if (File.Exists(candidate)) return candidate;
                }
                catch { /* Ignore malformed PATH entries. */ }
            }
        }
        return null;
    }

    public static async Task<MediaInfo> ProbeAsync(string ffprobePath, string inputPath, CancellationToken cancellationToken)
    {
        ProcessResult result = await RunCaptureAsync(ffprobePath,
        [
            "-v", "error",
            "-show_entries", "format=duration,bit_rate:stream=codec_type,codec_name,width,height,avg_frame_rate,r_frame_rate,duration,bit_rate,sample_rate,channels,channel_layout",
            "-of", "json", inputPath
        ], cancellationToken);

        if (result.ExitCode != 0)
            throw new InvalidOperationException(FirstUsefulLine(result.StandardError, "FFprobe could not read this file."));

        using JsonDocument document = JsonDocument.Parse(result.StandardOutput);
        JsonElement root = document.RootElement;
        JsonElement streams = root.TryGetProperty("streams", out JsonElement streamElement) ? streamElement : default;
        JsonElement? video = null;
        int audioCount = 0;
        var audioStreams = new List<AudioStreamInfo>();
        if (streams.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement stream in streams.EnumerateArray())
            {
                string type = GetString(stream, "codec_type");
                if (type.Equals("video", StringComparison.OrdinalIgnoreCase) && video is null)
                    video = stream;
                else if (type.Equals("audio", StringComparison.OrdinalIgnoreCase))
                {
                    audioStreams.Add(new AudioStreamInfo
                    {
                        AudioOrdinal = audioCount,
                        SampleRate = Math.Clamp(GetInt(stream, "sample_rate", 48_000), 8_000, 192_000),
                        Channels = GetInt(stream, "channels"),
                        ChannelLayout = GetString(stream, "channel_layout"),
                        BitrateBps = ParseLong(GetString(stream, "bit_rate"))
                    });
                    audioCount++;
                }
            }
        }

        if (video is null) throw new InvalidOperationException("No video stream was found.");
        JsonElement v = video.Value;
        double duration = 0;
        long formatBitrate = 0;
        if (root.TryGetProperty("format", out JsonElement format))
        {
            duration = ParseDouble(GetString(format, "duration"));
            formatBitrate = ParseLong(GetString(format, "bit_rate"));
        }
        long streamBitrate = ParseLong(GetString(v, "bit_rate"));
        double streamDuration = ParseDouble(GetString(v, "duration"));
        if (duration <= 0) duration = streamDuration;
        double fps = ParseRational(GetString(v, "avg_frame_rate"));
        if (fps <= 0) fps = ParseRational(GetString(v, "r_frame_rate"));

        return new MediaInfo
        {
            VideoCodec = GetString(v, "codec_name", "unknown"),
            Width = GetInt(v, "width"),
            Height = GetInt(v, "height"),
            FrameRate = fps,
            DurationSeconds = duration,
            Bitrate = streamBitrate > 0 ? streamBitrate : formatBitrate,
            AudioStreamCount = audioCount,
            AudioStreams = audioStreams
        };
    }

    public static async Task<ProcessResult> RunCaptureAsync(string executable, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        using Process process = CreateProcess(executable, arguments);
        try
        {
            if (!process.Start()) throw new InvalidOperationException($"Could not start {Path.GetFileName(executable)}.");
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException($"Could not start {Path.GetFileName(executable)}: {ex.Message}", ex);
        }

        using CancellationTokenRegistration registration = cancellationToken.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
        });

        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync(cancellationToken); }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            throw;
        }
        return new ProcessResult
        {
            ExitCode = process.ExitCode,
            StandardOutput = await stdoutTask,
            StandardError = await stderrTask
        };
    }

    public static async Task EncodeAsync(
        string ffmpegPath,
        string inputPath,
        string outputPath,
        MediaInfo media,
        EncodeOptions options,
        bool audioCopy,
        IProgress<double> progress,
        Action<string> diagnostic,
        CancellationToken cancellationToken,
        double? sampleStartSeconds = null,
        double? sampleDurationSeconds = null)
    {
        IReadOnlyList<LoudnessMeasurement>? loudnessMeasurements = null;
        // Audio processing always wins over a requested stream-copy attempt. This keeps
        // callers from accidentally bypassing gain/normalization and ensures the EBU
        // measurement pass runs whenever EBU R128 is the effective audio mode.
        bool effectiveAudioCopy = audioCopy && options.CanCopyAudio;
        bool processAudio = options.RequiresAudioProcessing && media.AudioStreamCount > 0;
        if (processAudio && options.AudioMode.Equals("EBU R128", StringComparison.OrdinalIgnoreCase))
        {
            diagnostic($"Analyzing EBU R128 loudness for {media.AudioStreamCount} audio track(s) before encoding...");
            loudnessMeasurements = await MeasureLoudnessAsync(
                ffmpegPath, inputPath, media, options, sampleStartSeconds, sampleDurationSeconds,
                diagnostic, cancellationToken);
        }

        List<string> args = BuildEncodeArguments(inputPath, outputPath, media, options, effectiveAudioCopy,
            sampleStartSeconds, sampleDurationSeconds, loudnessMeasurements);
        using Process process = CreateProcess(ffmpegPath, args);
        if (!process.Start()) throw new InvalidOperationException("FFmpeg could not be started.");

        using CancellationTokenRegistration registration = cancellationToken.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
        });

        Task<string> stderrTask = process.StandardError.ReadToEndAsync();
        try
        {
            string? line;
            while ((line = await process.StandardOutput.ReadLineAsync()) is not null)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int separator = line.IndexOf('=');
                if (separator <= 0) continue;
                string key = line[..separator];
                string value = line[(separator + 1)..];
                double progressDuration = sampleDurationSeconds is > 0 ? sampleDurationSeconds.Value : media.DurationSeconds;
                if (key.Equals("out_time", StringComparison.OrdinalIgnoreCase) && TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out TimeSpan elapsed) && progressDuration > 0)
                {
                    double percent = Math.Clamp(elapsed.TotalSeconds / progressDuration * 100d, 0d, 99.5d);
                    progress.Report(percent);
                }
                else if (key.Equals("progress", StringComparison.OrdinalIgnoreCase) && value.Equals("end", StringComparison.OrdinalIgnoreCase))
                {
                    progress.Report(100d);
                }
            }
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            throw;
        }

        string stderr = await stderrTask;
        if (process.ExitCode != 0)
        {
            diagnostic(stderr);
            throw new FfmpegException(FirstUsefulLine(stderr, "FFmpeg encoding failed."), process.ExitCode, stderr);
        }
        if (!string.IsNullOrWhiteSpace(stderr)) diagnostic(stderr);
    }

    public static async Task<string> CreateComparisonPreviewAsync(
        string ffmpegPath,
        string ffprobePath,
        string sourcePath,
        MediaInfo sourceMedia,
        EncodeOptions options,
        double startSeconds,
        double durationSeconds,
        string comparisonOutputPath,
        IProgress<double> progress,
        Action<string> diagnostic,
        CancellationToken cancellationToken)
    {
        if (sourceMedia.Width <= 0 || sourceMedia.Height <= 0 || sourceMedia.DurationSeconds <= 0)
            throw new InvalidDataException("A valid analyzed video is required to create a comparison preview.");
        if (!await HasEncoderAsync(ffmpegPath, "libx264", cancellationToken))
            throw new NotSupportedException("This FFmpeg build does not include libx264, which is required to create the side-by-side MP4 preview.");
        if (!await HasEncoderAsync(ffmpegPath, "ffv1", cancellationToken))
            throw new NotSupportedException("This FFmpeg build does not include FFV1, which is required for a lossless temporary reference segment.");
        if (!double.IsFinite(startSeconds) || !double.IsFinite(durationSeconds) || startSeconds < 0 || durationSeconds <= 0 || startSeconds + durationSeconds > sourceMedia.DurationSeconds + 0.05)
            throw new ArgumentOutOfRangeException(nameof(durationSeconds), "The selected preview time range is outside the source video.");

        string previewFolder = Path.GetDirectoryName(comparisonOutputPath)
            ?? throw new InvalidOperationException("The comparison output folder is invalid.");
        Directory.CreateDirectory(previewFolder);
        string token = Guid.NewGuid().ToString("N");
        string encodedSamplePath = Path.Combine(previewFolder, $".cgvc-preview-encoded-{token}.mp4");
        string referencePath = Path.Combine(previewFolder, $".cgvc-preview-reference-{token}.mkv");
        string partialComparisonPath = comparisonOutputPath + ".partial.mp4";

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            diagnostic($"Comparison: encoding {durationSeconds:0.##} seconds from {startSeconds:0.##} seconds using this video's effective profile...");

            MediaInfo sampleMedia = new()
            {
                VideoCodec = sourceMedia.VideoCodec,
                Width = sourceMedia.Width,
                Height = sourceMedia.Height,
                FrameRate = sourceMedia.FrameRate,
                DurationSeconds = durationSeconds,
                AudioStreamCount = sourceMedia.AudioStreamCount,
                AudioStreams = sourceMedia.AudioStreams.Select(audio => new AudioStreamInfo
                {
                    AudioOrdinal = audio.AudioOrdinal,
                    SampleRate = audio.SampleRate,
                    Channels = audio.Channels,
                    ChannelLayout = audio.ChannelLayout,
                        BitrateBps = audio.BitrateBps
                }).ToList()
            };

            bool sampleEncoded = false;
            Exception? lastEncodeError = null;
            string actualEncoder = options.Encoder;
            string[] encoderAttempts = options.Encoder switch
            {
                "NVIDIA NVENC" => ["NVIDIA NVENC", "CPU x265"],
                "CPU SVT-AV1" => ["CPU SVT-AV1"],
                _ => ["CPU x265"]
            };

            foreach (string encoder in encoderAttempts)
            {
                bool retryCpu = false;
                bool[] audioAttempts = sourceMedia.AudioStreamCount > 0 && !options.RequiresAudioProcessing
                    ? [true, false]
                    : [false];

                foreach (bool audioCopy in audioAttempts)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    TryDeleteFile(encodedSamplePath);
                    EncodeOptions encodeOptions = CloneForEncoder(options, encoder);
                    var encodeProgress = new Progress<double>(percent => progress.Report(Math.Clamp(percent, 0, 100) * 0.58));
                    try
                    {
                        await EncodeAsync(ffmpegPath, sourcePath, encodedSamplePath, sampleMedia, encodeOptions,
                            audioCopy, encodeProgress, diagnostic, cancellationToken, startSeconds, durationSeconds);
                        sampleEncoded = true;
                        actualEncoder = encoder;
                        break;
                    }
                    catch (FfmpegException ex)
                    {
                        lastEncodeError = ex;
                        TryDeleteFile(encodedSamplePath);
                        if (audioCopy && sourceMedia.AudioStreamCount > 0 && ShouldRetryAudioAsAac(ex))
                        {
                            diagnostic("Comparison preview: source audio is not accepted by the MP4 muxer; retrying preview audio as AAC.");
                            continue;
                        }
                        if (encoder.Equals("NVIDIA NVENC", StringComparison.OrdinalIgnoreCase) && LooksLikeNvencFailure(ex))
                        {
                            diagnostic("Comparison preview: NVENC could not initialize; retrying the sample with CPU x265.");
                            retryCpu = true;
                            break;
                        }
                        throw;
                    }
                }

                if (sampleEncoded) break;
                if (!retryCpu && lastEncodeError is not null) throw lastEncodeError;
            }

            if (!sampleEncoded)
                throw lastEncodeError ?? new InvalidOperationException("The comparison sample could not be encoded.");

            MediaInfo encodedMedia = await ProbeAsync(ffprobePath, encodedSamplePath, cancellationToken);
            if (encodedMedia.Width <= 0 || encodedMedia.Height <= 0 || encodedMedia.DurationSeconds <= 0)
                throw new InvalidDataException("The encoded comparison sample has invalid video metadata.");
            await EnsureVideoFramesAsync(ffprobePath, encodedSamplePath, cancellationToken);
            diagnostic($"Comparison sample encoded with {actualEncoder}: {encodedMedia.ResolutionText} at {encodedMedia.FpsText} FPS; {encodedMedia.AudioStreamCount} audio track(s).");

            (int paneWidth, int paneHeight) = GetComparisonPaneSize(encodedMedia.Width, encodedMedia.Height);
            double compareFps = encodedMedia.FrameRate > 0 && encodedMedia.FrameRate <= 240
                ? encodedMedia.FrameRate
                : (sourceMedia.FrameRate > 0 && sourceMedia.FrameRate <= 240 ? sourceMedia.FrameRate : 30d);
            string fpsText = compareFps.ToString("0.######", CultureInfo.InvariantCulture);
            string scalePadFps =
                $"scale={paneWidth}:{paneHeight}:force_original_aspect_ratio=decrease:flags=lanczos," +
                $"pad={paneWidth}:{paneHeight}:(ow-iw)/2:(oh-ih)/2:color=black,setsar=1,fps={fpsText},format=yuv420p";

            diagnostic("Comparison: extracting a synchronized reference segment from the original source...");
            var referenceArgs = new List<string>
            {
                "-hide_banner", "-loglevel", "warning", "-y",
                "-progress", "pipe:1", "-nostats", "-stats_period", "0.5"
            };
            bool isTs = Path.GetExtension(sourcePath).Equals(".ts", StringComparison.OrdinalIgnoreCase);
            if (!isTs)
                referenceArgs.AddRange(["-ss", startSeconds.ToString("0.###", CultureInfo.InvariantCulture)]);
            referenceArgs.AddRange(["-i", sourcePath]);
            if (isTs)
                referenceArgs.AddRange(["-ss", startSeconds.ToString("0.###", CultureInfo.InvariantCulture)]);
            referenceArgs.AddRange([
                "-t", durationSeconds.ToString("0.###", CultureInfo.InvariantCulture),
                "-map", "0:v:0", "-an", "-vf", scalePadFps,
                "-fps_mode", "cfr", "-c:v", "ffv1", "-level", "3", "-pix_fmt", "yuv420p",
                "-f", "matroska", referencePath
            ]);

            ProcessResult referenceResult = await RunWithProgressAsync(ffmpegPath, referenceArgs, durationSeconds,
                value => progress.Report(58d + value * 0.18d / 100d), cancellationToken);
            if (referenceResult.ExitCode != 0)
                throw new FfmpegException(FirstUsefulLine(referenceResult.StandardError, "Could not extract the original reference segment."),
                    referenceResult.ExitCode, referenceResult.StandardError);
            MediaInfo referenceMedia = await ProbeAsync(ffprobePath, referencePath, cancellationToken);
            if (referenceMedia.Width != paneWidth || referenceMedia.Height != paneHeight || referenceMedia.DurationSeconds <= 0)
                throw new InvalidDataException("The original reference segment has unexpected dimensions or duration.");
            await EnsureVideoFramesAsync(ffprobePath, referencePath, cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            diagnostic("Comparison: composing Original (left) and Compressed (right) into one synchronized MP4...");
            string rightFilter =
                $"scale={paneWidth}:{paneHeight}:force_original_aspect_ratio=decrease:flags=lanczos," +
                $"pad={paneWidth}:{paneHeight}:(ow-iw)/2:(oh-ih)/2:color=black,setsar=1,fps={fpsText},format=yuv420p";
            string graph =
                $"[0:v:0]settb=AVTB,setpts=PTS-STARTPTS,format=yuv420p[left];" +
                $"[1:v:0]settb=AVTB,setpts=PTS-STARTPTS,{rightFilter}[right];" +
                $"[left][right]hstack=inputs=2:shortest=1,drawbox=x={paneWidth - 1}:y=0:w=2:h=ih:color=white@0.9:t=fill,fps={fpsText},format=yuv420p[comparison]";
            var composeArgs = new List<string>
            {
                "-hide_banner", "-loglevel", "warning", "-y",
                "-progress", "pipe:1", "-nostats", "-stats_period", "0.5",
                "-i", referencePath, "-i", encodedSamplePath,
                "-filter_complex", graph,
                "-map", "[comparison]", "-map", "1:a?",
                "-t", durationSeconds.ToString("0.###", CultureInfo.InvariantCulture),
                "-c:v", "libx264", "-preset", "medium", "-crf", "12", "-pix_fmt", "yuv420p",
                "-c:a", "copy", "-movflags", "+faststart",
                "-metadata", "title", "Original (left) vs Compressed (right)",
                "-metadata", "comment", "Synchronized side-by-side review preview generated by CG Video Compressor.",
                "-f", "mp4", partialComparisonPath
            };
            ProcessResult composeResult = await RunWithProgressAsync(ffmpegPath, composeArgs, durationSeconds,
                value => progress.Report(76d + value * 0.24d / 100d), cancellationToken);
            if (composeResult.ExitCode != 0)
                throw new FfmpegException(FirstUsefulLine(composeResult.StandardError, "Could not compose the side-by-side comparison."),
                    composeResult.ExitCode, composeResult.StandardError);

            MediaInfo comparisonMedia = await ProbeAsync(ffprobePath, partialComparisonPath, cancellationToken);
            if (comparisonMedia.Width != paneWidth * 2 || comparisonMedia.Height != paneHeight || comparisonMedia.DurationSeconds <= 0)
                throw new InvalidDataException("The side-by-side comparison output did not pass metadata validation.");
            if (comparisonMedia.AudioStreamCount != encodedMedia.AudioStreamCount)
                throw new InvalidDataException("The comparison preview did not retain the processed preview audio-track count.");
            await EnsureVideoFramesAsync(ffprobePath, partialComparisonPath, cancellationToken);

            if (File.Exists(comparisonOutputPath))
                throw new IOException("The comparison output already exists; it was not overwritten.");
            File.Move(partialComparisonPath, comparisonOutputPath);
            progress.Report(100d);
            diagnostic($"Comparison preview ready: {paneWidth * 2}×{paneHeight}, {comparisonMedia.FpsText} FPS, {comparisonMedia.AudioStreamCount} audio track(s).");
            return comparisonOutputPath;
        }
        catch
        {
            TryDeleteFile(partialComparisonPath);
            throw;
        }
        finally
        {
            TryDeleteFile(encodedSamplePath);
            TryDeleteFile(referencePath);
        }
    }

    private static (int Width, int Height) GetComparisonPaneSize(int sourceWidth, int sourceHeight)
    {
        bool landscape = sourceWidth > sourceHeight;
        int maxWidth = landscape ? 1280 : 720;
        int maxHeight = landscape ? 720 : 1280;
        double factor = Math.Min(1d, Math.Min(maxWidth / (double)sourceWidth, maxHeight / (double)sourceHeight));
        int width = Math.Max(2, ((int)Math.Floor(sourceWidth * factor)) & ~1);
        int height = Math.Max(2, ((int)Math.Floor(sourceHeight * factor)) & ~1);
        return (width, height);
    }

    private static async Task<ProcessResult> RunWithProgressAsync(
        string executable,
        IReadOnlyList<string> arguments,
        double expectedDurationSeconds,
        Action<double> reportProgress,
        CancellationToken cancellationToken)
    {
        using Process process = CreateProcess(executable, arguments);
        try
        {
            if (!process.Start()) throw new InvalidOperationException($"Could not start {Path.GetFileName(executable)}.");
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException($"Could not start {Path.GetFileName(executable)}: {ex.Message}", ex);
        }

        using CancellationTokenRegistration registration = cancellationToken.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
        });
        Task<string> stderrTask = process.StandardError.ReadToEndAsync();
        try
        {
            string? line;
            while ((line = await process.StandardOutput.ReadLineAsync()) is not null)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int separator = line.IndexOf('=');
                if (separator <= 0) continue;
                string key = line[..separator];
                string value = line[(separator + 1)..];
                if (key.Equals("out_time", StringComparison.OrdinalIgnoreCase) &&
                    TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out TimeSpan elapsed) && expectedDurationSeconds > 0)
                {
                    reportProgress(Math.Clamp(elapsed.TotalSeconds / expectedDurationSeconds * 100d, 0d, 99.5d));
                }
                else if (key.Equals("progress", StringComparison.OrdinalIgnoreCase) && value.Equals("end", StringComparison.OrdinalIgnoreCase))
                {
                    reportProgress(100d);
                }
            }
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            throw;
        }

        string stderr = await stderrTask;
        return new ProcessResult
        {
            ExitCode = process.ExitCode,
            StandardOutput = "",
            StandardError = stderr
        };
    }

    public static async Task<SampleEstimate> EstimateOutputAsync(
        string ffmpegPath,
        string ffprobePath,
        string inputPath,
        MediaInfo media,
        EncodeOptions options,
        IProgress<double> progress,
        Action<string> diagnostic,
        CancellationToken cancellationToken)
    {
        if (media.DurationSeconds <= 0)
            throw new InvalidOperationException("A valid duration is required before estimating output size.");

        List<(double Start, double Duration)> windows = BuildEstimateWindows(media.DurationSeconds);
        var sampleRates = new List<double>();
        var encodersUsed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool usedAacFallback = false;
        string tempFolder = Path.Combine(Path.GetTempPath(), "CGVideoCompressor", "Estimates");
        Directory.CreateDirectory(tempFolder);

        for (int index = 0; index < windows.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            (double start, double duration) = windows[index];
            string samplePath = Path.Combine(tempFolder, $"estimate_{Guid.NewGuid():N}.mp4");
            bool encoded = false;
            Exception? lastError = null;
            try
            {
                string[] encoderAttempts = options.Encoder switch
                {
                    "NVIDIA NVENC" => ["NVIDIA NVENC", "CPU x265"],
                    "CPU SVT-AV1" => ["CPU SVT-AV1"],
                    _ => ["CPU x265"]
                };

                foreach (string encoder in encoderAttempts)
                {
                    bool retryWithCpu = false;
                    bool[] audioAttempts = media.AudioStreamCount > 0
                        ? options.RequiresAudioProcessing ? [false] : [true, false]
                        : [false];
                    foreach (bool audioCopy in audioAttempts)
                    {
                        EncodeOptions sampleOptions = CloneForEncoder(options, encoder);
                        var sampleMedia = new MediaInfo
                        {
                            VideoCodec = media.VideoCodec,
                            Width = media.Width,
                            Height = media.Height,
                            FrameRate = media.FrameRate,
                            DurationSeconds = duration,
                            AudioStreamCount = media.AudioStreamCount,
                            AudioStreams = media.AudioStreams.Select(audio => new AudioStreamInfo
                            {
                                AudioOrdinal = audio.AudioOrdinal,
                                SampleRate = audio.SampleRate,
                                Channels = audio.Channels,
                                ChannelLayout = audio.ChannelLayout,
                        BitrateBps = audio.BitrateBps
                            }).ToList()
                        };
                        var sampleProgress = new Progress<double>(percent =>
                        {
                            double overall = (index + Math.Clamp(percent, 0, 100) / 100d) / windows.Count * 100d;
                            progress.Report(overall);
                        });

                        try
                        {
                            await EncodeAsync(
                                ffmpegPath, inputPath, samplePath, sampleMedia, sampleOptions, audioCopy,
                                sampleProgress, diagnostic, cancellationToken, start, duration);
                            encoded = true;
                            encodersUsed.Add(encoder);
                            usedAacFallback |= !audioCopy && media.AudioStreamCount > 0 && !options.RequiresAudioProcessing;
                            break;
                        }
                        catch (FfmpegException ex)
                        {
                            lastError = ex;
                            TryDeleteFile(samplePath);
                            if (audioCopy && media.AudioStreamCount > 0 && ShouldRetryAudioAsAac(ex))
                            {
                                diagnostic($"Estimate sample {index + 1}: audio stream-copy unsupported; retrying sample with AAC.");
                                continue;
                            }
                            if (encoder.Equals("NVIDIA NVENC", StringComparison.OrdinalIgnoreCase) && LooksLikeNvencFailure(ex))
                            {
                                diagnostic($"Estimate sample {index + 1}: NVENC unavailable; retrying estimate sample with CPU x265.");
                                retryWithCpu = true;
                                break;
                            }
                            throw;
                        }
                    }

                    if (encoded) break;
                    if (!retryWithCpu && lastError is not null) throw lastError;
                }

                if (!encoded)
                    throw lastError ?? new InvalidOperationException("No estimate sample was encoded.");

                var fileInfo = new FileInfo(samplePath);
                if (!fileInfo.Exists || fileInfo.Length <= 0)
                    throw new InvalidDataException("FFmpeg did not produce a valid estimate sample.");

                MediaInfo sampleOutput = await ProbeAsync(ffprobePath, samplePath, cancellationToken);
                if (sampleOutput.Width <= 0 || sampleOutput.Height <= 0)
                    throw new InvalidDataException("The estimate sample does not contain a valid video stream.");
                await EnsureVideoFramesAsync(ffprobePath, samplePath, cancellationToken);

                double measuredDuration = sampleOutput.DurationSeconds > 0 ? sampleOutput.DurationSeconds : duration;
                if (measuredDuration <= 0)
                    throw new InvalidDataException("Could not determine the duration of an encoded estimate sample.");

                double bitrate = fileInfo.Length * 8d / measuredDuration;
                if (!double.IsFinite(bitrate) || bitrate <= 0)
                    throw new InvalidDataException("The estimate sample produced an invalid bitrate measurement.");
                sampleRates.Add(bitrate);
                progress.Report((index + 1d) / windows.Count * 100d);
            }
            finally
            {
                TryDeleteFile(samplePath);
            }
        }

        if (sampleRates.Count == 0)
            throw new InvalidOperationException("No valid estimate samples were measured.");

        double[] sorted = sampleRates.OrderBy(value => value).ToArray();
        double median = sorted.Length % 2 == 1
            ? sorted[sorted.Length / 2]
            : (sorted[sorted.Length / 2 - 1] + sorted[sorted.Length / 2]) / 2d;
        long predicted = SafeToLong(median * media.DurationSeconds / 8d);
        long low = SafeToLong(sorted[0] * media.DurationSeconds / 8d);
        long high = SafeToLong(sorted[^1] * media.DurationSeconds / 8d);

        progress.Report(100d);
        return new SampleEstimate
        {
            SampleCount = sampleRates.Count,
            EstimatedBitrateBps = median,
            MinimumSampleBitrateBps = sorted[0],
            MaximumSampleBitrateBps = sorted[^1],
            EstimatedSizeBytes = predicted,
            MinimumSizeBytes = Math.Min(low, predicted),
            MaximumSizeBytes = Math.Max(high, predicted),
            EncoderUsed = encodersUsed.Count == 0 ? options.Encoder : string.Join(" + ", encodersUsed.OrderBy(value => value, StringComparer.OrdinalIgnoreCase)),
            UsedAacFallback = usedAacFallback,
            Method = windows.Count == 1 && media.DurationSeconds <= 12
                ? "Full short-clip sample"
                : $"{windows.Count}-point sample estimate"
        };
    }

    public static async Task<HashSet<string>> GetAvailableFiltersAsync(string ffmpegPath, CancellationToken cancellationToken)
    {
        ProcessResult result = await RunCaptureAsync(ffmpegPath, ["-hide_banner", "-filters"], cancellationToken);
        if (result.ExitCode != 0)
            throw new InvalidOperationException(FirstUsefulLine(result.StandardError, "Could not query FFmpeg filters."));

        var available = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in (result.StandardOutput + Environment.NewLine + result.StandardError).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string[] fields = line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (string field in fields)
                if (field.Equals("libvmaf", StringComparison.OrdinalIgnoreCase) || field.Equals("ssim", StringComparison.OrdinalIgnoreCase))
                    available.Add(field);
        }
        return available;
    }

    public static async Task<QualityAssessmentResult> MeasureQualityAsync(
        string ffmpegPath,
        string sourcePath,
        string outputPath,
        MediaInfo outputMedia,
        string metricMode,
        HashSet<string> availableFilters,
        IProgress<double> progress,
        Action<string> diagnostic,
        CancellationToken cancellationToken)
    {
        bool auto = metricMode.StartsWith("Auto", StringComparison.OrdinalIgnoreCase);
        bool wantsVmaf = auto || metricMode.StartsWith("VMAF", StringComparison.OrdinalIgnoreCase);
        bool wantsSsim = auto || metricMode.StartsWith("SSIM", StringComparison.OrdinalIgnoreCase);

        if (wantsVmaf && availableFilters.Contains("libvmaf"))
        {
            try
            {
                return await RunQualityMetricAsync(ffmpegPath, sourcePath, outputPath, outputMedia, "VMAF", progress, diagnostic, cancellationToken);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) when (auto && availableFilters.Contains("ssim"))
            {
                diagnostic("VMAF assessment was unavailable or failed; falling back to SSIM: " + ex.Message);
            }
        }
        else if (wantsVmaf && !auto)
        {
            throw new NotSupportedException("This FFmpeg build does not include the libvmaf filter. Select Auto or SSIM only, or install an FFmpeg build compiled with libvmaf.");
        }

        if (wantsSsim && availableFilters.Contains("ssim"))
            return await RunQualityMetricAsync(ffmpegPath, sourcePath, outputPath, outputMedia, "SSIM", progress, diagnostic, cancellationToken);

        if (auto)
            throw new NotSupportedException("This FFmpeg build has neither libvmaf nor ssim available; quality assessment was skipped.");
        throw new NotSupportedException("This FFmpeg build does not include the selected quality filter.");
    }

    private static async Task<QualityAssessmentResult> RunQualityMetricAsync(
        string ffmpegPath,
        string sourcePath,
        string outputPath,
        MediaInfo outputMedia,
        string metric,
        IProgress<double> progress,
        Action<string> diagnostic,
        CancellationToken cancellationToken)
    {
        if (outputMedia.Width <= 0 || outputMedia.Height <= 0)
            throw new InvalidDataException("Cannot assess quality because the encoded output dimensions are unavailable.");

        // FFmpeg's libvmaf expects input 0 to be the distorted video and input 1
        // to be the reference. We therefore supply output first and source second.
        // The source is resized to the actual encoded dimensions before comparison.
        string graph =
            $"[0:v:0]settb=AVTB,setpts=PTS-STARTPTS,format=yuv420p[dist];" +
            $"[1:v:0]scale={outputMedia.Width}:{outputMedia.Height}:flags=bicubic,setsar=1,settb=AVTB,setpts=PTS-STARTPTS,format=yuv420p[ref];" +
            (metric.Equals("VMAF", StringComparison.OrdinalIgnoreCase)
                ? "[dist][ref]libvmaf=log_fmt=json:shortest=1[quality]"
                : "[dist][ref]ssim=shortest=1[quality]");

        var arguments = new List<string>
        {
            "-hide_banner", "-loglevel", "info",
            "-progress", "pipe:1", "-nostats", "-stats_period", "0.5",
            "-i", outputPath,
            "-i", sourcePath,
            "-filter_complex", graph,
            "-map", "[quality]", "-an", "-f", "null", "-"
        };

        using Process process = CreateProcess(ffmpegPath, arguments);
        try
        {
            if (!process.Start()) throw new InvalidOperationException("FFmpeg could not be started for quality assessment.");
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException("Could not start FFmpeg quality assessment: " + ex.Message, ex);
        }

        using CancellationTokenRegistration registration = cancellationToken.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
        });

        Task<string> stderrTask = process.StandardError.ReadToEndAsync();
        try
        {
            string? line;
            while ((line = await process.StandardOutput.ReadLineAsync()) is not null)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int separator = line.IndexOf('=');
                if (separator <= 0) continue;
                string key = line[..separator];
                string value = line[(separator + 1)..];
                if (key.Equals("out_time", StringComparison.OrdinalIgnoreCase) &&
                    TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out TimeSpan elapsed) && outputMedia.DurationSeconds > 0)
                {
                    double percent = Math.Clamp(elapsed.TotalSeconds / outputMedia.DurationSeconds * 100d, 0d, 99.5d);
                    progress.Report(percent);
                }
                else if (key.Equals("progress", StringComparison.OrdinalIgnoreCase) && value.Equals("end", StringComparison.OrdinalIgnoreCase))
                {
                    progress.Report(100d);
                }
            }
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            throw;
        }

        string stderr = await stderrTask;
        diagnostic($"{metric} diagnostics for {Path.GetFileName(sourcePath)}:\n{stderr}");
        if (process.ExitCode != 0)
            throw new FfmpegException(FirstUsefulLine(stderr, $"FFmpeg {metric} quality assessment failed."), process.ExitCode, stderr);

        Match scoreMatch = metric.Equals("VMAF", StringComparison.OrdinalIgnoreCase)
            ? Regex.Match(stderr, @"VMAF score:\s*([0-9]+(?:\.[0-9]+)?)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
            : Regex.Match(stderr, @"All:\s*([0-9]*\.?[0-9]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (!scoreMatch.Success || !double.TryParse(scoreMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double score) || !double.IsFinite(score))
            throw new InvalidDataException($"FFmpeg completed the {metric} pass but did not report a readable score.");
        if (metric.Equals("SSIM", StringComparison.OrdinalIgnoreCase) && (score < 0 || score > 1.0001))
            throw new InvalidDataException($"FFmpeg returned an out-of-range SSIM score: {score}.");
        if (metric.Equals("VMAF", StringComparison.OrdinalIgnoreCase) && (score < 0 || score > 100))
            throw new InvalidDataException($"FFmpeg returned an out-of-range VMAF score: {score}.");

        return new QualityAssessmentResult { Metric = metric, Score = score, OutputPath = outputPath };
    }

    private static async Task EnsureVideoFramesAsync(string ffprobePath, string samplePath, CancellationToken cancellationToken)
    {
        ProcessResult result = await RunCaptureAsync(ffprobePath,
        [
            "-v", "error", "-select_streams", "v:0", "-count_frames",
            "-show_entries", "stream=nb_read_frames",
            "-of", "default=noprint_wrappers=1:nokey=1", samplePath
        ], cancellationToken);

        if (result.ExitCode != 0 || !long.TryParse(result.StandardOutput.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long frameCount) || frameCount <= 0)
            throw new InvalidDataException("The sample contains no decodable video frames; it was rejected during validation.");
    }

    private static List<(double Start, double Duration)> BuildEstimateWindows(double totalDuration)
    {
        if (totalDuration <= 12)
            return [(0, totalDuration)];

        const double sampleDuration = 4.0;
        double[] positions = totalDuration <= 24
            ? [0.10, 0.50, 0.85]
            : [0.05, 0.25, 0.45, 0.65, 0.90];

        var windows = new List<(double Start, double Duration)>();
        foreach (double position in positions)
        {
            double start = Math.Clamp(totalDuration * position, 0, Math.Max(0, totalDuration - sampleDuration));
            if (windows.Any(window => Math.Abs(window.Start - start) < sampleDuration))
                continue;
            windows.Add((start, Math.Min(sampleDuration, totalDuration - start)));
        }
        return windows.Count > 0 ? windows : [(0, Math.Min(sampleDuration, totalDuration))];
    }

    private static EncodeOptions CloneForEncoder(EncodeOptions source, string encoder) => new()
    {
        Encoder = encoder,
        Resolution = source.Resolution,
        FrameRateMode = source.FrameRateMode,
        Crf = source.Crf,
        NvencCq = source.NvencCq,
        SvtAv1Crf = source.SvtAv1Crf,
        SvtAv1Preset = source.SvtAv1Preset,
        X265Preset = source.X265Preset,
        X265ContentProfile = source.X265ContentProfile,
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

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static long SafeToLong(double value)
    {
        if (!double.IsFinite(value) || value <= 0) return 0;
        return value >= long.MaxValue ? long.MaxValue : (long)Math.Round(value);
    }

    public static List<string> BuildEncodeArguments(
        string inputPath,
        string outputPath,
        MediaInfo media,
        EncodeOptions options,
        bool audioCopy,
        double? sampleStartSeconds = null,
        double? sampleDurationSeconds = null,
        IReadOnlyList<LoudnessMeasurement>? loudnessMeasurements = null)
    {
        var args = new List<string>
        {
            "-hide_banner", "-loglevel", "warning", "-y",
            "-progress", "pipe:1", "-nostats", "-stats_period", "0.5"
        };
        // MPEG-TS files can have non-zero start timestamps and discontinuities. Fast
        // input-side seeking can land on audio without video at later sample positions.
        // Use accurate output-side seeking for TS samples (decode-and-discard); retain
        // fast input-side seeking for MP4 samples.
        bool accurateTsSampleSeek = sampleStartSeconds is > 0 &&
            Path.GetExtension(inputPath).Equals(".ts", StringComparison.OrdinalIgnoreCase);
        if (sampleStartSeconds is double seek && seek > 0 && !accurateTsSampleSeek)
            args.AddRange(["-ss", seek.ToString("0.###", CultureInfo.InvariantCulture)]);
        args.AddRange(["-i", inputPath]);
        if (sampleStartSeconds is double tsSeek && tsSeek > 0 && accurateTsSampleSeek)
            args.AddRange(["-ss", tsSeek.ToString("0.###", CultureInfo.InvariantCulture)]);
        if (sampleDurationSeconds is double sampleDuration && sampleDuration > 0)
            args.AddRange(["-t", sampleDuration.ToString("0.###", CultureInfo.InvariantCulture)]);
        args.AddRange([
            "-map", "0:v:0",
            "-map", "0:a?",
            "-map_metadata", "0",
            "-map_chapters", "0",
            "-sn", "-dn"
        ]);

        var filters = new List<string>();
        if (options.Resolution.Equals("720p", StringComparison.OrdinalIgnoreCase))
        {
            filters.Add("scale=w='if(gte(iw,ih),min(1280,iw),min(720,iw))':h='if(gte(iw,ih),min(720,ih),min(1280,ih))':force_original_aspect_ratio=decrease:force_divisible_by=2:flags=lanczos");
        }

        bool force2997 = FrameRateModes.ShouldForce2997(options.FrameRateMode, media.FrameRate);
        if (force2997) filters.Add("fps=30000/1001");
        if (filters.Count > 0) { args.Add("-vf"); args.Add(string.Join(",", filters)); }
        // Keep source FPS intentionally adds no fps filter and uses passthrough.
        // FFmpeg therefore retains each decoded frame's presentation timestamp/cadence,
        // including irregular intervals from variable-frame-rate (VFR) sources.
        args.AddRange(["-fps_mode", force2997 ? "cfr" : "passthrough"]);

        double gopFps = force2997 ? 29.97003 : (media.FrameRate > 0 ? media.FrameRate : 30);
        int gopFrames = Math.Clamp((int)Math.Round(gopFps * options.GopSeconds), 1, 1000);
        if (options.Encoder.Equals("NVIDIA NVENC", StringComparison.OrdinalIgnoreCase))
        {
            args.AddRange(["-c:v", "hevc_nvenc", "-preset", options.NvencPreset, "-rc", "vbr", "-cq", options.NvencCq.ToString(CultureInfo.InvariantCulture), "-b:v", "0", "-g", gopFrames.ToString(CultureInfo.InvariantCulture), "-forced-idr", "1"]);
        }
        else if (options.Encoder.Equals("CPU SVT-AV1", StringComparison.OrdinalIgnoreCase))
        {
            // FFmpeg's libsvtav1 wrapper exposes CRF 0–63 and VOD presets 0–11.
            args.AddRange(["-c:v", "libsvtav1", "-preset", Math.Clamp(options.SvtAv1Preset, 0, 11).ToString(CultureInfo.InvariantCulture),
                "-crf", Math.Clamp(options.SvtAv1Crf, 0, 63).ToString(CultureInfo.InvariantCulture),
                "-g", gopFrames.ToString(CultureInfo.InvariantCulture)]);
        }
        else
        {
            string x265Params = X265ContentProfiles.BuildX265Params(options.X265ContentProfile);
            args.AddRange(["-c:v", "libx265", "-preset", options.X265Preset, "-crf", options.Crf.ToString(CultureInfo.InvariantCulture), "-g", gopFrames.ToString(CultureInfo.InvariantCulture), "-x265-params", x265Params]);
        }

        // MP4 uses hvc1 for HEVC. FFmpeg selects the av01 tag for AV1 automatically.
        if (!options.Encoder.Equals("CPU SVT-AV1", StringComparison.OrdinalIgnoreCase))
            args.AddRange(["-tag:v", "hvc1"]);
        if (media.AudioStreamCount > 0)
        {
            bool canCopyAudio = audioCopy && options.CanCopyAudio;
            if (canCopyAudio)
            {
                args.AddRange(["-c:a", "copy"]);
            }
            else
            {
                args.AddRange(["-c:a", "aac", "-b:a", $"{Math.Clamp(options.AudioBitrateKbps, 64, 512)}k"]);
                if (options.RequiresAudioProcessing)
                {
                    int audioCount = Math.Max(media.AudioStreamCount, media.AudioStreams.Count);
                    for (int ordinal = 0; ordinal < audioCount; ordinal++)
                    {
                        int sampleRate = ordinal < media.AudioStreams.Count
                            ? Math.Clamp(media.AudioStreams[ordinal].SampleRate, 8_000, 192_000)
                            : 48_000;
                        string? audioFilter = BuildAudioFilter(options, ordinal, sampleRate, loudnessMeasurements);
                        if (!string.IsNullOrWhiteSpace(audioFilter))
                            args.AddRange([$"-filter:a:{ordinal}", audioFilter]);
                    }
                }
            }
        }
        else args.Add("-an");

        if (options.FastStart) args.AddRange(["-movflags", "+faststart"]);
        args.AddRange(["-f", "mp4", outputPath]);
        return args;
    }

    private static string? BuildAudioFilter(
        EncodeOptions options,
        int audioOrdinal,
        int originalSampleRate,
        IReadOnlyList<LoudnessMeasurement>? loudnessMeasurements)
    {
        if (options.AudioMode.Equals("Gain (%)", StringComparison.OrdinalIgnoreCase))
        {
            if (options.AudioGainPercent == 100) return null;
            double gain = Math.Clamp(options.AudioGainPercent, 0, 200) / 100d;
            var chain = new List<string> { $"volume={gain.ToString("0.###", CultureInfo.InvariantCulture)}" };
            if (gain > 1d && options.PeakLimiterEnabled)
            {
                // Leave 2.5 dB of extra headroom before AAC encoding because lossy
                // encoding can create true-peak regrowth. FFmpeg's alimiter accepts
                // linear sample limits; 192 kHz oversampling improves inter-sample peak capture.
                double gainPreEncodeCeilingDb = Math.Max(-24d, Math.Clamp(options.TruePeakTargetDbtp, -9d, 0d) - 2.5d);
                double gainCeiling = Math.Pow(10d, gainPreEncodeCeilingDb / 20d);
                chain.Add("aresample=192000");
                chain.Add($"alimiter=limit={gainCeiling.ToString("0.######", CultureInfo.InvariantCulture)}:attack=5:release=50:level=false:latency=true");
                chain.Add($"aresample={originalSampleRate}");
            }
            return string.Join(",", chain);
        }

        if (!options.AudioMode.Equals("EBU R128", StringComparison.OrdinalIgnoreCase))
            return null;

        string targetI = options.LoudnessTargetLufs.ToString("0.0", CultureInfo.InvariantCulture);
        string targetTp = Math.Clamp(options.TruePeakTargetDbtp, -9d, 0d).ToString("0.0", CultureInfo.InvariantCulture);
        LoudnessMeasurement? measured = loudnessMeasurements is not null && audioOrdinal < loudnessMeasurements.Count
            ? loudnessMeasurements[audioOrdinal]
            : null;

        string loudnorm;
        if (measured is { IsUsable: true })
        {
            loudnorm = "loudnorm" +
                $"=I={targetI}:TP={targetTp}:LRA=11" +
                $":measured_I={measured.InputIntegratedLufs.ToString("0.###", CultureInfo.InvariantCulture)}" +
                $":measured_TP={measured.InputTruePeakDbtp.ToString("0.###", CultureInfo.InvariantCulture)}" +
                $":measured_LRA={measured.InputLra.ToString("0.###", CultureInfo.InvariantCulture)}" +
                $":measured_thresh={measured.InputThreshold.ToString("0.###", CultureInfo.InvariantCulture)}" +
                $":offset={measured.TargetOffset.ToString("0.###", CultureInfo.InvariantCulture)}:linear=true:print_format=summary";
        }
        else
        {
            // Silent or unmeasurable tracks still pass through the filter in dynamic
            // mode; loudness cannot be inferred from an all-silence track.
            loudnorm = $"loudnorm=I={targetI}:TP={targetTp}:LRA=11:linear=false:print_format=summary";
        }

        // Apply an additional oversampled peak safety limiter before AAC encoding.
        // Lossy AAC can create reconstructed peaks above the pre-encode PCM peak, so
        // leave 2.5 dB of headroom relative to the user's requested decoded-true-peak cap.
        double preEncodeCeilingDb = Math.Max(-24d, Math.Clamp(options.TruePeakTargetDbtp, -9d, 0d) - 2.5d);
        double ceiling = Math.Pow(10d, preEncodeCeilingDb / 20d);
        // Return each track to its original sample rate after loudnorm's internal
        // true-peak oversampling and the explicit limiter oversampling pass.
        return loudnorm + ",aresample=192000" +
            $",alimiter=limit={ceiling.ToString("0.######", CultureInfo.InvariantCulture)}:attack=5:release=50:level=false:latency=true" +
            $",aresample={originalSampleRate}";
    }

    private static async Task<IReadOnlyList<LoudnessMeasurement>> MeasureLoudnessAsync(
        string ffmpegPath,
        string inputPath,
        MediaInfo media,
        EncodeOptions options,
        double? sampleStartSeconds,
        double? sampleDurationSeconds,
        Action<string> diagnostic,
        CancellationToken cancellationToken)
    {
        int audioCount = media.AudioStreamCount;
        var measurements = new List<LoudnessMeasurement>(audioCount);
        for (int ordinal = 0; ordinal < audioCount; ordinal++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var arguments = new List<string> { "-hide_banner", "-nostats" };
            bool accurateTsSeek = sampleStartSeconds is > 0 && Path.GetExtension(inputPath).Equals(".ts", StringComparison.OrdinalIgnoreCase);
            if (sampleStartSeconds is double seek && seek > 0 && !accurateTsSeek)
                arguments.AddRange(["-ss", seek.ToString("0.###", CultureInfo.InvariantCulture)]);
            arguments.AddRange(["-i", inputPath]);
            if (sampleStartSeconds is double outputSeek && outputSeek > 0 && accurateTsSeek)
                arguments.AddRange(["-ss", outputSeek.ToString("0.###", CultureInfo.InvariantCulture)]);
            if (sampleDurationSeconds is double duration && duration > 0)
                arguments.AddRange(["-t", duration.ToString("0.###", CultureInfo.InvariantCulture)]);
            arguments.AddRange([
                "-map", $"0:a:{ordinal}",
                "-af", $"loudnorm=I={options.LoudnessTargetLufs.ToString("0.0", CultureInfo.InvariantCulture)}:TP={Math.Clamp(options.TruePeakTargetDbtp, -9d, 0d).ToString("0.0", CultureInfo.InvariantCulture)}:LRA=11:print_format=json",
                "-f", "null", "-"
            ]);

            ProcessResult result = await RunCaptureAsync(ffmpegPath, arguments, cancellationToken);
            if (result.ExitCode != 0)
                throw new FfmpegException(FirstUsefulLine(result.StandardError, $"Could not analyze audio track {ordinal + 1} for EBU R128 normalization."), result.ExitCode, result.StandardError);

            LoudnessMeasurement parsed = ParseLoudnessMeasurement(result.StandardError);
            measurements.Add(parsed);
            diagnostic(parsed.IsUsable
                ? $"Audio track {ordinal + 1}: measured {parsed.InputIntegratedLufs:0.0} LUFS, true peak {parsed.InputTruePeakDbtp:0.0} dBTP."
                : $"Audio track {ordinal + 1}: no reliable loudness measurement (likely silent); dynamic fallback will be used.");
        }
        return measurements;
    }

    private static LoudnessMeasurement ParseLoudnessMeasurement(string stderr)
    {
        int first = stderr.IndexOf('{');
        int last = stderr.LastIndexOf('}');
        if (first < 0 || last <= first) return new LoudnessMeasurement();
        try
        {
            using JsonDocument document = JsonDocument.Parse(stderr[first..(last + 1)]);
            JsonElement root = document.RootElement;
            static double Read(JsonElement element, string property)
            {
                if (!element.TryGetProperty(property, out JsonElement value)) return double.NaN;
                string text = value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : value.ToString();
                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) && double.IsFinite(parsed)
                    ? parsed : double.NaN;
            }

            double inputI = Read(root, "input_i");
            double inputTp = Read(root, "input_tp");
            double inputLra = Read(root, "input_lra");
            double inputThreshold = Read(root, "input_thresh");
            double offset = Read(root, "target_offset");
            bool usable = double.IsFinite(inputI) && double.IsFinite(inputTp) && double.IsFinite(inputLra)
                && double.IsFinite(inputThreshold) && double.IsFinite(offset);
            return new LoudnessMeasurement
            {
                InputIntegratedLufs = inputI,
                InputTruePeakDbtp = inputTp,
                InputLra = inputLra,
                InputThreshold = inputThreshold,
                TargetOffset = offset,
                IsUsable = usable
            };
        }
        catch { return new LoudnessMeasurement(); }
    }

    public static bool ShouldRetryAudioAsAac(FfmpegException exception)
    {
        string text = exception.Diagnostics.ToLowerInvariant();
        return text.Contains("could not find tag for codec") ||
               text.Contains("not currently supported in container") ||
               text.Contains("codec is not supported") ||
               text.Contains("codec not currently supported") ||
               text.Contains("muxer does not support") ||
               text.Contains("invalid argument") && text.Contains("audio");
    }

    public static bool LooksLikeNvencFailure(FfmpegException exception)
    {
        string text = (exception.Diagnostics + " " + exception.Message).ToLowerInvariant();
        return text.Contains("nvenc") || text.Contains("cuda") || text.Contains("no capable devices") || text.Contains("cannot load libcuda") || text.Contains("cannot init") || text.Contains("unsupported device");
    }

    public static async Task<bool> HasEncoderAsync(string ffmpegPath, string encoderName, CancellationToken cancellationToken)
    {
        ProcessResult result = await RunCaptureAsync(ffmpegPath, ["-hide_banner", "-encoders"], cancellationToken);
        return result.ExitCode == 0 && result.StandardOutput.Contains(encoderName, StringComparison.OrdinalIgnoreCase);
    }

    private static Process CreateProcess(string executable, IReadOnlyList<string> arguments)
    {
        var start = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        return new Process { StartInfo = start, EnableRaisingEvents = true };
    }

    private static string FirstUsefulLine(string text, string fallback)
    {
        string[] lines = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return lines.LastOrDefault(line => line.Contains("error", StringComparison.OrdinalIgnoreCase) || line.Contains("failed", StringComparison.OrdinalIgnoreCase))
               ?? lines.LastOrDefault()
               ?? fallback;
    }

    private static string GetString(JsonElement element, string name, string fallback = "")
    {
        if (!element.TryGetProperty(name, out JsonElement value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return fallback;
        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? fallback : value.ToString();
    }

    private static int GetInt(JsonElement element, string name, int fallback = 0) => int.TryParse(GetString(element, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) ? result : fallback;
    private static long ParseLong(string value) => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long result) ? result : 0;
    private static double ParseDouble(string value) => double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double result) && double.IsFinite(result) ? result : 0;

    private static double ParseRational(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;
        string[] parts = value.Split('/');
        if (parts.Length == 2 && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double numerator) &&
            double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double denominator) && denominator != 0)
            return double.IsFinite(numerator / denominator) ? numerator / denominator : 0;
        return ParseDouble(value);
    }
}
