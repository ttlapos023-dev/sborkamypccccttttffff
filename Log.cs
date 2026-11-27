public static class Log
{
    private static readonly object L = new();
    private static readonly string FilePath = Path.Combine(AppContext.BaseDirectory, "farm.log");
    public static void Info(string msg)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {msg}";
        lock (L)
        {
            Console.WriteLine(line);
            try { File.AppendAllText(FilePath, line + Environment.NewLine); } catch { }
        }
    }
}
