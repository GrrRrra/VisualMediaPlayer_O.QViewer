using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace OQEditor.Models;

public partial class EditorTrack : ObservableObject
{
    public string Name { get; init; } = string.Empty;
    public MediaKind Kind { get; init; } = MediaKind.Video;

    [ObservableProperty]
    private bool _isMuted;

    [ObservableProperty]
    private bool _isLocked;

    public ObservableCollection<TimelineClip> Clips { get; } = new();

    public string TrackBadge => Kind switch
    {
        MediaKind.Video => "V",
        MediaKind.Audio => "A",
        MediaKind.Text => "T",
        _ => "?"
    };
}
