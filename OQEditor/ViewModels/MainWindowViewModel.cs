using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OQCore.Auth;
using OQCore.FFmpeg;
using OQCore.Media;
using OQEditor.Models;

namespace OQEditor.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly AuthService _authService = new();
    private readonly SharedMediaStore _mediaStore = new();
    private readonly FfmpegRunner _ffmpegRunner = new();

    public ObservableCollection<MediaAsset> MediaPool { get; } = new();
    public ObservableCollection<MediaAsset> VisibleMediaPool { get; } = new();
    public ObservableCollection<EditorTrack> Tracks { get; } = new();
    public ObservableCollection<TimelineTick> RulerTicks { get; } = new();
    public IReadOnlyList<double> PlaybackSpeeds { get; } = new[] { 0.5, 0.75, 1.0, 1.25, 1.5, 2.0 };

    public string? PendingStartupMediaPath { get; private set; }

    public event Action<string>? PlayMediaRequested;
    public event Action? TogglePlayPauseRequested;
    public event Action? StopRequested;
    public event Action<double>? SeekRequested;
    public event Action<int, bool>? VolumeChangedRequested;
    public event Action<float>? SpeedChangedRequested;

    // 인증 / Init 로그인 화면 상태
    [ObservableProperty]
    private bool _isAuthenticated;

    [ObservableProperty]
    private bool _isRegisterMode;

    [ObservableProperty]
    private AccountRecord? _currentAccount;

    [ObservableProperty]
    private string _loginUserId = string.Empty;

    [ObservableProperty]
    private string _loginPassword = string.Empty;

    [ObservableProperty]
    private string _registerUsername = string.Empty;

    [ObservableProperty]
    private string _registerUserId = string.Empty;

    [ObservableProperty]
    private string _registerPassword = string.Empty;

    [ObservableProperty]
    private string _registerPasswordConfirm = string.Empty;

    [ObservableProperty]
    private string _authFeedbackMessage = string.Empty;

    // 실시간 시계 위젯 (구버전 CurrentTimeForm 계승)
    [ObservableProperty]
    private string _currentClockText = DateTime.Now.ToString("HH:mm:ss");

    // 미디어 풀 필터 (전체 / 즐겨찾기)
    [ObservableProperty]
    private bool _showFavoritesOnly;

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

    public string CurrentUserDisplay => CurrentAccount is null
        ? "Guest"
        : (CurrentAccount.IsGuest ? "Guest 모드" : $"{CurrentAccount.Username}님");

    public string FavoritesFilterButtonText => ShowFavoritesOnly ? "★ 즐겨찾기만" : "☆ 전체 보기";
    public string PlayPauseButtonText => IsPlaying ? "⏸ 일시정지" : "▶ 재생";
    public string MuteButtonText => IsMuted || Volume == 0 ? "🔇" : "🔊";
    public string CurrentTimeText => TimeSpan.FromSeconds(Math.Max(0, CurrentTimeSeconds)).ToString(@"hh\:mm\:ss");
    public string TotalDurationText => TimeSpan.FromSeconds(Math.Max(0, TotalDurationSeconds)).ToString(@"hh\:mm\:ss");
    public double PlayheadLeft => Math.Max(0, CurrentTimeSeconds * TimelineZoom);
    public double TimelineCanvasWidth => Math.Max(1200, Math.Max(TotalDurationSeconds, 60) * TimelineZoom + 200);
    public bool HasSelectedClip => SelectedClip is not null;
    public bool HasMedia => !string.IsNullOrEmpty(CurrentMediaPath);
    public bool HasAuthFeedback => !string.IsNullOrEmpty(AuthFeedbackMessage);

    public MainWindowViewModel(string? initialUserId = null, string? initialMediaPath = null)
    {
        Tracks.Add(new EditorTrack { Name = "Video 1", Kind = MediaKind.Video });
        Tracks.Add(new EditorTrack { Name = "Audio 1", Kind = MediaKind.Audio });
        Tracks.Add(new EditorTrack { Name = "Text 1", Kind = MediaKind.Text });

        PendingStartupMediaPath = initialMediaPath;

        // 구버전(WinForms) 브릿지 연동 시 전달된 계정 또는 영상으로 즉시 진입
        if (!string.IsNullOrWhiteSpace(initialUserId))
        {
            var matched = _authService.LoadAll()
                .FirstOrDefault(a => string.Equals(a.UserId, initialUserId, StringComparison.OrdinalIgnoreCase));
            EnterStudio(matched ?? AccountRecord.CreateGuest());
        }
        else if (!string.IsNullOrWhiteSpace(initialMediaPath) && File.Exists(initialMediaPath))
        {
            EnterStudio(AccountRecord.CreateGuest());
        }

        LoadSavedMediaPool();
        RebuildRulerTicks();
    }

    public void UpdateClock()
    {
        CurrentClockText = DateTime.Now.ToString("HH:mm:ss");
    }

    [RelayCommand]
    private void SwitchToLogin()
    {
        IsRegisterMode = false;
        AuthFeedbackMessage = string.Empty;
    }

    [RelayCommand]
    private void SwitchToRegister()
    {
        IsRegisterMode = true;
        AuthFeedbackMessage = string.Empty;
    }

    [RelayCommand]
    private void Login()
    {
        var result = _authService.Login(LoginUserId, LoginPassword);
        if (!result.Success || result.Account is null)
        {
            AuthFeedbackMessage = result.Message;
            return;
        }

        AuthFeedbackMessage = string.Empty;
        LoginPassword = string.Empty;
        EnterStudio(result.Account);
    }

    [RelayCommand]
    private void Register()
    {
        if (RegisterPassword != RegisterPasswordConfirm)
        {
            AuthFeedbackMessage = "패스워드와 패스워드 확인이 일치하지 않습니다.";
            return;
        }

        var result = _authService.Register(RegisterUsername, RegisterUserId, RegisterPassword);
        if (!result.Success || result.Account is null)
        {
            AuthFeedbackMessage = result.Message;
            return;
        }

        AuthFeedbackMessage = string.Empty;
        RegisterPassword = string.Empty;
        RegisterPasswordConfirm = string.Empty;
        EnterStudio(result.Account);
    }

    [RelayCommand]
    private void ContinueAsGuest()
    {
        AuthFeedbackMessage = string.Empty;
        EnterStudio(AccountRecord.CreateGuest());
    }

    [RelayCommand]
    private void Logout()
    {
        StopRequested?.Invoke();
        IsPlaying = false;
        CurrentAccount = null;
        IsAuthenticated = false;
        IsRegisterMode = false;
        AuthFeedbackMessage = string.Empty;
    }

    private void EnterStudio(AccountRecord account)
    {
        CurrentAccount = account;
        IsAuthenticated = true;
        LoadSavedMediaPool();
        StatusMessage = $"환영합니다, {CurrentUserDisplay}! · 구버전과 계정 및 즐겨찾기가 공유됩니다.";
    }

    [RelayCommand]
    private void ToggleFavoritesFilter()
    {
        ShowFavoritesOnly = !ShowFavoritesOnly;
        RefreshVisibleMediaPool();
    }

    private void LoadSavedMediaPool()
    {
        MediaPool.Clear();
        foreach (var entry in _mediaStore.LoadAll())
        {
            if (File.Exists(entry.FilePath))
            {
                MediaKind kind = Enum.TryParse<MediaKind>(entry.Kind, true, out var parsed)
                    ? parsed
                    : MediaKind.Video;

                MediaPool.Add(new MediaAsset
                {
                    Name = entry.Name,
                    FilePath = entry.FilePath,
                    Kind = kind,
                    IsFavorite = entry.IsFavorite,
                    Duration = TimeSpan.FromSeconds(entry.DurationSeconds)
                });
            }
        }
        RefreshVisibleMediaPool();
    }

    private void SaveMediaPool()
    {
        string ownerId = CurrentAccount?.UserId ?? string.Empty;
        var entries = MediaPool.Select(a => new SharedMediaEntry
        {
            Name = a.Name,
            FilePath = a.FilePath,
            Kind = a.Kind.ToString(),
            IsFavorite = a.IsFavorite,
            DurationSeconds = a.Duration.TotalSeconds,
            OwnerUserId = ownerId
        });
        _mediaStore.SaveAll(entries);
    }

    private void RefreshVisibleMediaPool()
    {
        VisibleMediaPool.Clear();
        foreach (var asset in MediaPool)
        {
            if (!ShowFavoritesOnly || asset.IsFavorite)
            {
                VisibleMediaPool.Add(asset);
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
            var probed = await _ffmpegRunner.ProbeDurationAsync(filePath);
            if (probed > TimeSpan.Zero)
            {
                asset.Duration = probed;
            }
            SaveMediaPool();
            RefreshVisibleMediaPool();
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
        SaveMediaPool();
        RefreshVisibleMediaPool();
    }

    [RelayCommand]
    private void RemoveMediaAsset(MediaAsset? asset)
    {
        if (asset is null) return;
        MediaPool.Remove(asset);
        SaveMediaPool();
        RefreshVisibleMediaPool();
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
                SaveMediaPool();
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
            var result = await _ffmpegRunner.ExtractAudioAsync(source, outputMp3Path);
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
            var result = await _ffmpegRunner.ExportTrimmedClipAsync(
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

    partial void OnCurrentAccountChanged(AccountRecord? value) => OnPropertyChanged(nameof(CurrentUserDisplay));
    partial void OnShowFavoritesOnlyChanged(bool value) => OnPropertyChanged(nameof(FavoritesFilterButtonText));
    partial void OnAuthFeedbackMessageChanged(string value) => OnPropertyChanged(nameof(HasAuthFeedback));
    partial void OnIsPlayingChanged(bool value) => OnPropertyChanged(nameof(PlayPauseButtonText));
    partial void OnCurrentMediaPathChanged(string value) => OnPropertyChanged(nameof(HasMedia));

    partial void OnCurrentTimeSecondsChanged(double value)
    {
        OnPropertyChanged(nameof(CurrentTimeText));
        OnPropertyChanged(nameof(PlayheadLeft));
    }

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
