using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using NAudio.Wave;

namespace MusicDL.Portable;

internal sealed class AudioPlayer : IDisposable
{
    private static string DecoderPath => Path.Combine(AppContext.BaseDirectory, "engine", "python", "Lib",
        "site-packages", "imageio_ffmpeg", "binaries", "ffmpeg-win-x86_64-v9.0.2.exe");

    public static async Task<TimeSpan> GetLocalDurationAsync(string path)
    {
        var start = new ProcessStartInfo(DecoderPath)
        {
            UseShellExecute = false, RedirectStandardError = true, CreateNoWindow = true
        };
        foreach (var argument in new[] { "-nostdin", "-hide_banner", "-i", path })
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("無法讀取音訊長度。");
        var output = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15)); }
        catch (TimeoutException) { if (!process.HasExited) process.Kill(); return TimeSpan.Zero; }
        var match = Regex.Match(await output, @"Duration:\s*(\d+):(\d+):(\d+(?:\.\d+)?)");
        if (!match.Success) return TimeSpan.Zero;
        return TimeSpan.FromHours(double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            + TimeSpan.FromMinutes(double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture))
            + TimeSpan.FromSeconds(double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture));
    }
    private Process? _decoder;
    private WaveOut? _output;
    private BufferedWaveProvider? _buffer;
    private CancellationTokenSource? _cancellation;
    private Task? _readerTask;
    private string? _streamUrl;
    private IReadOnlyDictionary<string, string> _streamHeaders = new Dictionary<string, string>();
    private TimeSpan _startPosition;
    private float _volume = 0.8f;
    private volatile float _gain = 1;

    public TimeSpan Position
    {
        get
        {
            var bytesPlayed = _output?.GetPosition() ?? 0;
            return _startPosition + TimeSpan.FromSeconds(bytesPlayed / (44100d * 4));
        }
    }

    public PlaybackState PlaybackState => _output?.PlaybackState ?? PlaybackState.Stopped;

    public void SetVolume(float volume)
    {
        _volume = Math.Clamp(volume, 0, 1);
        if (_output is not null)
            _output.Volume = _volume;
    }

    public void SetGainDb(double gain)
    {
        _gain = (float)Math.Pow(10, Math.Clamp(gain, -40, 24) / 20);
    }

    public async Task PlayAsync(string url, IReadOnlyDictionary<string, string> headers, TimeSpan startPosition = default)
    {
        await StopAsync();
        _streamUrl = url;
        _streamHeaders = headers.ToDictionary(header => header.Key, header => header.Value, StringComparer.OrdinalIgnoreCase);
        _startPosition = startPosition;

        var decoderPath = DecoderPath;
        if (!File.Exists(decoderPath))
            throw new FileNotFoundException("找不到內嵌音訊解碼器 FFmpeg。", decoderPath);

        var startInfo = new ProcessStartInfo
        {
            FileName = decoderPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("-nostdin");
        startInfo.ArgumentList.Add("-loglevel");
        startInfo.ArgumentList.Add("error");
        if (startPosition > TimeSpan.Zero)
        {
            startInfo.ArgumentList.Add("-ss");
            startInfo.ArgumentList.Add(startPosition.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture));
        }
        var headerText = string.Join("", _streamHeaders.Select(header => $"{header.Key}: {header.Value}\r\n"));
        if (!string.IsNullOrEmpty(headerText))
        {
            startInfo.ArgumentList.Add("-headers");
            startInfo.ArgumentList.Add(headerText);
        }
        startInfo.ArgumentList.Add("-i");
        startInfo.ArgumentList.Add(url);
        startInfo.ArgumentList.Add("-vn");
        startInfo.ArgumentList.Add("-f");
        startInfo.ArgumentList.Add("s16le");
        startInfo.ArgumentList.Add("-acodec");
        startInfo.ArgumentList.Add("pcm_s16le");
        startInfo.ArgumentList.Add("-ar");
        startInfo.ArgumentList.Add("44100");
        startInfo.ArgumentList.Add("-ac");
        startInfo.ArgumentList.Add("2");
        startInfo.ArgumentList.Add("pipe:1");

        _decoder = Process.Start(startInfo) ?? throw new InvalidOperationException("無法啟動音訊解碼器。");
        _cancellation = new CancellationTokenSource();
        _buffer = new BufferedWaveProvider(new WaveFormat(44100, 16, 2), TimeSpan.FromSeconds(8))
        {
            DiscardOnBufferOverflow = false,
        };
        _readerTask = ReadAudioAsync(_decoder, _buffer, _cancellation.Token);

        try
        {
            await _bufferReady.Task.WaitAsync(TimeSpan.FromSeconds(15));
            _output = new WaveOut();
            _output.Init(new GainWaveProvider(_buffer, () => _gain));
            _output.Volume = _volume;
            _output.Play();
        }
        catch
        {
            await StopAsync();
            throw;
        }
    }

    public async Task SeekAsync(TimeSpan position)
    {
        if (string.IsNullOrWhiteSpace(_streamUrl))
            return;
        var wasPaused = PlaybackState == PlaybackState.Paused;
        await PlayAsync(_streamUrl, _streamHeaders, position);
        if (wasPaused)
            TogglePause();
    }

    private TaskCompletionSource _bufferReady = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private async Task ReadAudioAsync(Process decoder, BufferedWaveProvider buffer, CancellationToken cancellationToken)
    {
        var stderrTask = decoder.StandardError.ReadToEndAsync(cancellationToken);
        var chunk = new byte[32 * 1024];
        try
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                while (buffer.BufferedBytes > buffer.BufferLength - chunk.Length)
                    await Task.Delay(40, cancellationToken).ConfigureAwait(false);
                var count = await decoder.StandardOutput.BaseStream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);
                if (count == 0)
                    break;
                buffer.AddSamples(chunk, 0, count);
                _bufferReady.TrySetResult();
            }

            await decoder.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            var error = await stderrTask.ConfigureAwait(false);
            if (decoder.ExitCode != 0 && _cancellation?.IsCancellationRequested != true)
                _bufferReady.TrySetException(new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "音源串流解碼失敗。" : error.Trim()));
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception error)
        {
            _bufferReady.TrySetException(error);
        }
        finally
        {
            if (!_bufferReady.Task.IsCompleted)
                _bufferReady.TrySetException(new InvalidOperationException("音源沒有回傳可播放的音訊資料。"));
        }
    }

    public void TogglePause()
    {
        if (_output is null)
            return;
        if (_output.PlaybackState == PlaybackState.Playing)
            _output.Pause();
        else
            _output.Play();
    }

    public async Task StopAsync()
    {
        _cancellation?.Cancel();
        if (_decoder is { HasExited: false })
        {
            try { _decoder.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
        }
        if (_readerTask is not null)
        {
            try { await _readerTask.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        _output?.Stop();
        _output?.Dispose();
        _decoder?.Dispose();
        _cancellation?.Dispose();
        _output = null;
        _decoder = null;
        _readerTask = null;
        _cancellation = null;
        _buffer = null;
        _startPosition = TimeSpan.Zero;
        _bufferReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void Dispose()
    {
        StopAsync().GetAwaiter().GetResult();
    }

    private sealed class GainWaveProvider(IWaveProvider source, Func<float> gain) : IWaveProvider
    {
        public WaveFormat WaveFormat => source.WaveFormat;

        public int Read(Span<byte> buffer)
        {
            var count = source.Read(buffer);
            var multiplier = gain();
            if (Math.Abs(multiplier - 1) < 0.00001F)
                return count;
            var samples = MemoryMarshal.Cast<byte, short>(buffer[..(count - count % 2)]);
            for (var index = 0; index < samples.Length; index++)
                samples[index] = (short)Math.Clamp((int)Math.Round(samples[index] * multiplier), short.MinValue, short.MaxValue);
            return count;
        }
    }
}
