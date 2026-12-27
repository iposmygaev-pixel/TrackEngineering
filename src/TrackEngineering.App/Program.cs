using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
namespace TrackEngineering;

public class Program : Application
{
    [STAThread] public static void Main(string[] args) => AppBuilder.Configure<Program>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    public override void Initialize()
    {
        Styles.Add(new FluentTheme { DensityStyle = DensityStyle.Compact });
        Resources["ControlCornerRadius"] = new CornerRadius(0);
        Resources["OverlayCornerRadius"] = new CornerRadius(0);
    }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new Workspace(Editor.Start(desktop.Args ?? []), new SessionStore());
        base.OnFrameworkInitializationCompleted();
    }
}
