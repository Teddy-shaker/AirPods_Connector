using System.IO;

namespace AirPodsConnector;

/// <summary>A small local log for bug reports. It never holds device names or addresses.</summary>
internal static class Log
{
    private static readonly Lock Gate = new();
    public static string FilePath { get; } = Path.Combine(Settings.Folder, "log.txt");

    public static void Write(string message)
    {
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(Settings.Folder);
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 500_000) File.Delete(FilePath);
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
