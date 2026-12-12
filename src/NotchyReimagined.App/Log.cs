using System;
using System.IO;

namespace NotchyReimagined;

/// <summary>Minimal file logger: appends to %AppData%\NotchyReimagined\notchy.log,
/// rotating once the file passes ~1 MB. Never throws.</summary>
internal static class Log
{
    private static readonly object Gate = new();
    private static string FilePath => Path.Combine(Settings.Folder, "notchy.log");

    public static void Info(string message) => Write("INFO", message);

    public static void Error(Exception ex) => Write("ERROR", ex.ToString());

    public static void Error(string message) => Write("ERROR", message);

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Settings.Folder);
                var path = FilePath;
                var info = new FileInfo(path);
                if (info.Exists && info.Length > 1_000_000)
                    File.Move(path, path + ".old", overwrite: true);
                File.AppendAllText(path, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {level} {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // Logging must never crash the app.
        }
    }
}
