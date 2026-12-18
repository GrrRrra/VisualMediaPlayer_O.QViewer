using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;

namespace OQCore.FFmpeg;

public sealed class FfmpegRunner
{
    public Task<(bool Success, string Message)> ExtractAudioAsync(string sourcePath, string outputMp3Path)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            return Task.FromResult((false, "원본 영상 파일을 찾을 수 없습니다."));

        string args = $"-y -i \"{sourcePath}\" -q:a 0 -map a \"{outputMp3Path}\"";
        return RunFfmpegAsync(args, "오디오(MP3) 추출이 완료되었습니다.");
    }

    public Task<(bool Success, string Message)> ExportTrimmedClipAsync(
        string sourcePath,
        string outputPath,
        double startSeconds,
        double durationSeconds)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            return Task.FromResult((false, "원본 영상 파일을 찾을 수 없습니다."));

        string start = startSeconds.ToString("0.###", CultureInfo.InvariantCulture);
        string duration = Math.Max(0.1, durationSeconds).ToString("0.###", CultureInfo.InvariantCulture);
        string args = $"-y -ss {start} -i \"{sourcePath}\" -t {duration} -c copy \"{outputPath}\"";
        return RunFfmpegAsync(args, "선택 구간 영상 내보내기가 완료되었습니다.");
    }

    public async Task<TimeSpan> ProbeDurationAsync(string filePath)
    {
        try
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = "ffprobe",
                Arguments = $"-v error -show_entries format=duration -of default=noprint_wrappers=1:nokey=1 \"{filePath}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            process.Start();
            string stdout = await process.StandardOutput.ReadToEndAsync();
            await Task.Run(() => process.WaitForExit());

            if (process.ExitCode == 0 &&
                double.TryParse(stdout.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) &&
                seconds > 0)
            {
                return TimeSpan.FromSeconds(seconds);
            }
        }
        catch
        {
            // ffprobe 미설치 시 LibVLC 메타데이터 길이로 fallback
        }

        return TimeSpan.Zero;
    }

    private static async Task<(bool Success, string Message)> RunFfmpegAsync(string arguments, string successMessage)
    {
        try
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = "ffmpeg",
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            process.Start();
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();

            await Task.Run(() => process.WaitForExit());
            await Task.WhenAll(stdoutTask, stderrTask);

            if (process.ExitCode != 0)
                return (false, $"FFmpeg 오류 (코드 {process.ExitCode}):\n{stderrTask.Result}");

            return (true, successMessage);
        }
        catch (Win32Exception)
        {
            return (false, "ffmpeg 실행 파일을 찾을 수 없습니다. FFmpeg를 설치하고 시스템 PATH에 등록해 주세요.");
        }
        catch (Exception ex)
        {
            return (false, $"FFmpeg 실행 중 오류: {ex.Message}");
        }
    }
}
