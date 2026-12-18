using System;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;

namespace OQEditor.Models;

public enum MediaKind
{
    Video,
    Audio,
    Text
}

public partial class MediaAsset : ObservableObject
{
    public string FilePath { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public MediaKind Kind { get; init; } = MediaKind.Video;

    [ObservableProperty]
    private TimeSpan _duration;

    [ObservableProperty]
    private bool _isFavorite;

    public string DurationText => Duration > TimeSpan.Zero ? Duration.ToString(@"mm\:ss") : "--:--";
    public string ExtensionBadge => Path.GetExtension(FilePath).TrimStart('.').ToUpperInvariant();
    public string FavoriteGlyph => IsFavorite ? "★" : "☆";

    partial void OnIsFavoriteChanged(bool value) => OnPropertyChanged(nameof(FavoriteGlyph));
    partial void OnDurationChanged(TimeSpan value) => OnPropertyChanged(nameof(DurationText));
}
