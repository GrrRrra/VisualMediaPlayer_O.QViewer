using System;
using Avalonia;
using LibVLCSharp.Shared;

namespace OQEditor;

internal sealed class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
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

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
