using System.IO;

namespace PcMonitor.App.Services;

public static class StoragePathService
{
    public static string GetStorageDirectory()
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "data");
        Directory.CreateDirectory(directory);
        return directory;
    }

    public static string GetLegacyDirectory()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PcMonitor");
    }
}
