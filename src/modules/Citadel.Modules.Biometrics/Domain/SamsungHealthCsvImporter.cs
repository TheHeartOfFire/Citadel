using System.Globalization;
using System.IO.Compression;

namespace Citadel.Modules.Biometrics.Domain;

/// <summary>
/// Parsed daily biometric aggregate extracted from Samsung Health CSV or ZIP exports.
/// </summary>
public sealed record SamsungHealthDayRecord(
    DateOnly Date,
    double? SleepHours = null,
    int? HrvMs = null,
    int? RestingHrBpm = null,
    int? Steps = null,
    double? WeightLbs = null);

/// <summary>
/// Parses Samsung Health personal-data export CSVs and ZIP archives into daily <see cref="SamsungHealthDayRecord"/>s.
/// </summary>
public static class SamsungHealthCsvImporter
{
    /// <summary>Parses a Samsung Health <c>.zip</c> export stream across all recognized CSV files inside.</summary>
    public static IReadOnlyList<SamsungHealthDayRecord> ParseZip(Stream zipStream)
    {
        ArgumentNullException.ThrowIfNull(zipStream);

        using var archive = new ZipArchive(zipStream, ZipArchiveMode.Read, leaveOpen: true);
        var byDate = new Dictionary<DateOnly, MutableDay>();

        foreach (var entry in archive.Entries)
        {
            if (!entry.FullName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            using var stream = entry.Open();
            using var reader = new StreamReader(stream);
            var content = reader.ReadToEnd();
            MergeCsvInto(entry.Name, content, byDate);
        }

        return Finalize(byDate);
    }

    /// <summary>Parses one or more named Samsung Health CSV contents and merges them by date.</summary>
    public static IReadOnlyList<SamsungHealthDayRecord> ParseCsvFiles(IEnumerable<(string FileName, string Content)> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        var byDate = new Dictionary<DateOnly, MutableDay>();
        foreach (var (fileName, content) in files)
        {
            MergeCsvInto(fileName, content, byDate);
        }

        return Finalize(byDate);
    }

    private static void MergeCsvInto(string fileName, string content, Dictionary<DateOnly, MutableDay> byDate)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return;
        }

