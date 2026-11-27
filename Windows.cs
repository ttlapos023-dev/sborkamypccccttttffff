using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

public static class WindowArranger
{
    private delegate bool EnumProc(IntPtr h, IntPtr l);
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int L, T, R, B; }

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr h, StringBuilder sb, int n);
    [DllImport("user32.dll")] private static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hgt, bool repaint);
    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint param, out RECT r, uint win);

    // Чистая функция: сетка cols x rows по рабочей области.
    public static List<(int X, int Y, int W, int H)> Grid(int count, int x0, int y0, int w, int h)
    {
        var res = new List<(int, int, int, int)>();
        if (count <= 0) return res;
        int cols = (int)Math.Ceiling(Math.Sqrt(count));
        int rows = (int)Math.Ceiling(count / (double)cols);
        int cw = w / cols, ch = h / rows;
        for (int i = 0; i < count; i++)
            res.Add((x0 + (i % cols) * cw, y0 + (i / cols) * ch, cw, ch));
        return res;
    }

    public static int Arrange(string processName, string titleContains, int maxWindows)
    {
        if (string.IsNullOrWhiteSpace(processName)) return 0;
        var pids = Process.GetProcessesByName(processName).Select(p => (uint)p.Id).ToHashSet();
        if (pids.Count == 0) return 0;

        var found = new List<IntPtr>();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h)) return true;
            GetWindowThreadProcessId(h, out var pid);
            if (!pids.Contains(pid)) return true;
            var sb = new StringBuilder(256);
            if (GetWindowTextW(h, sb, sb.Capacity) == 0) return true;
            if (titleContains.Length > 0 && !sb.ToString().Contains(titleContains, StringComparison.OrdinalIgnoreCase)) return true;
            found.Add(h);
            return true;
        }, IntPtr.Zero);

        if (found.Count > maxWindows) found = found.Take(maxWindows).ToList();
        if (!SystemParametersInfo(0x0030 /*SPI_GETWORKAREA*/, 0, out var wa, 0)) return 0;
        var cells = Grid(found.Count, wa.L, wa.T, wa.R - wa.L, wa.B - wa.T);
        for (int i = 0; i < found.Count; i++)
            MoveWindow(found[i], cells[i].X, cells[i].Y, cells[i].W, cells[i].H, true);
        return found.Count;
    }
}
