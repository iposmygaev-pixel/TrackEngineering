using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Xunit;
namespace TrackEngineering;

[Collection("Avalonia")]
public class TravelTest
{
    [Fact]
    public void ExampleFitsNominalLengthAndRetainsUnloadedReturnRoller()
    {
        var m = Projects.Read(Path.Combine(AppContext.BaseDirectory, "Tensioner.trackproj"));
        var idler = m.Wheels.Single(x => x.Kind == Kind.Idler);
        var travel = new IdlerTravel(m.Wheels, idler.Id, m.Belt.Cord);
        var fit = travel.Solve(m.Belt.Nominal!.Value);
        var candidate = Assert.Single(fit.Solutions);
        Assert.InRange(candidate.Position, .011142, .011143);
        Assert.Equal(0, idler.Guide!.Position);
        var changed = m.Wheels.Select(w => w.Id == idler.Id ? travel.At(candidate.Position) : w).ToArray();
        Assert.Equal(3.6, Envelope.Wrap(changed, m.Belt.Cord).Sum(x => x.Length), 8);
        var path = Envelope.Wrap(m.Wheels, m.Belt.Cord);
        Assert.Equal(.0075017, TrackContact.Find(m.Wheels[^1], m.Belt, path).Gap!.Value, 7);
        Assert.Equal(.011976, Clearance.Check(m, false).Min(x => x.Minimum.Gap), 6);
    }

