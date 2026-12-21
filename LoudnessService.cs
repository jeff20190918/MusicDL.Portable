using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MusicDL.Portable;

internal sealed record LoudnessMeasurement(double Integrated, double TruePeak, bool FromTags)
{
    public double AppliedGain(double target) => Math.Clamp(target - Integrated, -40, 24);
}

internal sealed record LoudnessAdjustmentResult(LoudnessMeasurement Before, LoudnessMeasurement After, double AppliedGainDb);

internal static class LoudnessService
{
    private const double ReplayGainReference = -18;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        { ".flac", ".mp3", ".m4a", ".m4b", ".alac", ".ogg", ".oga", ".opus", ".wav", ".wma",
          ".aiff", ".aif", ".aifc", ".ape", ".aac", ".mka", ".caf", ".wv", ".tta", ".amr", ".au" };

    public static bool IsAudioFile(string path) => Extensions.Contains(Path.GetExtension(path));

    private static string DecoderPath => Path.Combine(AppContext.BaseDirectory, "engine", "python", "Lib",
        "site-packages", "imageio_ffmpeg", "binaries", "ffmpeg-win-x86_64-v9.0.2.exe");

    private static List<string> Input(string path, IReadOnlyDictionary<string, string>? headers)
    {
        List<string> args = ["-nostdin", "-hide_banner"];
        if (headers is { Count: > 0 } && Uri.TryCreate(path, UriKind.Absolute, out var uri)
            && (uri.Scheme == "http" || uri.Scheme == "https"))
        {
            args.Add("-headers");
            args.Add(string.Concat(headers.Select(pair => $"{pair.Key}: {pair.Value}\r\n")));
        }
        args.Add("-i");
        args.Add(path);
        return args;
    }

