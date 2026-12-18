using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace OQEditor.Models;

public partial class TimelineClip : ObservableObject
{
    public Guid Id { get; } = Guid.NewGuid();
    public MediaKind Kind { get; init; } = MediaKind.Video;
    public string SourcePath { get; init; } = string.Empty;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private double _timelineStartSeconds;

    [ObservableProperty]
    private double _sourceStartSeconds;

    [ObservableProperty]
    private double _durationSeconds = 10.0;

    [ObservableProperty]
    private double _pixelsPerSecond = 20.0;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private string _subtitleText = string.Empty;

    public double TimelineEndSeconds => TimelineStartSeconds + DurationSeconds;

    public double VisualLeft => Math.Max(0, TimelineStartSeconds * PixelsPerSecond);
    public double VisualWidth => Math.Max(36, DurationSeconds * PixelsPerSecond);

    public string AccentHex => Kind switch
    {
        MediaKind.Video => "#2563EB",
        MediaKind.Audio => "#059669",
        MediaKind.Text => "#D97706",
        _ => "#4B5563"
    };

    public string TimeRangeText =>
        $"{TimeSpan.FromSeconds(SourceStartSeconds):mm\\:ss} - {TimeSpan.FromSeconds(SourceStartSeconds + DurationSeconds):mm\\:ss}";

    partial void OnTimelineStartSecondsChanged(double value)
    {
        OnPropertyChanged(nameof(TimelineEndSeconds));
        OnPropertyChanged(nameof(VisualLeft));
    }

    partial void OnSourceStartSecondsChanged(double value) => OnPropertyChanged(nameof(TimeRangeText));

    partial void OnDurationSecondsChanged(double value)
    {
        OnPropertyChanged(nameof(TimelineEndSeconds));
        OnPropertyChanged(nameof(VisualWidth));
        OnPropertyChanged(nameof(TimeRangeText));
    }

    partial void OnPixelsPerSecondChanged(double value)
    {
        OnPropertyChanged(nameof(VisualLeft));
        OnPropertyChanged(nameof(VisualWidth));
    }
}