    [Fact]
    public void RotaryExampleRoundTripAndMirror()
    {
        var vm = new Editor();
        vm.Apply(Projects.Read(Path.Combine(AppContext.BaseDirectory, "Rotary.trackproj")));
        var idler = vm.Wheels.Single(x => x.Kind == Kind.Idler);
        var guide = idler.Rotary!;
        vm.Select([idler.Id]);
        var travel = new IdlerTravel(vm.Wheels, idler.Id, vm.Data.Belt.Cord);
        var solution = Assert.Single(travel.Solve(vm.Data.Belt.Nominal!.Value).Solutions);
        var moved = travel.At(solution.Position);
        Assert.Equal(-85.804475720686, moved.Rotary!.Angle.In(Unit.Degree), 7);
        Assert.Equal(guide.Axis(idler).X, moved.Rotary.Axis(moved).X, 12);
        Assert.Throws<InvalidDataException>(() => vm.Change(idler with { Rotary = guide with { Max = -2 } }));
        Assert.Throws<InvalidDataException>(() => vm.Change(idler with { Guide = new(-.1, .1, 0) }));
        vm.Change(moved);
        var path = Path.GetTempFileName();
        try
        {
            Projects.Save(path, vm.Data, false);
            var d = Projects.Read(path);
            Assert.Equal(moved, d.Wheels.Single(x => x.Id == idler.Id));
            Assert.Equal(3.6, Envelope.Wrap(d.Wheels, d.Belt.Cord).Sum(x => x.Length), 8);
            vm.Paste(true);
            var mirror = vm.Current!.Rotary!;
            Assert.Equal(Math.PI - moved.Rotary.Angle, mirror.Angle, 12);
            Assert.Equal(Math.PI - guide.Max, mirror.Min, 12);
            Assert.Equal(Math.PI - guide.Min, mirror.Max, 12);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void GuideAndOffsetRoundTripAndMirror()
    {
        var vm = new Editor();
        var wheel = vm.Wheels.Single(x => x.Kind == Kind.Idler);
        vm.Select([wheel.Id]);
        var changed = wheel with
        {
            Guide = new(-.07, .04, .2, .013),
            OffsetZ = -.025
        };
        vm.Change(changed);
        vm.Apply(vm.Data with
        {
            Belt = vm.Data.Belt with
            {
                FixedLength = 3.6
            }
        });
        var path = Path.GetTempFileName();
        try
        {
            Projects.Save(path, vm.Data, false);
            var d = Projects.Read(path);
            Assert.Equal(3.6, d.Belt.Nominal);
            Assert.Equal(changed, d.Wheels.Single(x => x.Id == wheel.Id));
            Assert.Throws<InvalidDataException>(() => (d with { Belt = d.Belt with { Links = 72 } }).Validate());
            Assert.Throws<InvalidDataException>(() => vm.Change(changed with { Guide = new(-.05, .01, 0, .02) }));
            vm.Paste(true);
            Assert.Equal(Math.PI - .2, vm.Current!.Guide!.Direction, 12);
            Assert.Equal(changed.OffsetZ, vm.Current.OffsetZ);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task TravelPreviewAndClearances()
    {
        using var session = HeadlessUnitTestSession.StartNew(typeof(EditorTest));
        await session.Dispatch(() =>
        {
            var vm = new Editor();
            vm.Apply(vm.Data with
            {
                Belt = vm.Data.Belt with
                {
                    Links = 72
                }
            });
            var w = new Workspace(vm);
            w.Show();
            void Frame() => w.CaptureRenderedFrame()?.Dispose();
            void Snap(string name)
            {
                using var captured = w.CaptureRenderedFrame();
                if (Environment.GetEnvironmentVariable("TRACK_SCREEN") is { } path)
                    captured!.Save(Path.Combine(Path.GetDirectoryName(path)!, name + ".png"));
            }
            IEnumerable<T> Find<T>() => w.GetVisualDescendants().OfType<T>();
            void Click(Control control)
            {
                var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), w)!.Value;
                w.MouseDown(point, MouseButton.Left);
                w.MouseUp(point, MouseButton.Left);
                Frame();
            }
            void Press(string title) => Click(Find<Button>().First(b => b.Content is string s && s.StartsWith(title)));
            Frame();
            Find<TabControl>().Single().SelectedIndex = 2;
            Frame();
            Press("Натяжитель");
            Press("Добавить дуговой натяжитель");
            var rotaryData = vm.Data;
            Assert.NotNull(vm.Current!.Rotary);
            var degrees = Find<TextBox>().Single(x => x.Name == "TravelDegrees");
            degrees.Focus();
            degrees.SelectAll();
            w.KeyTextInput("-120");
            Frame();
            Assert.Equal(-120, Find<Slider>().Single(x => x.Name == "TravelSlider").Value, 10);
            degrees.SelectAll();
            w.KeyTextInput("-120,001");
            Frame();
            Assert.False(Find<Button>().Single(b => b.Content as string == "Применить ход").IsEnabled);
            degrees.SelectAll();
            w.KeyTextInput("-88,25");
            Frame();
            Assert.Equal(-88.25, Find<Slider>().Single(x => x.Name == "TravelSlider").Value, 10);
            Press("Показать θ");
            Snap("rotary");
            Assert.Same(rotaryData, vm.Data);
            Press("Применить ход");
            Assert.Equal(3.6, Envelope.Wrap(vm.Wheels, vm.Data.Belt.Cord).Sum(x => x.Length), 8);
            Assert.Equal(.46, vm.Current!.Rotary!.Axis(vm.Current).Y, 10);
            vm.Undo();
            vm.Undo();
            Frame();
            Press("Добавить направляющую");
            var before = vm.Data;
            Assert.NotNull(vm.Current!.Guide);
            var field = Find<TextBox>().Single(x => x.Name == "TravelMillimetres");
            field.Focus();
            field.SelectAll();
            w.KeyTextInput("12,375");
            Frame();
            Assert.Equal(12.375, Find<Slider>().Single(x => x.Name == "TravelSlider").Value, 10);
            Press("Показать s");
            Snap("guide");
            Assert.Same(before, vm.Data);
            Press("Применить ход");
            Assert.NotSame(before, vm.Data);
            Assert.Equal(3.6, Envelope.Wrap(vm.Wheels, vm.Data.Belt.Cord).Sum(x => x.Length), 8);
            vm.Undo();
            Frame();
            Assert.Same(before, vm.Data);
            Press("Участки обвода");
            Snap("wrap");
            Press("Контакты");
            Snap("contacts");
            Assert.Contains(Find<TextBlock>(), x => x.Text == "Касание");
            Assert.Contains(Find<TextBlock>(), x => x.Text == "Нет контакта");
            Press("Зазоры");
            var row = Find<TextBlock>().First(x => x.Text is "Зазор" or "Пересечение" or "Касание");
            Click(row);
            Snap("clearances");
            Assert.Same(before, vm.Data);
            vm.Undo();
            vm.Undo();
            Assert.False(vm.Dirty);
            w.Close();
        }, default);
    }
}
