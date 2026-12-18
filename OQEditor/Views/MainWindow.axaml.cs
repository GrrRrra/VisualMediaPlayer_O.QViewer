using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using LibVLCSharp.Shared;
using OQEditor.ViewModels;

namespace OQEditor.Views;

public partial class MainWindow : Window
{
    private LibVLC? _libVlc;
    private MediaPlayer? _mediaPlayer;
    private DispatcherTimer? _progressTimer;

    private MainWindowViewModel? ViewModel => DataContext as MainWindowViewModel;

    public MainWindow()
    {
        InitializeComponent();

        AddHandler(DragDrop.DragOverEvent, OnDragOver);
        AddHandler(DragDrop.DropEvent, OnDrop);

        Opened += OnWindowOpened;
        Closing += OnWindowClosing;
        KeyDown += OnWindowKeyDown;
    }

    private async void OnWindowOpened(object? sender, EventArgs e)
    {
        InitializeVlc();
        BindViewModelEvents();

        _progressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _progressTimer.Tick += OnProgressTimerTick;
        _progressTimer.Start();

        if (ViewModel is not null && !string.IsNullOrWhiteSpace(ViewModel.PendingStartupMediaPath))
        {
            await ViewModel.ImportMediaFileAsync(ViewModel.PendingStartupMediaPath);
        }
    }

    private void InitializeVlc()
    {
        try
        {
            _libVlc = new LibVLC();
            _mediaPlayer = new MediaPlayer(_libVlc);
            PreviewVideoView.MediaPlayer = _mediaPlayer;

            if (ViewModel is not null)
            {
                _mediaPlayer.Volume = ViewModel.Volume;
                _mediaPlayer.Mute = ViewModel.IsMuted;
            }
        }
        catch (Exception ex)
        {
            if (ViewModel is not null)
            {
                ViewModel.StatusMessage = $"LibVLC 초기화 경고: {ex.Message}";
            }
        }
    }

    private void BindViewModelEvents()
    {
        if (ViewModel is null) return;

        ViewModel.PlayMediaRequested += path =>
        {
            if (_libVlc is null || _mediaPlayer is null) return;
            using var media = new Media(_libVlc, path, FromType.FromPath);
            _mediaPlayer.Play(media);
            _mediaPlayer.Volume = ViewModel.Volume;
            _mediaPlayer.Mute = ViewModel.IsMuted;
            _mediaPlayer.SetRate((float)ViewModel.PlaybackSpeed);
        };

        ViewModel.TogglePlayPauseRequested += () =>
        {
            if (_mediaPlayer is null) return;
            if (_mediaPlayer.IsPlaying)
            {
                _mediaPlayer.Pause();
                ViewModel.IsPlaying = false;
            }
            else if (_mediaPlayer.Media is not null)
            {
                _mediaPlayer.Play();
                ViewModel.IsPlaying = true;
            }
        };

        ViewModel.StopRequested += () => _mediaPlayer?.Stop();

        ViewModel.SeekRequested += seconds =>
        {
            if (_mediaPlayer is not null && _mediaPlayer.Length > 0)
            {
                _mediaPlayer.Time = (long)(seconds * 1000);
            }
        };

        ViewModel.VolumeChangedRequested += (volume, muted) =>
        {
            if (_mediaPlayer is null) return;
            _mediaPlayer.Volume = volume;
            _mediaPlayer.Mute = muted;
        };

        ViewModel.SpeedChangedRequested += speed => _mediaPlayer?.SetRate(speed);
    }

    private void OnProgressTimerTick(object? sender, EventArgs e)
    {
        if (ViewModel is null) return;
        ViewModel.UpdateClock();

        if (_mediaPlayer is null || _mediaPlayer.Media is null) return;

        double currentSeconds = Math.Max(0, _mediaPlayer.Time / 1000.0);
        double durationSeconds = Math.Max(0, _mediaPlayer.Length / 1000.0);
        ViewModel.UpdatePlaybackProgress(currentSeconds, durationSeconds, _mediaPlayer.IsPlaying);
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        _progressTimer?.Stop();
        PreviewVideoView.MediaPlayer = null;
        _mediaPlayer?.Stop();
        _mediaPlayer?.Dispose();
        _libVlc?.Dispose();
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (ViewModel is null || !ViewModel.IsAuthenticated) return;
        if (FocusManager?.GetFocusedElement() is TextBox) return;

        switch (e.Key)
        {
            case Key.Space:
                ViewModel.TogglePlayPauseCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Left:
                ViewModel.SkipBackwardCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Right:
                ViewModel.SkipForwardCommand.Execute(null);
                e.Handled = true;
                break;
            case Key.Delete:
                ViewModel.DeleteSelectedClipCommand.Execute(null);
                e.Handled = true;
                break;
        }
    }

    private void OnSeekSliderPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (ViewModel is not null && sender is Slider slider)
        {
            ViewModel.RequestSeek(slider.Value);
        }
    }

    private void OnTimelineSurfacePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (ViewModel is null) return;
        var point = e.GetPosition(TimelineSurface);
        double clickedSeconds = Math.Max(0, point.X / ViewModel.TimelineZoom);
        ViewModel.RequestSeek(clickedSeconds);
    }

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.Data.Contains(DataFormats.Files)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        if (ViewModel is null || !e.Data.Contains(DataFormats.Files)) return;

        var files = e.Data.GetFiles();
        if (files is null) return;

        foreach (var item in files)
        {
            string? path = item.TryGetLocalPath();
            if (!string.IsNullOrEmpty(path))
            {
                await ViewModel.ImportMediaFileAsync(path);
            }
        }
    }

    private async void OnImportMediaClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null) return;

        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "미디어 파일 가져오기",
            AllowMultiple = true,
            FileTypeFilter = new List<FilePickerFileType>
            {
                new("미디어 파일") { Patterns = new[] { "*.mp4", "*.mkv", "*.mov", "*.avi", "*.webm", "*.mp3", "*.wav" } },
                FilePickerFileTypes.All
            }
        });

        foreach (var file in files)
        {
            string? path = file.TryGetLocalPath();
            if (!string.IsNullOrEmpty(path))
            {
                await ViewModel.ImportMediaFileAsync(path);
            }
        }
    }

    private async void OnExportAudioClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null) return;

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "오디오(MP3)로 내보내기",
            DefaultExtension = "mp3",
            SuggestedFileName = "extracted_audio.mp3",
            FileTypeChoices = new[] { new FilePickerFileType("MP3 Audio") { Patterns = new[] { "*.mp3" } } }
        });

        string? path = file?.TryGetLocalPath();
        if (!string.IsNullOrEmpty(path))
        {
            await ViewModel.ExportAudioAsync(path);
        }
    }

    private async void OnExportVideoClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null) return;

        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "선택 클립 영상 내보내기",
            DefaultExtension = "mp4",
            SuggestedFileName = "edited_clip.mp4",
            FileTypeChoices = new[] { new FilePickerFileType("MP4 Video") { Patterns = new[] { "*.mp4" } } }
        });

        string? path = file?.TryGetLocalPath();
        if (!string.IsNullOrEmpty(path))
        {
            await ViewModel.ExportSelectedClipAsync(path);
        }
    }
}