        var lines = content.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length < 2)
        {
            return;
        }

        // Samsung Health exports often include a metadata line as row 0 before the CSV header row.
        var headerIndex = 0;
        if (lines[0].StartsWith("com.samsung.", StringComparison.OrdinalIgnoreCase) && lines.Length >= 3)
        {
            headerIndex = 1;
        }

        var headers = SplitCsvLine(lines[headerIndex])
            .Select((h, idx) => (Name: h.Trim().ToLowerInvariant(), Index: idx))
            .ToDictionary(x => x.Name, x => x.Index);

        if (headers.Count == 0)
        {
            return;
        }

        var isSleep = fileName.Contains("sleep", StringComparison.OrdinalIgnoreCase) || headers.ContainsKey("sleep_duration");
        var isSteps = fileName.Contains("pedometer", StringComparison.OrdinalIgnoreCase) || headers.ContainsKey("step_count");
        var isHr = fileName.Contains("heart_rate", StringComparison.OrdinalIgnoreCase) || headers.ContainsKey("heart_rate");
        var isHrv = fileName.Contains("hrv", StringComparison.OrdinalIgnoreCase) || headers.ContainsKey("rmssd") || headers.ContainsKey("sdnn");
        var isWeight = fileName.Contains("weight", StringComparison.OrdinalIgnoreCase) || headers.ContainsKey("weight");

        for (var i = headerIndex + 1; i < lines.Length; i++)
        {
            var cols = SplitCsvLine(lines[i]);
            if (cols.Length == 0)
            {
                continue;
            }

            if (!TryExtractDate(headers, cols, out var date))
            {
                continue;
            }

            if (!byDate.TryGetValue(date, out var day))
            {
                day = new MutableDay();
                byDate[date] = day;
            }

            if (isSleep)
            {
                if (TryGetDouble(headers, cols, "sleep_duration", out var mins) && mins > 0)
                {
                    day.SleepMinutesTotal += mins;
                }
                else if (TryGetDateTime(headers, cols, "start_time", out var s)
                    && TryGetDateTime(headers, cols, "end_time", out var e)
                    && e > s)
                {
                    day.SleepMinutesTotal += (e - s).TotalMinutes;
                }
            }

            if (isSteps && TryGetInt(headers, cols, "step_count", out var steps) && steps >= 0)
            {
                day.MaxSteps = Math.Max(day.MaxSteps ?? 0, steps);
            }

            if (isHr && TryGetDouble(headers, cols, "heart_rate", out var hr) && hr is >= 30 and <= 220)
            {
                var rounded = (int)Math.Round(hr);
                day.MinHeartRate = day.MinHeartRate.HasValue ? Math.Min(day.MinHeartRate.Value, rounded) : rounded;
            }

            if (isHrv)
            {
                if ((TryGetDouble(headers, cols, "rmssd", out var hrv) || TryGetDouble(headers, cols, "hrv", out hrv) || TryGetDouble(headers, cols, "sdnn", out hrv))
                    && hrv is >= 5 and <= 300)
                {
                    day.HrvSamples.Add(hrv);
                }
            }

            if (isWeight && TryGetDouble(headers, cols, "weight", out var weightKg) && weightKg is > 20 and < 350)
            {
                day.WeightLbs = Math.Round(weightKg * 2.20462, 1);
            }
        }
    }

    private static IReadOnlyList<SamsungHealthDayRecord> Finalize(Dictionary<DateOnly, MutableDay> byDate) =>
        byDate
            .OrderByDescending(kv => kv.Key)
            .Select(kv => new SamsungHealthDayRecord(
                kv.Key,
                kv.Value.SleepMinutesTotal > 0 ? Math.Round(kv.Value.SleepMinutesTotal / 60.0, 1) : null,
                kv.Value.HrvSamples.Count > 0 ? (int)Math.Round(kv.Value.HrvSamples.Average()) : null,
                kv.Value.MinHeartRate,
                kv.Value.MaxSteps,
                kv.Value.WeightLbs))
            .Where(r => r.SleepHours.HasValue || r.HrvMs.HasValue || r.RestingHrBpm.HasValue || r.Steps.HasValue || r.WeightLbs.HasValue)
            .ToArray();

    private static bool TryExtractDate(Dictionary<string, int> headers, string[] cols, out DateOnly date)
    {
        foreach (var colName in new[] { "day_time", "end_time", "start_time", "create_time", "update_time", "date" })
        {
            if (TryGetDateTime(headers, cols, colName, out var dt))
            {
                date = DateOnly.FromDateTime(dt.DateTime);
                return true;
            }
        }

        date = default;
        return false;
    }

    private static bool TryGetDateTime(Dictionary<string, int> headers, string[] cols, string name, out DateTimeOffset dt)
    {
        dt = default;
        if (!headers.TryGetValue(name, out var idx) || idx >= cols.Length)
        {
            return false;
        }

        var raw = cols[idx].Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var unixMs) && unixMs > 1_000_000_000_000L)
        {
            dt = DateTimeOffset.FromUnixTimeMilliseconds(unixMs);
            return true;
        }

        return DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out dt);
    }

    private static bool TryGetDouble(Dictionary<string, int> headers, string[] cols, string name, out double value)
    {
        value = 0;
        return headers.TryGetValue(name, out var idx)
            && idx < cols.Length
            && double.TryParse(cols[idx].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryGetInt(Dictionary<string, int> headers, string[] cols, string name, out int value)
    {
        value = 0;
        if (headers.TryGetValue(name, out var idx) && idx < cols.Length)
        {
            if (int.TryParse(cols[idx].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                return true;
            }

            if (double.TryParse(cols[idx].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
            {
                value = (int)Math.Round(d);
                return true;
            }
        }

        return false;
    }

    private static string[] SplitCsvLine(string line) =>
        line.Split(',').Select(c => c.Trim().Trim('"')).ToArray();

    private sealed class MutableDay
    {
        public double SleepMinutesTotal { get; set; }
        public int? MaxSteps { get; set; }
        public int? MinHeartRate { get; set; }
        public List<double> HrvSamples { get; } = [];
        public double? WeightLbs { get; set; }
    }
}
