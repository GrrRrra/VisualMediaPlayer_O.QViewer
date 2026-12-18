using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OQEditor.Models;
using OQEditor.Services;

namespace OQEditor.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly FfmpegService _ffmpegService = new();
    private readonly FavoritesService _favoritesService = new();

    public ObservableCollection<MediaAsset> MediaPool { get; } = new();
    public ObservableCollection<EditorTrack> Tracks { get; } = new();
    public ObservableCollection<TimelineTick> RulerTicks { get; } = new();
    public IReadOnlyList<double> PlaybackSpeeds { get; } = new[] { 0.5, 0.75, 1.0, 1.25, 1.5, 2.0 };

    public event Action<string>? PlayMediaRequested;
    public event Action? TogglePlayPauseRequested;
    public event Action? StopRequested;
    public event Action<double>? SeekRequested;
    public event Action<int, bool>? VolumeChangedRequested;
    public event Action<float>? SpeedChangedRequested;

    [ObservableProperty]
    private MediaAsset? _selectedAsset;

    [ObservableProperty]
    private TimelineClip? _selectedClip;

    [ObservableProperty]
    private string _currentMediaPath = string.Empty;

    [ObservableProperty]
    private string _currentMediaName = "미디어를 드래그하거나 가져오기를 클릭하세요";

    [ObservableProperty]
    private bool _isPlaying;

    [ObservableProperty]
    private double _currentTimeSeconds;

    [ObservableProperty]
    private double _totalDurationSeconds = 60.0;

    [ObservableProperty]
    private int _volume = 80;

    [ObservableProperty]
    private bool _isMuted;

    [ObservableProperty]
    private double _playbackSpeed = 1.0;

    [ObservableProperty]
    private double _timelineZoom = 20.0;

    [ObservableProperty]
    private string _statusMessage = "준비 완료 · CapCut 스타일 타임라인 에디터";

    [ObservableProperty]
    private bool _isBusy;

    public string PlayPauseButtonText => IsPlaying ? "⏸ 일시정지" : "▶ 재생";
    public string MuteButtonText => IsMuted || Volume == 0 ? "🔇" : "🔊";
    public string CurrentTimeText => TimeSpan.FromSeconds(Math.Max(0, CurrentTimeSeconds)).ToString(@"hh\:mm\:ss");
    public string TotalDurationText => TimeSpan.FromSeconds(Math.Max(0, TotalDurationSeconds)).ToString(@"hh\:mm\:ss");
    public double PlayheadLeft => Math.Max(0, CurrentTimeSeconds * TimelineZoom);
    public double TimelineCanvasWidth => Math.Max(1200, Math.Max(TotalDurationSeconds, 60) * TimelineZoom + 200);
    public bool HasSelectedClip => SelectedClip is not null;
    public bool HasMedia => !string.IsNullOrEmpty(CurrentMediaPath);

    public MainWindowViewModel()
    {
        Tracks.Add(new EditorTrack { Name = "Video 1", Kind = MediaKind.Video });
        Tracks.Add(new EditorTrack { Name = "Audio 1", Kind = MediaKind.Audio });
        Tracks.Add(new EditorTrack { Name = "Text 1", Kind = MediaKind.Text });

        LoadSavedMediaPool();
        RebuildRulerTicks();
    }

    private void LoadSavedMediaPool()
    {
        foreach (var entry in _favoritesService.Load())
        {
            if (File.Exists(entry.FilePath))
            {
                MediaPool.Add(new MediaAsset
                {
                    Name = entry.Name,
                    FilePath = entry.FilePath,
                    Kind = entry.Kind,
                    IsFavorite = entry.IsFavorite,
                    Duration = TimeSpan.FromSeconds(entry.DurationSeconds)
                });
            }
        }
    }

    public async Task ImportMediaFileAsync(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return;

        var existing = MediaPool.FirstOrDefault(a =>
            string.Equals(a.FilePath, filePath, StringComparison.OrdinalIgnoreCase));

        MediaAsset asset;
        if (existing is not null)
        {
            asset = existing;
        }
        else
        {
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            MediaKind kind = ext is ".mp3" or ".wav" or ".aac" or ".flac" or ".ogg"
                ? MediaKind.Audio
                : MediaKind.Video;

            asset = new MediaAsset
            {
                Name = Path.GetFileName(filePath),
                FilePath = filePath,
                Kind = kind
            };

            MediaPool.Add(asset);
            var probed = await _ffmpegService.ProbeDurationAsync(filePath);
            if (probed > TimeSpan.Zero)
            {
                asset.Duration = probed;
            }
            _favoritesService.Save(MediaPool);
        }

        SelectedAsset = asset;
        LoadAssetIntoPreview(asset);
        AddAssetToTimeline(asset);
    }

    [RelayCommand]
    private void LoadAssetIntoPreview(MediaAsset? asset)
    {
        if (asset is null || !File.Exists(asset.FilePath))
            return;

        CurrentMediaPath = asset.FilePath;
        CurrentMediaName = asset.Name;
        StatusMessage = $"로드됨: {asset.Name}";
        PlayMediaRequested?.Invoke(asset.FilePath);
    }

    [RelayCommand]
    private void AddAssetToTimeline(MediaAsset? asset)
    {
        if (asset is null)
            return;

        var targetTrack = Tracks.FirstOrDefault(t => t.Kind == asset.Kind) ?? Tracks[0];
        double nextStart = targetTrack.Clips.Count > 0
            ? targetTrack.Clips.Max(c => c.TimelineEndSeconds)
            : 0.0;

        double duration = asset.Duration.TotalSeconds > 0
            ? asset.Duration.TotalSeconds
            : (TotalDurationSeconds > 0 ? TotalDurationSeconds : 15.0);

        var clip = new TimelineClip
        {
            Kind = asset.Kind,
            Name = asset.Name,
            SourcePath = asset.FilePath,
            TimelineStartSeconds = nextStart,
            SourceStartSeconds = 0,
            DurationSeconds = duration,
            PixelsPerSecond = TimelineZoom
        };

        targetTrack.Clips.Add(clip);
        SelectClip(clip);
        RecalculateTotalDuration();
        StatusMessage = $"타임라인 [{targetTrack.Name}]에 클립 추가: {clip.Name}";
    }

    [RelayCommand]
    private void AddTextClip()
    {
        var textTrack = Tracks.FirstOrDefault(t => t.Kind == MediaKind.Text);
        if (textTrack is null) return;

        var clip = new TimelineClip
        {
            Kind = MediaKind.Text,
            Name = $"자막 {textTrack.Clips.Count + 1}",
            SubtitleText = "새 자막 텍스트",
            TimelineStartSeconds = CurrentTimeSeconds,
            DurationSeconds = 5.0,
            PixelsPerSecond = TimelineZoom
        };

        textTrack.Clips.Add(clip);
        SelectClip(clip);
        RecalculateTotalDuration();
        StatusMessage = "텍스트 트랙에 자막 클립을 추가했습니다.";
    }

    [RelayCommand]
    private void SelectClip(TimelineClip? clip)
    {
        foreach (var track in Tracks)
        {
            foreach (var c in track.Clips)
            {
                c.IsSelected = c == clip;
            }
        }

        SelectedClip = clip;
        if (clip is not null && !string.IsNullOrEmpty(clip.SourcePath) &&
            !string.Equals(CurrentMediaPath, clip.SourcePath, StringComparison.OrdinalIgnoreCase))
        {
            CurrentMediaPath = clip.SourcePath;
            CurrentMediaName = clip.Name;
        }
    }

    [RelayCommand]
    private void SplitSelectedClip()
    {
        if (SelectedClip is null)
        {
            StatusMessage = "분할할 클립을 먼저 선택하세요.";
            return;
        }

        var clip = SelectedClip;
        double splitAt = CurrentTimeSeconds;

        if (splitAt <= clip.TimelineStartSeconds + 0.2 || splitAt >= clip.TimelineEndSeconds - 0.2)
        {
            StatusMessage = "플레이헤드를 선택된 클립 내부 위치로 옮긴 뒤 분할하세요.";
            return;
        }

        var track = Tracks.FirstOrDefault(t => t.Clips.Contains(clip));
        if (track is null) return;

        double leftDuration = splitAt - clip.TimelineStartSeconds;
        double rightDuration = clip.DurationSeconds - leftDuration;

        var rightClip = new TimelineClip
        {
            Kind = clip.Kind,
            Name = $"{clip.Name} (Part 2)",
            SourcePath = clip.SourcePath,
            SubtitleText = clip.SubtitleText,
            TimelineStartSeconds = splitAt,
            SourceStartSeconds = clip.SourceStartSeconds + leftDuration,
            DurationSeconds = rightDuration,
            PixelsPerSecond = TimelineZoom
        };

        clip.DurationSeconds = leftDuration;
        int idx = track.Clips.IndexOf(clip);
        track.Clips.Insert(idx + 1, rightClip);
        SelectClip(rightClip);
        StatusMessage = $"클립을 {TimeSpan.FromSeconds(splitAt):mm\\:ss} 지점에서 분할했습니다.";
    }

    [RelayCommand]
    private void DeleteSelectedClip()
    {
        if (SelectedClip is null) return;

        foreach (var track in Tracks)
        {
            if (track.Clips.Remove(SelectedClip))
            {
                StatusMessage = $"클립 삭제됨: {SelectedClip.Name}";
                SelectedClip = null;
                RecalculateTotalDuration();
                return;
            }
        }
    }

    [RelayCommand]
    private void ToggleFavorite(MediaAsset? asset)
    {
        if (asset is null) return;
        asset.IsFavorite = !asset.IsFavorite;
        _favoritesService.Save(MediaPool);
    }

    [RelayCommand]
    private void RemoveMediaAsset(MediaAsset? asset)
    {
        if (asset is null) return;
        MediaPool.Remove(asset);
        _favoritesService.Save(MediaPool);
        StatusMessage = $"미디어 풀에서 제거됨: {asset.Name}";
    }

    [RelayCommand]
    private void TogglePlayPause() => TogglePlayPauseRequested?.Invoke();

    [RelayCommand]
    private void Stop()
    {
        StopRequested?.Invoke();
        IsPlaying = false;
        CurrentTimeSeconds = 0;
        StatusMessage = "정지됨";
    }

    [RelayCommand]
    private void SkipBackward() => RequestSeek(Math.Max(0, CurrentTimeSeconds - 5.0));

    [RelayCommand]
    private void SkipForward() => RequestSeek(Math.Min(TotalDurationSeconds, CurrentTimeSeconds + 5.0));

    [RelayCommand]
    private void ToggleMute()
    {
        IsMuted = !IsMuted;
        VolumeChangedRequested?.Invoke(Volume, IsMuted);
    }

    public void RequestSeek(double seconds)
    {
        double clamped = Math.Clamp(seconds, 0, Math.Max(1, TotalDurationSeconds));
        CurrentTimeSeconds = clamped;
        SeekRequested?.Invoke(clamped);
    }

    public void UpdatePlaybackProgress(double currentSeconds, double durationSeconds, bool playing)
    {
        IsPlaying = playing;
        if (durationSeconds > 0)
        {
            TotalDurationSeconds = Math.Max(TotalDurationSeconds, durationSeconds);
            var asset = MediaPool.FirstOrDefault(a =>
                string.Equals(a.FilePath, CurrentMediaPath, StringComparison.OrdinalIgnoreCase));
            if (asset is not null && asset.Duration == TimeSpan.Zero)
            {
                asset.Duration = TimeSpan.FromSeconds(durationSeconds);
                foreach (var clip in Tracks.SelectMany(t => t.Clips).Where(c => c.SourcePath == asset.FilePath && Math.Abs(c.DurationSeconds - 15.0) < 0.01))
                {
                    clip.DurationSeconds = durationSeconds;
                }
                _favoritesService.Save(MediaPool);
            }
        }

        CurrentTimeSeconds = currentSeconds;
    }

    public async Task ExportAudioAsync(string outputMp3Path)
    {
        string source = SelectedClip?.SourcePath ?? CurrentMediaPath;
        if (string.IsNullOrWhiteSpace(source))
        {
            StatusMessage = "먼저 영상을 로드하거나 클립을 선택하세요.";
            return;
        }

        IsBusy = true;
        StatusMessage = "MP3 오디오 추출 중...";
        try
        {
            var result = await _ffmpegService.ExtractAudioAsync(source, outputMp3Path);
            StatusMessage = result.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task ExportSelectedClipAsync(string outputVideoPath)
    {
        if (SelectedClip is null || string.IsNullOrWhiteSpace(SelectedClip.SourcePath))
        {
            StatusMessage = "내보낼 비디오 클립을 타임라인에서 먼저 선택하세요.";
            return;
        }

        IsBusy = true;
        StatusMessage = $"클립 구간 내보내는 중... ({SelectedClip.TimeRangeText})";
        try
        {
            var result = await _ffmpegService.ExportTrimmedClipAsync(
                SelectedClip.SourcePath,
                outputVideoPath,
                SelectedClip.SourceStartSeconds,
                SelectedClip.DurationSeconds);
            StatusMessage = result.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RecalculateTotalDuration()
    {
        double maxEnd = Tracks
            .SelectMany(t => t.Clips)
            .Select(c => c.TimelineEndSeconds)
            .DefaultIfEmpty(60.0)
            .Max();
        TotalDurationSeconds = Math.Max(60.0, maxEnd);
    }

    partial void OnIsPlayingChanged(bool value) => OnPropertyChanged(nameof(PlayPauseButtonText));

    partial void OnCurrentTimeSecondsChanged(double value)
    {
        OnPropertyChanged(nameof(CurrentTimeText));
        OnPropertyChanged(nameof(PlayheadLeft));
    }

    partial void OnCurrentMediaPathChanged(string value) => OnPropertyChanged(nameof(HasMedia));

    partial void OnTotalDurationSecondsChanged(double value)
    {
        OnPropertyChanged(nameof(TotalDurationText));
        OnPropertyChanged(nameof(TimelineCanvasWidth));
        RebuildRulerTicks();
    }

    partial void OnVolumeChanged(int value)
    {
        OnPropertyChanged(nameof(MuteButtonText));
        VolumeChangedRequested?.Invoke(value, IsMuted);
    }

    partial void OnIsMutedChanged(bool value) => OnPropertyChanged(nameof(MuteButtonText));

    partial void OnPlaybackSpeedChanged(double value) => SpeedChangedRequested?.Invoke((float)value);

    partial void OnTimelineZoomChanged(double value)
    {
        foreach (var clip in Tracks.SelectMany(t => t.Clips))
        {
            clip.PixelsPerSecond = value;
        }
        OnPropertyChanged(nameof(PlayheadLeft));
        OnPropertyChanged(nameof(TimelineCanvasWidth));
        RebuildRulerTicks();
    }

    partial void OnSelectedClipChanged(TimelineClip? value) => OnPropertyChanged(nameof(HasSelectedClip));

    private void RebuildRulerTicks()
    {
        RulerTicks.Clear();
        double total = Math.Max(TotalDurationSeconds, 60);
        int step = TimelineZoom >= 35 ? 2 : (TimelineZoom >= 18 ? 5 : 10);
        for (int sec = 0; sec <= (int)Math.Ceiling(total); sec += step)
        {
            RulerTicks.Add(new TimelineTick(sec * TimelineZoom, TimeSpan.FromSeconds(sec).ToString(@"mm\:ss")));
        }
    }
}

public sealed record TimelineTick(double Left, string Label);
