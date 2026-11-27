using System.Runtime.InteropServices;

public readonly record struct Capacity(int Max, string Bottleneck);

public static class SystemInfo
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX s);

    public static long TotalRamMb()
    {
        var s = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref s)) throw new InvalidOperationException("GlobalMemoryStatusEx failed");
        return (long)(s.ullTotalPhys / (1024 * 1024));
    }

    // Чистая функция: проверяется без железа.
    public static Capacity ComputeCapacity(long totalRamMb, int logicalCores, FarmConfig c)
    {
        int byRam = c.PerInstanceRamMb > 0 ? (int)Math.Max(0, (totalRamMb - c.ReserveRamMb) / c.PerInstanceRamMb) : 0;
        int byCpu = c.PerInstanceCores > 0 ? (int)Math.Max(0, Math.Floor((logicalCores - c.ReserveCores) / c.PerInstanceCores)) : 0;
        return byRam <= byCpu ? new Capacity(byRam, "оперативная память") : new Capacity(byCpu, "процессор");
    }

    public static Capacity Read(FarmConfig c) => ComputeCapacity(TotalRamMb(), Environment.ProcessorCount, c);
}
