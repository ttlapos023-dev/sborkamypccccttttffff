using System.Diagnostics;

public sealed class Instance
{
    private readonly Adb _adb;
    private readonly FarmConfig _cfg;
    public string Serial { get; }
    private int? _lastPid;
    private long? _lastFrames;
    private long _lastTicks;
    private int _lowStrikes;
    public int Crashes { get; private set; }

    public Instance(Adb adb, FarmConfig cfg, string serial) { _adb = adb; _cfg = cfg; Serial = serial; }

    public async Task PrepareGuestAsync()
    {
        if (_cfg.GuestWidth > 0 && _cfg.GuestHeight > 0)
            await _adb.ShellAsync(Serial, $"wm size {_cfg.GuestWidth}x{_cfg.GuestHeight}");
        if (_cfg.GuestDensity > 0)
            await _adb.ShellAsync(Serial, $"wm density {_cfg.GuestDensity}");
    }

    private async Task LaunchAsync()
    {
        if (_cfg.PlaceId <= 0) return;
        var (code, outp) = await _adb.ShellAsync(Serial,
            $"am start -a android.intent.action.VIEW -d roblox://placeId={_cfg.PlaceId} -p {_cfg.RobloxPackage}");
        Log.Info($"[{Serial}] запуск плейса {_cfg.PlaceId}: код {code}");
        if (code != 0 || outp.Contains("Error", StringComparison.OrdinalIgnoreCase))
            Log.Info($"[{Serial}] ответ am: {outp.Trim()}");
        _lastFrames = null;
        _lowStrikes = 0;
    }

    public async Task TickAsync()
    {
        var pid = await _adb.PidOfAsync(Serial, _cfg.RobloxPackage);
        if (pid is null)
        {
            if (_lastPid is not null) { Crashes++; Log.Info($"[{Serial}] Roblox пропал (вылет/закрытие), всего вылетов: {Crashes}"); }
            _lastPid = null;
            await LaunchAsync();
            return;
        }
        if (_lastPid is not null && _lastPid != pid)
        {
            Crashes++;
            Log.Info($"[{Serial}] pid сменился {_lastPid} -> {pid}, считаю перезапуском, вылетов: {Crashes}");
            _lastFrames = null;
        }
        _lastPid = pid;

        var frames = await _adb.TotalFramesAsync(Serial, _cfg.RobloxPackage);
        long now = Stopwatch.GetTimestamp();
        if (frames is not null && _lastFrames is not null && frames >= _lastFrames)
        {
            double sec = (now - _lastTicks) / (double)Stopwatch.Frequency;
            double fps = sec > 0 ? (frames.Value - _lastFrames.Value) / sec : 0;
            Log.Info($"[{Serial}] ~FPS {fps:F1} (оценка по gfxinfo)");
            if (fps < _cfg.MinFps) _lowStrikes++; else _lowStrikes = 0;
            if (_cfg.LowFpsStrikesBeforeRestart > 0 && _lowStrikes >= _cfg.LowFpsStrikesBeforeRestart)
            {
                Log.Info($"[{Serial}] низкий FPS {_lowStrikes} проверок подряд, перезапускаю Roblox");
                await _adb.ShellAsync(Serial, $"am force-stop {_cfg.RobloxPackage}");
                _lastPid = null; _lastFrames = null; _lowStrikes = 0;
                return;
            }
        }
        else if (frames is null)
            Log.Info($"[{Serial}] gfxinfo не дал счётчик кадров, FPS недоступен");
        _lastFrames = frames;
        _lastTicks = now;
    }
}
