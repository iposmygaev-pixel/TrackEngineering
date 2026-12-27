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
            var vm = Editor.Start(["--new"]);
            var blank = new Workspace(vm);
            blank.Show();
            blank.CaptureRenderedFrame()?.Dispose();
            using var fresh = blank.CaptureRenderedFrame();
            if (Environment.GetEnvironmentVariable("TRACK_SCREEN") is { } screenshot)
                fresh!.Save(Path.Combine(Path.GetDirectoryName(screenshot)!, "blank.png"));
            void Command(string name)
            {
                var action = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(blank).OfType<Avalonia.Controls.Button>().First(b => b.Content as string == name);
                action.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));
            }
            void Click(double x, double y)
            {
                var pos = blank.View.TranslatePoint(blank.View.Screen(x, y), blank)!.Value;
                blank.MouseDown(pos, MouseButton.Left);
                blank.MouseUp(pos, MouseButton.Left);
                blank.CaptureRenderedFrame()?.Dispose();
            }
            Command("+ Каток");
            Click(.3, .116);
            Assert.Single(vm.Wheels);
            Command("Балансир ±");
            Click(.15, .116);
            Assert.NotNull(vm.Current!.Pivot);
            Assert.InRange(Lever.From(vm.Current).Length, .145, .155);
            blank.View.SetPlane(Plane.Front);
            blank.CaptureRenderedFrame()?.Dispose();
            blank.View.SetPlane(Plane.Top);
            blank.CaptureRenderedFrame()?.Dispose();
            blank.View.SetPlane(Plane.Side);
            vm.Undo();
            vm.Undo();
            Assert.False(vm.Dirty);
            var tools = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(blank).OfType<Avalonia.Controls.TabControl>().Single();
            tools.SelectedIndex = 6;
            blank.CaptureRenderedFrame()?.Dispose();
            Command("Контур");
            Click(0, .2);
            Click(1, .2);
            Click(.9, .6);
            Click(0, .5);
            Command("Замкнуть");
            Assert.Equal(4, vm.Data.Outline!.Length);
            Command("Расстояние");
            Click(0, .2);
            Click(1, .2);
            Assert.Equal(AnchorKind.Vertex, vm.Data.Dimensions.Single().A.Kind);
            Command("Угол");
            Click(0, .2);
            Click(1, .2);
            Click(.9, .6);
            Assert.Equal(2, vm.Data.Dimensions.Length);
            using var drawing = blank.CaptureRenderedFrame();
            if (Environment.GetEnvironmentVariable("TRACK_SCREEN") is { } shot)
                drawing!.Save(Path.Combine(Path.GetDirectoryName(shot)!, "drawing.png"));
            vm.Undo();
            vm.Undo();
            vm.Undo();
            tools.SelectedIndex = 7;
            blank.CaptureRenderedFrame()?.Dispose();
            Command("Техническое задание…");
            var dialog = blank.OwnedWindows.Single();
            dialog.CaptureRenderedFrame()?.Dispose();
            using var brief = dialog.CaptureRenderedFrame();
            if (Environment.GetEnvironmentVariable("TRACK_SCREEN") is { } location)
                brief!.Save(Path.Combine(Path.GetDirectoryName(location)!, "brief.png"));
            dialog.Close();
            blank.Close();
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
