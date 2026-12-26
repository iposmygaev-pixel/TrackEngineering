using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Xunit;
namespace TrackEngineering;

public class EditorTest
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<Program>().UseSkia().UseHeadless(new() { UseHeadlessDrawing = false });
    [Fact]
    public async Task Screen()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(EditorTest));
        await session.Dispatch(() =>
        {
            var w = new Workspace();
            w.Show();
            w.CaptureRenderedFrame()?.Dispose();
            using var frame = w.CaptureRenderedFrame();
            Assert.NotNull(frame);
            if (Environment.GetEnvironmentVariable("TRACK_SCREEN") is { } path)
                frame.Save(path);
            if (Environment.GetEnvironmentVariable("TRACK_DEMO") is { } demo)
                Projects.Save(demo, w.VM.Data);
            var tabs = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(w).OfType<Avalonia.Controls.TabControl>().Single();
            tabs.SelectedIndex = 4;
            w.CaptureRenderedFrame()?.Dispose();
            var button = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(w).OfType<Avalonia.Controls.Button>().First(b => b.Content as string == "Рассчитать");
            button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
            Assert.NotNull(w.View.Result);
            using var solved = w.CaptureRenderedFrame();
            if (Environment.GetEnvironmentVariable("TRACK_SCREEN") is { } solvedPath)
                solved!.Save(solvedPath);
            var wheel = w.VM.Data.Wheels[0];
            Point p = w.View.TranslatePoint(w.View.Screen(wheel.X, wheel.Y), w)!.Value;
            var end = p + new Vector(25, 0);
            w.MouseDown(p, MouseButton.Left);
            w.MouseMove(end, RawInputModifiers.LeftMouseButton);
            w.MouseUp(end, MouseButton.Left);
            Assert.True(w.VM.Data.Wheels[0].X > wheel.X);
            w.VM.Undo();
            Assert.Equal(wheel, w.VM.Data.Wheels[0]);
            w.Language(true);
            w.CaptureRenderedFrame()?.Dispose();
            Assert.True(w.VM.Lang.English);
            w.Language(false);
            w.CaptureRenderedFrame()?.Dispose();
            w.Close();
        }, default);
    }
    [Fact]
    public void HistoryAndSave()
    {
        var v = new Editor();
        var w = v.Current!;
        v.Change(w with
        {
            LockX = true
        });
        Assert.Throws<InvalidOperationException>(() => v.Change(w with { X = 2 }));
        v.Add(Kind.Road, 2, .1);
        v.Undo();
        Assert.Equal(7, v.Data.Wheels.Length);
        v.Undo(true);
        var p = System.IO.Path.GetTempFileName();
        try
        {
            v.Save(p);
            v.Open(p);
            Assert.Equal(8, v.Data.Wheels.Length);
            Assert.True(v.Data.Wheels[0].LockX);
        }
        finally { File.Delete(p); File.Delete(p + ".bak"); }
    }
}
