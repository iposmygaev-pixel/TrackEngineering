using Avalonia;
using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Input;
using Xunit;
namespace TrackEngineering;

[Collection("Avalonia")]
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
            {
                frame.Save(path);
                frame.Save(Path.Combine(Path.GetDirectoryName(path)!, "homeui.png"));
            }
            if (Environment.GetEnvironmentVariable("TRACK_DEMO") is { } demo)
                Projects.Save(demo, w.VM.Data);
            var tabs = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(w).OfType<Avalonia.Controls.TabControl>().Single();
            void Snapshot(string name)
            {
                using var captured = w.CaptureRenderedFrame();
                if (Environment.GetEnvironmentVariable("TRACK_SCREEN") is { } location)
                    captured!.Save(Path.Combine(Path.GetDirectoryName(location)!, name + ".png"));
            }
            void Tap(Avalonia.Controls.Control control)
            {
                var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), w)!.Value;
                w.MouseDown(point, MouseButton.Left);
                w.MouseUp(point, MouseButton.Left);
                w.CaptureRenderedFrame()?.Dispose();
            }
            IEnumerable<T> Find<T>() => Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(w).OfType<T>();
            var initial = w.VM.Data;
            var pivot = initial.Wheels[1].Pivot!;
            var joint = w.View.TranslatePoint(w.View.Screen(pivot.X, pivot.Y), w)!.Value;
            w.MouseDown(joint, MouseButton.Left);
            w.MouseUp(joint, MouseButton.Left);
            Snapshot("arm");
            void Drag(Point from, Vector delta)
            {
                w.MouseDown(from, MouseButton.Left);
                w.MouseMove(from + delta, RawInputModifiers.LeftMouseButton);
                Assert.Same(initial, w.VM.Data);
                w.MouseUp(from + delta, MouseButton.Left);
                w.CaptureRenderedFrame()?.Dispose();
            }
            Drag(joint, new Vector(12, -9));
            Assert.True(w.VM.Current!.Pivot!.Y > pivot.Y);
            Assert.Equal(initial.Wheels[1].Y, w.VM.Current.Y);
            w.VM.Undo();
            w.CaptureRenderedFrame()?.Dispose();
            var centre = w.View.TranslatePoint(w.View.Screen(initial.Wheels[1].X, initial.Wheels[1].Y), w)!.Value;
            foreach (var mode in new[] { ArmMode.Rotate, ArmMode.Resize, ArmMode.Translate })
            {
                Find<ComboBox>().Single(b => b.Name == "ArmDragMode").SelectedIndex = (int)mode;
                Drag(centre, new Vector(20, -35));
                var lever = Lever.From(w.VM.Current!);
                if (mode == ArmMode.Rotate)
                    Assert.Equal(0, lever.Angle, 10);
                if (mode == ArmMode.Resize)
                    Assert.True(lever.Length > .15);
                else
                    Assert.Equal(.15, lever.Length, 10);
                if (mode == ArmMode.Translate)
                    Assert.True(lever.Axis.X > pivot.X);
                else
                    Assert.Equal(pivot, lever.Axis);
                w.VM.Undo();
                w.CaptureRenderedFrame()?.Dispose();
            }
            Assert.Equal(initial.Wheels[1], w.VM.Current);
            Assert.Contains(Find<Avalonia.Controls.TextBlock>(), label => label.Text == "Неподвижная ось");
            Tap(Find<Avalonia.Controls.TextBlock>().First(t => t.Text == "Массы и центр масс"));
            Assert.Null(w.VM.Current);
            Tap(Find<Avalonia.Controls.TextBlock>().First(t => t.Text == "01   Опорный каток"));
            Assert.Equal(initial.Wheels[0], w.VM.Current);
            Tap(Find<Avalonia.Controls.Button>().First(b => b.Content as string == "Балансир"));
            Assert.Same(initial, w.VM.Data);
            Assert.Contains(Find<Avalonia.Controls.TextBlock>(), label => label.Text == "Неподвижная ось");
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
            Tap(Find<Avalonia.Controls.Button>().First(b => b.Content as string == "Switch theme"));
            Assert.True(w.View.Dark);
            Snapshot("dark");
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
            Command("Балансир");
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
    public async Task NumericAnglesAndSlidersStayInSync()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(EditorTest));
        await session.Dispatch(() =>
        {
            var window = new Workspace();
            window.Show();
            void Frame() => window.CaptureRenderedFrame()?.Dispose();
            T Named<T>(string id) where T : Control => window.GetVisualDescendants().OfType<T>().Single(x => x.Name == id);
            void Enter(TextBox input, string text)
            {
                input.Focus();
                input.SelectAll();
                window.KeyTextInput(text);
                Frame();
            }
            void Click(string text)
            {
                var button = window.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == text);
                var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                Frame();
            }
            Frame();
            var initial = window.VM.Data;
            Click("Балансир");
            var arm = Named<TextBox>("ArmDegrees");
            var travel = Named<Slider>("ArmSlider");
            Enter(arm, "-12,375");
            Assert.Equal(-12.375, travel.Value, 10);
            Assert.Same(initial, window.VM.Data);
            Enter(arm, "-41");
            Assert.False(window.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Применить угол").IsEnabled);
            travel.Value = -18.125;
            Assert.Equal((-18.125).ToString("G15"), arm.Text);
            Enter(arm, "-12.375");
            Click("Применить угол");
            Assert.Equal(-12.375, Lever.From(window.VM.Current!).Angle.In(Unit.Degree), 10);
            window.VM.Undo();
            Frame();
            Click("Поверка");
            var slope = Named<TextBox>("SlopeDegrees");
            var slider = Named<Slider>("SlopeSlider");
            Enter(slope, "32,75");
            Assert.Equal(32.75, slider.Value, 12);
            Assert.Equal(3924 * Math.Cos(32.75 * Math.PI / 180), window.View.Result!.Load, 8);
            if (Environment.GetEnvironmentVariable("TRACK_SCREEN") is { } path)
            {
                using var frame = window.CaptureRenderedFrame();
                frame!.Save(Path.Combine(Path.GetDirectoryName(path)!, "slope.png"));
            }
            Click("Рассчитать");
            Assert.Equal(3924 * Math.Cos(32.75 * Math.PI / 180), window.View.Result!.Load, 8);
            Enter(slope, "55.01");
            Assert.Null(window.View.Result);
            Enter(slope, "NaN");
            Assert.Null(window.View.Result);
            Enter(slope, "-12.125");
            Assert.Equal(.45 + .48125 * Math.Tan(-12.125 * Math.PI / 180), window.View.Result!.EffectiveX, 10);
            slider.Value = 15.5;
            Assert.Equal(15.5.ToString("G15"), slope.Text);
            Assert.Equal(3924 * Math.Cos(15.5 * Math.PI / 180), window.View.Result!.Load, 8);
            Assert.Same(initial, window.VM.Data);
            window.Close();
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
