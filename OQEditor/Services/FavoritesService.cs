using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using OQEditor.Models;

namespace OQEditor.Services;

public sealed class FavoritesService
{
    private readonly string _storagePath;

    public FavoritesService()
    {
        string appDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OQEditor");
        Directory.CreateDirectory(appDir);
        _storagePath = Path.Combine(appDir, "media_pool.json");
    }

    public List<SavedMediaEntry> Load()
    {
        try
        {
            if (File.Exists(_storagePath))
            {
                string json = File.ReadAllText(_storagePath);
                return JsonSerializer.Deserialize<List<SavedMediaEntry>>(json) ?? new List<SavedMediaEntry>();
            }
        }
        catch
        {
            // 손상된 파일은 무시하고 빈 목록으로 시작
        }

        return new List<SavedMediaEntry>();
    }

    public void Save(IEnumerable<MediaAsset> assets)
    {
        try
        {
            var entries = new List<SavedMediaEntry>();
            foreach (var asset in assets)
            {
                entries.Add(new SavedMediaEntry
                {
                    Name = asset.Name,
                    FilePath = asset.FilePath,
                    Kind = asset.Kind,
                    IsFavorite = asset.IsFavorite,
                    DurationSeconds = asset.Duration.TotalSeconds
                });
            }

            string json = JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_storagePath, json);
        }
        catch
        {
            // 저장 실패 시 앱 크래시 방지
        }
    }

    public sealed class SavedMediaEntry
    {
        public string Name { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public MediaKind Kind { get; set; } = MediaKind.Video;
        public bool IsFavorite { get; set; }
        public double DurationSeconds { get; set; }
    }
}
