using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MusicDL.Portable;

internal sealed class EngineClient : IDisposable
{
    private readonly SemaphoreSlim _startLock = new(1, 1);
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<JsonElement>> _pending = new();
    private Process? _process;

    public event Action<string>? LogReceived;
    public event Action<JsonElement>? ProgressReceived;

    public async Task<JsonElement> SendAsync(object request, CancellationToken cancellationToken = default)
    {
        TaskCompletionSource<JsonElement> completion;
        string requestId;
        await _startLock.WaitAsync(cancellationToken);
        try
        {
            EnsureStarted();
            requestId = Guid.NewGuid().ToString("N");
            completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
            var message = JsonSerializer.SerializeToNode(request)?.AsObject()
                ?? throw new InvalidOperationException("無法建立引擎請求。");
            message["requestId"] = requestId;
            _pending[requestId] = completion;

            try
            {
                await _writeLock.WaitAsync(cancellationToken);
            }
            catch
            {
                _pending.TryRemove(requestId, out _);
                throw;
            }
            try
            {
                await _process!.StandardInput.WriteLineAsync(message.ToJsonString());
                await _process.StandardInput.FlushAsync(cancellationToken);
            }
            catch
            {
                _pending.TryRemove(requestId, out _);
                throw;
            }
            finally
            {
                _writeLock.Release();
            }
        }
        finally
        {
            _startLock.Release();
        }

        try
        {
            return await completion.Task.WaitAsync(cancellationToken);
        }
        finally
        {
            _pending.TryRemove(requestId, out _);
        }
    }

    private async Task ReadOutputAsync(Process process)
    {
        try
        {
            while (await process.StandardOutput.ReadLineAsync() is { } line)
            {
                try
                {
                    using var document = JsonDocument.Parse(line);
                    var response = document.RootElement.Clone();
                    if (response.TryGetProperty("event", out var eventType)
                        && eventType.ValueKind == JsonValueKind.String)
                    {
                        try { ProgressReceived?.Invoke(response); }
                        catch (Exception ex) { LogReceived?.Invoke(ex.Message); }
                        continue;
                    }
                    if (response.TryGetProperty("requestId", out var id)
                        && id.ValueKind == JsonValueKind.String
                        && _pending.TryGetValue(id.GetString()!, out var completion))
                        completion.TrySetResult(response);
                }
                catch (JsonException)
                {
                    LogReceived?.Invoke(line);
                }
            }
        }
        catch (Exception ex)
        {
            LogReceived?.Invoke(ex.Message);
        }
        finally
        {
            var error = new InvalidOperationException("musicdl 引擎已結束。請查看執行記錄或重新啟動程式。");
            foreach (var completion in _pending.Values)
                completion.TrySetException(error);
        }
    }

    private async Task ReadErrorAsync(Process process)
    {
        while (await process.StandardError.ReadLineAsync() is { } line)
            LogReceived?.Invoke(line);
    }

    private void EnsureStarted()
    {
        if (_process is { HasExited: false })
            return;

        _process?.Dispose();
        var baseDirectory = AppContext.BaseDirectory;
        var engineDirectory = Path.Combine(baseDirectory, "engine");
        var bundledPythonDirectory = Path.Combine(engineDirectory, "python");
        var bundledPython = Path.Combine(bundledPythonDirectory, "python.exe");
        var python = File.Exists(bundledPython) ? bundledPython : "python";
        var bridgePath = Path.Combine(engineDirectory, "bridge.py");
        if (!File.Exists(bridgePath))
            throw new FileNotFoundException("找不到 musicdl 引擎橋接檔。請確認 engine 資料夾與程式放在一起。", bridgePath);

        var startInfo = new ProcessStartInfo
        {
            FileName = python,
            WorkingDirectory = engineDirectory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardInputEncoding = new System.Text.UTF8Encoding(false),
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        startInfo.Environment["PYTHONUTF8"] = "1";
        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";
        startInfo.ArgumentList.Add("-u");
        startInfo.ArgumentList.Add(bridgePath);

        var vendorPath = Path.Combine(engineDirectory, "vendor");
        var sitePackages = Path.Combine(bundledPythonDirectory, "Lib", "site-packages");
        var pythonPath = string.Join(Path.PathSeparator,
            new[] { vendorPath, sitePackages }.Where(Directory.Exists));
        if (!string.IsNullOrEmpty(pythonPath))
            startInfo.Environment["PYTHONPATH"] = pythonPath;

        _process = Process.Start(startInfo) ?? throw new InvalidOperationException("無法啟動 musicdl 引擎。");
        var process = _process;
        _ = Task.Run(() => ReadOutputAsync(process));
        _ = Task.Run(() => ReadErrorAsync(process));
    }

    public void Dispose()
    {
        if (_process is { HasExited: false })
        {
            _process.StandardInput.Close();
            if (!_process.WaitForExit(1500))
                _process.Kill(entireProcessTree: true);
        }
        _process?.Dispose();
        foreach (var completion in _pending.Values)
            completion.TrySetCanceled();
        _startLock.Dispose();
        _writeLock.Dispose();
    }
}
