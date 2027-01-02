using System.Globalization;
using System.Text;

namespace CGVideoCompressor;

internal static class BatchReportWriter
{
    public static async Task WriteAsync(
        string outputFolder,
        IEnumerable<VideoItem> sourceItems,
        EncodeOptions globalOptions,
        DateTimeOffset batchStartedAt,
        TimeSpan batchElapsed,
        bool discardIfNotSmallerEnabled)
    {
        Directory.CreateDirectory(outputFolder);
        VideoItem[] items = sourceItems.ToArray();
        string csvPath = Path.Combine(outputFolder, "Compression_Report.csv");
        string summaryPath = Path.Combine(outputFolder, "Compression_Summary.txt");

        var lines = new List<string>
        {
            "Batch Started,Source File,Output File,Result,Details,Profile,Resumed,Discard If Not Smaller Enabled,Source Size Bytes,Output Size Bytes,Discarded Candidate Size Bytes,Bytes Saved,Size Reduction Percent,Predicted Size Bytes,Estimate Error Bytes,Estimate Error Percent,Estimate Low Bytes,Estimate High Bytes,Estimate Sample Count,Estimate Method,Source Duration Seconds,Output Duration Seconds,Source Average Bitrate bps,Output Average Bitrate bps,Source Codec,Output Codec,Source Resolution,Output Resolution,Source FPS,Output FPS,Audio Tracks,Requested Encoder,Actual Encoder,Resolution Mode,FPS Mode,x265 CRF,NVENC CQ,SVT-AV1 CRF,SVT-AV1 Preset,x265 Preset,x265 Content Profile,NVENC Preset,GOP Seconds,Fast Start,Audio Mode,Audio Gain Percent,Peak Limiter,Loudness Target LUFS,True Peak Target dBTP,AAC Bitrate kbps,Quality Metric,Quality Score,Quality Status,Processing Seconds,Encoding Seconds,Quality Assessment Seconds"
        };

        foreach (VideoItem item in items)
        {
            EncodeOptions options = item.CustomOptions ?? globalOptions;
            long sourceBytes = SafeFileLength(item.FullPath);
            long outputBytes = SafeFileLength(item.OutputPath);
            if (item.OutputSizeBytes > 0) outputBytes = item.OutputSizeBytes;
            long bytesSaved = sourceBytes - outputBytes;
            double reductionPercent = sourceBytes > 0 && outputBytes > 0
                ? bytesSaved / (double)sourceBytes * 100d
                : 0d;
            SampleEstimate? estimate = item.Estimate;
            long estimateErrorBytes = estimate is not null && outputBytes > 0
                ? outputBytes - estimate.EstimatedSizeBytes
                : 0;
            double estimateErrorPercent = estimate is not null && estimate.EstimatedSizeBytes > 0 && outputBytes > 0
                ? estimateErrorBytes / (double)estimate.EstimatedSizeBytes * 100d
                : 0d;
            long sourceBitrate = item.DurationSeconds > 0 && sourceBytes > 0
                ? (long)Math.Round(sourceBytes * 8d / item.DurationSeconds)
                : item.SourceBitrateBps;
            long outputBitrate = item.OutputDurationSeconds > 0 && outputBytes > 0
                ? (long)Math.Round(outputBytes * 8d / item.OutputDurationSeconds)
                : item.OutputBitrateBps;

            var fields = new List<string>
            {
                Csv(batchStartedAt.ToString("O", CultureInfo.InvariantCulture)),
                Csv(item.FullPath), Csv(item.OutputPath), Csv(item.BatchResult), Csv(item.BatchResultDetails),
                Csv(item.CustomOptions is null ? "Global" : "Custom"),
                item.WasResumed ? "true" : "false",
                discardIfNotSmallerEnabled ? "true" : "false",
                Number(sourceBytes), Number(outputBytes),
                item.RejectedOutputSizeBytes > 0 ? Number(item.RejectedOutputSizeBytes) : "",
                outputBytes > 0 ? Number(bytesSaved) : "",
                outputBytes > 0 ? Number(reductionPercent) : "",
                estimate is null ? "" : Number(estimate.EstimatedSizeBytes),
                estimate is null || outputBytes <= 0 ? "" : Number(estimateErrorBytes),
                estimate is null || outputBytes <= 0 ? "" : Number(estimateErrorPercent),
                estimate is null ? "" : Number(estimate.MinimumSizeBytes),
                estimate is null ? "" : Number(estimate.MaximumSizeBytes),
                estimate is null ? "" : Number(estimate.SampleCount),
                Csv(estimate?.Method ?? ""),
                Number(item.DurationSeconds), Number(item.OutputDurationSeconds),
                Number(sourceBitrate), outputBytes > 0 ? Number(outputBitrate) : "", Csv(item.VideoCodecName ?? "unknown"),
                Csv(item.OutputCodecName), Csv(Resolution(item.Width, item.Height)),
                Csv(Resolution(item.OutputWidth, item.OutputHeight)), Number(item.FrameRate), Number(item.OutputFrameRate),
                Number(item.AudioStreamCount), Csv(options.Encoder), Csv(string.IsNullOrWhiteSpace(item.ActualEncoder) ? options.Encoder : item.ActualEncoder),
                Csv(options.Resolution), Csv(options.FrameRateMode), Number(options.Crf), Number(options.NvencCq),
                Number(options.SvtAv1Crf), Number(options.SvtAv1Preset), Csv(options.X265Preset), Csv(X265ContentProfiles.ReportValue(options.X265ContentProfile,
                    string.IsNullOrWhiteSpace(item.ActualEncoder) ? options.Encoder : item.ActualEncoder)),
                Csv(options.NvencPreset), Number(options.GopSeconds),
                options.FastStart ? "true" : "false", Csv(options.AudioMode), Number(options.AudioGainPercent),
                options.PeakLimiterEnabled ? "true" : "false", Number(options.LoudnessTargetLufs),
                Number(options.TruePeakTargetDbtp), Number(options.AudioBitrateKbps),
                Csv(item.QualityAssessment?.Metric ?? ""),
                item.QualityAssessment is null ? "" : Number(item.QualityAssessment.Score),
                Csv(item.QualityStatus), Number(item.ProcessingSeconds), Number(item.EncodingSeconds),
                Number(item.QualityAssessmentSeconds)
            };
            lines.Add(string.Join(",", fields));
        }

        await File.WriteAllTextAsync(csvPath, string.Join(Environment.NewLine, lines) + Environment.NewLine,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        VideoItem[] successful = items.Where(IsSuccessful).ToArray();
        VideoItem[] failed = items.Where(item => item.BatchResult.Equals("Failed", StringComparison.OrdinalIgnoreCase)).ToArray();
        VideoItem[] skipped = items.Where(item => item.BatchResult.StartsWith("Skipped", StringComparison.OrdinalIgnoreCase)).ToArray();
        VideoItem[] cancelled = items.Where(item => item.BatchResult.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)).ToArray();
        VideoItem[] discardedNotSmaller = items.Where(item => item.BatchResult.StartsWith("Skipped — not smaller", StringComparison.OrdinalIgnoreCase)).ToArray();
        VideoItem[] notProcessed = items.Where(item => item.BatchResult.Equals("Not processed", StringComparison.OrdinalIgnoreCase)).ToArray();

        long sourceTotal = successful.Sum(item => SafeFileLength(item.FullPath));
        long outputTotal = successful.Sum(item => item.OutputSizeBytes > 0 ? item.OutputSizeBytes : SafeFileLength(item.OutputPath));
        long savedTotal = sourceTotal - outputTotal;
        double savedPercent = sourceTotal > 0 ? savedTotal / (double)sourceTotal * 100d : 0d;
        double sourceDuration = successful.Sum(item => Math.Max(0, item.DurationSeconds));
        double outputDuration = successful.Sum(item => Math.Max(0, item.OutputDurationSeconds));
        long sourceAverageBitrate = sourceDuration > 0 ? (long)Math.Round(sourceTotal * 8d / sourceDuration) : 0;
        long outputAverageBitrate = outputDuration > 0 ? (long)Math.Round(outputTotal * 8d / outputDuration) : 0;

        var summary = new StringBuilder();
        summary.AppendLine("CG VIDEO COMPRESSOR — BATCH SUMMARY");
        summary.AppendLine(new string('=', 48));
        summary.AppendLine($"Batch started:       {batchStartedAt.ToLocalTime():yyyy-MM-dd HH:mm:ss zzz}");
        summary.AppendLine($"Report generated:    {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
        summary.AppendLine($"Total elapsed:       {batchElapsed:c}");
        summary.AppendLine($"Queued files:        {items.Length}");
        summary.AppendLine($"Successful outputs:  {successful.Length} ({successful.Count(item => item.WasResumed)} resumed)");
        summary.AppendLine($"Failed:              {failed.Length}");
        summary.AppendLine($"Skipped:             {skipped.Length}");
        summary.AppendLine($"Not-smaller discarded: {discardedNotSmaller.Length}");
        summary.AppendLine($"Discard-if-not-smaller: {(discardIfNotSmallerEnabled ? "enabled" : "disabled")}");
        summary.AppendLine($"Cancelled:           {cancelled.Length}");
        summary.AppendLine($"Not processed:       {notProcessed.Length}");
        summary.AppendLine();
        summary.AppendLine("STORAGE RESULT (successful and resumed outputs only; discarded candidates are excluded)");
        summary.AppendLine($"Source total:        {VideoItem.FormatBytes(sourceTotal)} ({sourceTotal:N0} bytes)");
        summary.AppendLine($"Output total:        {VideoItem.FormatBytes(outputTotal)} ({outputTotal:N0} bytes)");
        summary.AppendLine($"Net size reduction:  {VideoItem.FormatBytes(Math.Abs(savedTotal))} {(savedTotal >= 0 ? "saved" : "increase")}");
        summary.AppendLine($"Reduction:           {savedPercent:0.##}%");
        summary.AppendLine($"Source avg. bitrate: {SampleEstimate.FormatBitrate(sourceAverageBitrate)}");
        summary.AppendLine($"Output avg. bitrate: {SampleEstimate.FormatBitrate(outputAverageBitrate)}");
        summary.AppendLine();
        summary.AppendLine("TIME SPENT");
        summary.AppendLine($"Encoding (all attempts): {TimeSpan.FromSeconds(items.Sum(item => item.EncodingSeconds)):c}");
        summary.AppendLine($"Quality assessment:  {TimeSpan.FromSeconds(successful.Sum(item => item.QualityAssessmentSeconds)):c}");
        summary.AppendLine($"Per-file processing: {TimeSpan.FromSeconds(items.Sum(item => item.ProcessingSeconds)):c}");
        summary.AppendLine();
        summary.AppendLine("FILES");
        foreach (VideoItem item in items)
        {
            string outputName = string.IsNullOrWhiteSpace(item.OutputPath) ? "(no output)" : Path.GetFileName(item.OutputPath);
            summary.AppendLine($"[{item.BatchResult}] {item.FileName} → {outputName}");
            if (!string.IsNullOrWhiteSpace(item.BatchResultDetails)) summary.AppendLine($"  {item.BatchResultDetails}");
        }

        await File.WriteAllTextAsync(summaryPath, summary.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static bool IsSuccessful(VideoItem item) =>
        item.BatchResult.Equals("Completed", StringComparison.OrdinalIgnoreCase)
        || item.BatchResult.Equals("Resumed", StringComparison.OrdinalIgnoreCase)
        || item.BatchResult.Equals("Recovered", StringComparison.OrdinalIgnoreCase);

    private static long SafeFileLength(string path)
    {
        try { return !string.IsNullOrWhiteSpace(path) && File.Exists(path) ? new FileInfo(path).Length : 0; }
        catch { return 0; }
    }

    private static string Csv(string? value) => "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";
    private static string Number<T>(T value) where T : IFormattable => value.ToString(null, CultureInfo.InvariantCulture);
    private static string Resolution(int width, int height) => width > 0 && height > 0 ? $"{width}x{height}" : "";
}
