namespace StorageDetective.Models;

public sealed class ScanEntry
{
    public long Id { get; init; }
    public string RootName { get; init; } = "";
    public string Name { get; init; } = "";
    public string Kind { get; init; } = "";
    public long SizeBytes { get; init; }
    public double ModifiedUnix { get; init; }
    public string Path { get; init; } = "";
    public string SizeDisplay => FormatSize(SizeBytes);

    public string ModifiedDisplay
    {
        get
        {
            try { return DateTimeOffset.FromUnixTimeSeconds((long)ModifiedUnix).LocalDateTime.ToString("dd MMM yyyy, HH:mm"); }
            catch { return "Unknown"; }
        }
    }

    public static string FormatSize(long bytes)
    {
        double size = bytes;
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        foreach (var unit in units)
        {
            if (size < 1024 || unit == "TB") return $"{size:0.##} {unit}";
            size /= 1024;
        }
        return $"{size:0.##} TB";
    }
}
