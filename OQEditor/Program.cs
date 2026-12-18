using System;
using Avalonia;
using LibVLCSharp.Shared;

namespace OQEditor;

internal sealed class Program
{
    public static string? InitialMediaPath { get; private set; }
    public static string? InitialUserId { get; private set; }

    [STAThread]
    public static void Main(string[] args)
    {
        ParseArguments(args);

        try
        {
            Core.Initialize();
        }
        catch
        {
            // LibVLC 네이티브 런타임이 없는 환경에서도 UI 자체는 열리도록 방어
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    private static void ParseArguments(string[] args)
    {
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--open", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                InitialMediaPath = args[++i];
            }
            else if (string.Equals(args[i], "--user", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                InitialUserId = args[++i];
            }
        }
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
