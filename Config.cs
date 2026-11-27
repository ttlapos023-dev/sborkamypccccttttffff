using System.Text.Json;

public sealed class FarmConfig
{
    // Пустая строка / 0 = "не задано". Реальные значения заполняет пользователь.
    public string AdbPath { get; set; } = "";                 // пусто = tools/platform-tools/adb.exe, при отсутствии скачивается
    public List<string> AdbConnect { get; set; } = new();     // например "127.0.0.1:5555"; порты MSI App Player НЕ измерены
    public List<string> AdbSerials { get; set; } = new();     // пусто = все устройства из `adb devices`
    public string RobloxPackage { get; set; } = "com.roblox.client";
    public long PlaceId { get; set; } = 0;                    // 0 = не запускать плейс, только мониторить
    public string EmulatorProcessName { get; set; } = "";     // имя процесса окна эмулятора без .exe; пусто = окна не трогаем
    public string EmulatorWindowTitleContains { get; set; } = "";
    public int GuestWidth { get; set; } = 0;                  // 0 = не менять разрешение внутри эмулятора
    public int GuestHeight { get; set; } = 0;
    public int GuestDensity { get; set; } = 0;
    public int PerInstanceRamMb { get; set; } = 2048;         // НЕ откалибровано, подгони под свой эмулятор
    public double PerInstanceCores { get; set; } = 1.0;       // НЕ откалибровано
    public int ReserveRamMb { get; set; } = 4096;
    public int ReserveCores { get; set; } = 2;
    public int CheckIntervalSec { get; set; } = 15;
    public int MinFps { get; set; } = 10;
    public int LowFpsStrikesBeforeRestart { get; set; } = 4;  // 0 = только логировать
    public int RearrangeEverySec { get; set; } = 60;

    public static FarmConfig Load(string path) =>
        JsonSerializer.Deserialize<FarmConfig>(File.ReadAllText(path)) ?? new FarmConfig();

    public void Save(string path) =>
        File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
}