    private static async Task<(string Output, string Error)> RunAsync(IEnumerable<string> args, CancellationToken token)
    {
        var start = new ProcessStartInfo(DecoderPath)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new IOException("無法啟動響度分析器。");
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(token);
            var error = process.StandardError.ReadToEndAsync(token);
            await process.WaitForExitAsync(token).ConfigureAwait(false);
            var result = (Output: await output.ConfigureAwait(false), Error: await error.ConfigureAwait(false));
            if (process.ExitCode != 0)
                throw new IOException(string.IsNullOrWhiteSpace(result.Error) ? "音訊處理失敗。" : result.Error.Trim()[..Math.Min(500, result.Error.Trim().Length)]);
            return result;
        }
        finally
        {
            if (!process.HasExited)
            {
                try { process.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) { }
            }
        }
    }

    private static async Task<Dictionary<string, string>> ReadTagsAsync(string path,
        IReadOnlyDictionary<string, string>? headers, CancellationToken token)
    {
        var args = Input(path, headers);
        args.InsertRange(2, ["-loglevel", "error"]);
        args.AddRange(["-map", "0", "-c", "copy", "-t", "0", "-f", "ffmetadata", "-"]);
        var result = await RunAsync(args, token).ConfigureAwait(false);
        var tags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in result.Output.Split('\n'))
        {
            var separator = line.IndexOf('=');
            if (separator > 0)
                tags[line[..separator].Trim()] = line[(separator + 1)..].Trim();
        }
        return tags;
    }

    private static bool Number(string? text, out double value)
    {
        var match = Regex.Match(text ?? "", @"^[+-]?(?:\d+(?:\.\d*)?|\.\d+)");
        value = 0;
        return match.Success && double.TryParse(match.Value, NumberStyles.Float, Invariant, out value) && double.IsFinite(value);
    }

    public static async Task<LoudnessMeasurement> MeasureAsync(string path,
        IReadOnlyDictionary<string, string>? headers, bool preferTags, CancellationToken token)
    {
        if (preferTags)
        {
            try
            {
                var tags = await ReadTagsAsync(path, headers, token).ConfigureAwait(false);
                if (tags.TryGetValue("REPLAYGAIN_TRACK_GAIN", out var gain) && Number(gain, out var db)
                    && tags.TryGetValue("REPLAYGAIN_TRACK_PEAK", out var peak) && Number(peak, out var linearPeak) && linearPeak > 0)
                {
                    var reference = tags.TryGetValue("MUSICDL_TARGET_LUFS", out var savedTarget)
                        && Number(savedTarget, out var saved) && saved is >= -36 and <= -10 ? saved : ReplayGainReference;
                    return new(reference - db, 20 * Math.Log10(linearPeak), true);
                }
                if (tags.TryGetValue("R128_TRACK_GAIN", out var r128) && Number(r128, out var q78))
                {
                    // Opus R128 uses a -23 LUFS reference. Measure the peak if it is unavailable.
                    if (tags.TryGetValue("REPLAYGAIN_TRACK_PEAK", out peak) && Number(peak, out linearPeak) && linearPeak > 0)
                        return new(-23 - q78 / 256, 20 * Math.Log10(linearPeak), true);
                }
            }
            catch (IOException) { /* Fall back to analysis. */ }
        }
        var args = Input(path, headers);
        args.InsertRange(2, ["-nostats", "-loglevel", "info"]);
        args.AddRange(["-map", "0:a:0", "-af", "loudnorm=I=-18:TP=-1:LRA=11:print_format=json", "-f", "null", "-"]);
        var result = await RunAsync(args, token).ConfigureAwait(false);
        var start = result.Error.LastIndexOf('{');
        var end = result.Error.LastIndexOf('}');
        if (start < 0 || end <= start)
            throw new IOException("找不到響度分析結果。");
        using var json = JsonDocument.Parse(result.Error[start..(end + 1)]);
        if (!Number(json.RootElement.GetProperty("input_i").GetString(), out var integrated)
            || !Number(json.RootElement.GetProperty("input_tp").GetString(), out var truePeak))
            throw new IOException("音訊過短或靜音，無法取得有效響度。");
        return new(integrated, truePeak, false);
    }

    private static async Task<(string Codec, int BitsPerSample)> ProbeAudioCodecAsync(string path, CancellationToken token)
    {
        var start = new ProcessStartInfo(DecoderPath)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        start.ArgumentList.Add("-nostdin");
        start.ArgumentList.Add("-hide_banner");
        start.ArgumentList.Add("-i");
        start.ArgumentList.Add(path);
        using var process = Process.Start(start) ?? throw new IOException("無法啟動音訊編碼器檢查。");
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(token);
            var error = process.StandardError.ReadToEndAsync(token);
            await process.WaitForExitAsync(token).ConfigureAwait(false);
            _ = await output.ConfigureAwait(false);
            var audioStreams = Regex.Matches(await error.ConfigureAwait(false), @"Audio:\s*([^,\s]+)([^\r\n]*)")
                .Select(match => (Codec: match.Groups[1].Value.ToLowerInvariant(), Details: match.Groups[2].Value.Trim()))
                .ToArray();
            if (audioStreams.Length == 0) throw new IOException("檔案沒有可重新編碼的音訊串流。");
            var codecs = audioStreams.Select(stream => stream.Codec).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (codecs.Length > 1) throw new IOException($"包含多種音訊編碼（{string.Join("、", codecs)}），為避免改變音軌，原檔保留。");
            var bitDepths = audioStreams.Select(stream =>
            {
                var bits = Regex.Match(stream.Details, @"\((\d+)\s+bit\)");
                if (bits.Success && int.TryParse(bits.Groups[1].Value, out var parsed)) return parsed;
                return Regex.Match(stream.Details, @"\bs16\b", RegexOptions.IgnoreCase).Success ? 16 : 24;
            }).Distinct().ToArray();
            if (bitDepths.Length > 1)
                throw new IOException("包含不同位元深度的音訊軌，為避免改變音質，原檔保留。");
            return (codecs[0], bitDepths[0]);
        }
        finally
        {
            if (!process.HasExited)
            {
                try { process.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) { }
            }
        }
    }

    private static (string Encoder, string[] Options) EncoderFor(string codec) => codec switch
    {
        "flac" => ("flac", []),
        "alac" => ("alac", []),
        "mp3" => ("libmp3lame", ["-q:a", "2"]),
        "aac" => ("aac", ["-b:a", "256k"]),
        "vorbis" => ("libvorbis", ["-q:a", "5"]),
        "opus" => ("libopus", ["-b:a", "192k"]),
        "wavpack" => ("wavpack", []),
        "tta" => ("tta", []),
        "wmav1" or "wmav2" => ("wmav2", ["-b:a", "192k"]),
        "amr_nb" => ("libopencore_amrnb", ["-b:a", "12.2k"]),
        "amr_wb" => ("libvo_amrwbenc", ["-b:a", "23.85k"]),
        _ when codec.StartsWith("pcm_", StringComparison.Ordinal) => (codec, []),
        _ => throw new IOException($"此音訊編碼（{codec}）目前不支援重新編碼，原檔保留。")
    };

    public static async Task<LoudnessAdjustmentResult> AdjustVolumeAsync(string path, CancellationToken token,
        double target = ReplayGainReference, int? sampleRate = null)
    {
        var directory = Path.GetDirectoryName(path)!;
        var extension = Path.GetExtension(path);
        var temporary = Path.Combine(directory, $".musicdl-{Guid.NewGuid():N}{extension}");
        var original = new FileInfo(path);
        if (!original.Exists) throw new FileNotFoundException("找不到要調整的音訊檔。", path);
        var originalLength = original.Length;
        var originalModified = original.LastWriteTimeUtc;
        try
        {
            if (!double.IsFinite(target) || target is < -36 or > -10)
                throw new ArgumentOutOfRangeException(nameof(target));
            if (sampleRate is not null and not (44100 or 48000 or 96000 or 192000))
                throw new ArgumentOutOfRangeException(nameof(sampleRate));
            var before = await MeasureAsync(path, null, false, token).ConfigureAwait(false);
            var gainDb = before.AppliedGain(target);
            var gain = gainDb.ToString("0.###", Invariant);
            var audio = await ProbeAudioCodecAsync(path, token).ConfigureAwait(false);
            var (encoder, options) = EncoderFor(audio.Codec);
            var args = Input(path, null);
            args.InsertRange(2, ["-loglevel", "error", "-y"]);
            var filter = $"volume={gain}dB";
            if (gainDb > 0)
                filter += ",alimiter=limit=0.891251:level=false";
            args.AddRange(["-map", "0", "-map_metadata", "0", "-c", "copy", "-c:a", encoder,
                "-af", filter]);
            args.AddRange(options);
            if (encoder == "flac")
                args.AddRange(["-sample_fmt", audio.BitsPerSample <= 16 ? "s16" : "s32"]);
            if (sampleRate is int rate)
                args.AddRange(["-ar", rate.ToString(Invariant)]);
            foreach (var tag in new[] { "REPLAYGAIN_TRACK_GAIN", "REPLAYGAIN_TRACK_PEAK", "R128_TRACK_GAIN", "MUSICDL_TARGET_LUFS" })
            {
                args.AddRange(["-metadata", tag + "="]);
                args.AddRange(["-metadata:s:a", tag + "="]);
            }
            args.Add(temporary);
            await RunAsync(args, token).ConfigureAwait(false);
            if (!File.Exists(temporary) || new FileInfo(temporary).Length == 0)
                throw new IOException("重新編碼未產生有效音訊檔，原檔保留。");
            var actual = await MeasureAsync(temporary, null, false, token).ConfigureAwait(false);
            original.Refresh();
            if (!original.Exists || original.Length != originalLength || original.LastWriteTimeUtc != originalModified)
                throw new IOException("音訊在調整期間已變更，原檔保留。");
            token.ThrowIfCancellationRequested();
            File.Replace(temporary, path, null);
            return new LoudnessAdjustmentResult(before, actual, gainDb);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }
}
