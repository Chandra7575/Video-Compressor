# Preview 11 — Batch compression report smoke test

## Report files

Every batch invocation should write:

- `Compressed/Compression_Report.csv` — a detailed per-file record for every item in the queue.
- `Compressed/Compression_Summary.txt` — batch totals, storage result, aggregate bitrate, elapsed time, and per-file outcome list.

## Expected CSV contents

The CSV has one header row and one data row per queued item. It includes source/output paths, result/details, Global/Custom profile, resumed flag, source/output sizes, bytes saved, percentage reduction, predicted size and estimate error (when a prior estimate exists), observed sample low/high and sample count, source/output duration, average total bitrate, codecs, resolution, FPS, audio track count, effective encoder/settings, quality assessment, and per-file timing.

The average total bitrate is calculated as `file size in bytes × 8 / duration in seconds`; it includes audio and container overhead and is not the elementary video stream bitrate. Estimate error is `actual output size − predicted size`; positive means the actual file is larger than predicted.

## Manual checks on Windows

- [ ] Run a batch with at least two successful files, including MP4 and TS.
- [ ] Include Global and Custom per-file settings and verify the effective settings are shown for each row.
- [ ] Estimate before encoding; verify predicted size and estimate error columns are populated after encoding.
- [ ] Verify bytes saved = source size − output size.
- [ ] Verify reduction % = (source size − output size) / source size × 100; a larger output must show a negative percentage.
- [ ] Verify output average total bitrate = output bytes × 8 / output duration.
- [ ] Force one corrupt input and verify it appears as Failed or Skipped with a reason; output-size, bytes-saved, and reduction fields must be blank when no valid output exists.
- [ ] Cancel midway and verify the remaining items appear as Not processed.
- [ ] Resume completed items and verify Resumed/Recovered status and zero encoding seconds for this run.
- [ ] Enable quality assessment and verify metric, score, status, and assessment time appear.
- [ ] Open the CSV using **Open batch report**.
- [ ] Test filenames containing commas, quotation marks, Unicode characters, and long paths.

## Static checks performed for Preview 11

- Confirmed the CSV header contains 51 columns and the row builder emits the corresponding fields in the same order.
- Confirmed report generation runs from the batch `finally` path, so partial/cancelled batches still produce a report.
- Confirmed aggregate storage totals include only outputs marked Completed, Resumed, or Recovered.
- Confirmed all C# files pass lexical delimiter checks and the project file parses as XML.
- C# compilation and Windows Forms integration tests remain pending because this environment does not include the .NET SDK or Windows runtime.
