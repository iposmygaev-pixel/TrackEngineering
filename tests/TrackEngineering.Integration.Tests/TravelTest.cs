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
