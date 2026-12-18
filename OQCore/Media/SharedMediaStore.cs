using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace OQCore.Media;

[DataContract]
public sealed class SharedMediaEntry
{
    [DataMember] public string Name { get; set; } = string.Empty;
    [DataMember] public string FilePath { get; set; } = string.Empty;
    [DataMember] public string Kind { get; set; } = "Video";
    [DataMember] public bool IsFavorite { get; set; }
    [DataMember] public double DurationSeconds { get; set; }
    [DataMember] public string OwnerUserId { get; set; } = string.Empty;
}

public sealed class SharedMediaStore
{
    private readonly string _filePath;

    public SharedMediaStore(string? filePath = null)
    {
        _filePath = string.IsNullOrWhiteSpace(filePath) ? OqStoragePaths.MediaPoolFilePath : filePath!;
    }

    public List<SharedMediaEntry> LoadAll()
    {
        try
        {
            if (!File.Exists(_filePath))
                return new List<SharedMediaEntry>();

            using var stream = File.OpenRead(_filePath);
            var serializer = new DataContractJsonSerializer(typeof(List<SharedMediaEntry>));
            return serializer.ReadObject(stream) as List<SharedMediaEntry> ?? new List<SharedMediaEntry>();
        }
        catch
        {
            return new List<SharedMediaEntry>();
        }
    }

    public void SaveAll(IEnumerable<SharedMediaEntry> entries)
    {
        try
        {
            string? dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var list = entries.ToList();
            using var stream = File.Create(_filePath);
            var serializer = new DataContractJsonSerializer(typeof(List<SharedMediaEntry>));
            serializer.WriteObject(stream, list);
        }
        catch
        {
            // 저장 실패 시 UI 크래시 방지
        }
    }

    public void UpsertFavorite(string name, string filePath, string ownerUserId = "")
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;
        var list = LoadAll();
        var existing = list.FirstOrDefault(x =>
            string.Equals(x.FilePath, filePath, StringComparison.OrdinalIgnoreCase));

        if (existing != null)
        {
            existing.Name = string.IsNullOrWhiteSpace(name) ? existing.Name : name;
            existing.IsFavorite = true;
        }
        else
        {
            list.Add(new SharedMediaEntry
            {
                Name = string.IsNullOrWhiteSpace(name) ? Path.GetFileName(filePath) : name,
                FilePath = filePath,
                Kind = "Video",
                IsFavorite = true,
                OwnerUserId = ownerUserId
            });
        }

        SaveAll(list);
    }

    public void RemoveByPath(string filePath)
    {
        var list = LoadAll();
        list.RemoveAll(x => string.Equals(x.FilePath, filePath, StringComparison.OrdinalIgnoreCase));
        SaveAll(list);
    }
}
