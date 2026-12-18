using System;
using System.IO;

namespace OQCore;

public static class OqStoragePaths
{
    public static string AppDataDirectory
    {
        get
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "OQStudio");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string AccountsFilePath => Path.Combine(AppDataDirectory, "accounts.json");
    public static string MediaPoolFilePath => Path.Combine(AppDataDirectory, "media_pool.json");
}
