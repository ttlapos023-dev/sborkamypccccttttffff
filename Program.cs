public static class Program
{
    public static async Task<int> Main()
    {
        var cfgPath = Path.Combine(AppContext.BaseDirectory, "config.json");
        if (!File.Exists(cfgPath))
        {
            new FarmConfig().Save(cfgPath);
            Log.Info($"Создан {cfgPath}. Заполни PlaceId, AdbConnect/AdbSerials, EmulatorProcessName и запусти снова.");
            return 2;
        }
        var cfg = FarmConfig.Load(cfgPath);

        var cap = SystemInfo.Read(cfg);
        Log.Info($"Можно запустить окон: {cap.Max} (упираюсь в: {cap.Bottleneck})");
        if (cap.Max <= 0) { Log.Info("С текущими лимитами на инстанс окон не помещается. Поправь PerInstance*/Reserve* в config.json."); return 3; }

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

        string adbPath;
        try { adbPath = await Adb.EnsureAsync(cfg, cts.Token); }
        catch (Exception ex) { Log.Info("adb недоступен: " + ex.Message); return 4; }
        var adb = new Adb(adbPath);

        await adb.RunAsync("start-server", 30000);
        foreach (var addr in cfg.AdbConnect) await adb.RunAsync($"connect {addr}");

        var instances = new Dictionary<string, Instance>();
        var lastArrange = DateTime.MinValue;

        while (!cts.IsCancellationRequested)
        {
            var online = await adb.OnlineDevicesAsync();
            var wanted = cfg.AdbSerials.Count > 0 ? online.Where(cfg.AdbSerials.Contains).ToList() : online;
            if (wanted.Count > cap.Max)
            {
                Log.Info($"Устройств {wanted.Count}, а лимит {cap.Max}: беру первые {cap.Max}.");
                wanted = wanted.Take(cap.Max).ToList();
            }
            if (wanted.Count == 0) Log.Info("Нет подключённых adb-устройств (проверь, что в эмуляторе включён ADB и порт указан в AdbConnect).");

            foreach (var s in wanted.Where(s => !instances.ContainsKey(s)))
            {
                var inst = new Instance(adb, cfg, s);
                await inst.PrepareGuestAsync();
                instances[s] = inst;
            }

            await Task.WhenAll(wanted.Select(s => instances[s].TickAsync()));

            if ((DateTime.UtcNow - lastArrange).TotalSeconds >= cfg.RearrangeEverySec)
            {
                int n = WindowArranger.Arrange(cfg.EmulatorProcessName, cfg.EmulatorWindowTitleContains, cap.Max);
                if (n > 0) Log.Info($"Окон эмулятора расставлено: {n}");
                lastArrange = DateTime.UtcNow;
            }

            try { await Task.Delay(TimeSpan.FromSeconds(Math.Max(5, cfg.CheckIntervalSec)), cts.Token); }
            catch (OperationCanceledException) { }
        }
        Log.Info("Остановлено.");
        return 0;
    }
}
