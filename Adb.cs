using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;

public sealed class Adb
{
    private const string ToolsUrl = "https://dl.google.com/android/repository/platform-tools-latest-windows.zip";
    private readonly string _path;
    public Adb(string path) => _path = path;

    public static async Task<string> EnsureAsync(FarmConfig cfg, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(cfg.AdbPath))
        {
            if (!File.Exists(cfg.AdbPath)) throw new FileNotFoundException("AdbPath не найден", cfg.AdbPath);
            return cfg.AdbPath;
        }
        var tools = Path.Combine(AppContext.BaseDirectory, "tools");
        var adb = Path.Combine(tools, "platform-tools", "adb.exe");
        if (File.Exists(adb)) return adb;

        Log.Info("adb не найден, скачиваю platform-tools с dl.google.com...");
        Directory.CreateDirectory(tools);
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var zip = Path.Combine(tools, "platform-tools.zip");
        await File.WriteAllBytesAsync(zip, await http.GetByteArrayAsync(ToolsUrl, ct), ct);
        ZipFile.ExtractToDirectory(zip, tools, true);
        File.Delete(zip);
        if (!File.Exists(adb)) throw new FileNotFoundException("После распаковки adb.exe не найден", adb);
        return adb;
    }

    public async Task<(int Code, string Output)> RunAsync(string args, int timeoutMs = 15000)
    {
        var psi = new ProcessStartInfo(_path, args)
        {
            RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true
        };
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("adb не запустился");
        var o = p.StandardOutput.ReadToEndAsync();
        var e = p.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(timeoutMs);
        try { await p.WaitForExitAsync(cts.Token); }
        catch (OperationCanceledException)
        {
            try { p.Kill(true); } catch { }
            return (-1, "timeout");
        }
        return (p.ExitCode, await o + await e);
    }

    public Task<(int Code, string Output)> ShellAsync(string serial, string cmd, int timeoutMs = 15000) =>
        RunAsync($"-s {serial} shell {cmd}", timeoutMs);

    public async Task<List<string>> OnlineDevicesAsync()
    {
        var (code, outp) = await RunAsync("devices");
        var list = new List<string>();
        if (code != 0) return list;
        foreach (var line in outp.Split('\n').Skip(1))
        {
            var parts = line.Trim().Split('\t', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && parts[1] == "device") list.Add(parts[0]);
        }
        return list;
    }

    public async Task<int?> PidOfAsync(string serial, string pkg)
    {
        var (code, outp) = await ShellAsync(serial, $"pidof {pkg}");
        if (code != 0) return null;
        var m = Regex.Match(outp, @"\d+");
        return m.Success ? int.Parse(m.Value) : null;
    }

    public async Task<long?> TotalFramesAsync(string serial, string pkg)
    {
        var (code, outp) = await ShellAsync(serial, $"dumpsys gfxinfo {pkg}", 20000);
        if (code != 0) return null;
        var m = Regex.Match(outp, @"Total frames rendered:\s*(\d+)");
        return m.Success ? long.Parse(m.Groups[1].Value) : null;
    }
}
