using Avalonia;
using Avalonia.Media;
using Avalonia.Controls;
using System.Globalization;
namespace TrackEngineering;

public partial class Viewport
{
    partial void Extra(DrawingContext c, Wheel[] wheels)
    {
        var b = vm.Data.Belt;
        Point P(Point2 a) => Screen(a.X, a.Y);
        var stroke = ColorOf(Dark ? "#60dbce" : "#147c79");
        var belt = new Pen(ColorOf("#50387882"), Math.Max(1, b.Thickness * scale));
        var pen = new Pen(stroke, 1.6);
        if (ShowTrack)
        foreach (var s in Envelope.Wrap(wheels, b.Cord))
        {
            var a = s.Arc;
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(P(a.Start), false);
                g.ArcTo(P(a.At((a.From + a.To) / 2)), new Size(scale * a.Radius, scale * a.Radius), 0, false, SweepDirection.CounterClockwise);
                g.ArcTo(P(a.End), new Size(scale * a.Radius, scale * a.Radius), 0, false, SweepDirection.CounterClockwise);
                g.LineTo(P(s.Next));
                g.EndFigure(false);
            }
            if (b.Thickness > 0 && b.Thickness == 2 * b.Cord)
                c.DrawGeometry(null, belt, geo);
            c.DrawGeometry(null, pen, geo);
            c.DrawEllipse(stroke, null, P(a.Start), 3, 3);
            c.DrawEllipse(stroke, null, P(a.End), 3, 3);
        }
        if (vm.Current is { Pivot: not null } w)
        {
            var l = Lever.From(w);
            for (int i = 0; i < 32; i++)
            {
                Point A(int j) => P(l.At(l.Axis.Min + (l.Axis.Max - l.Axis.Min) * j / 32));
                c.DrawLine(new Pen(Brushes.DarkOrange, 1.5), A(i), A(i + 1));
            }
        }
        Forces(c);
    }
    partial void Forces(DrawingContext c);
}
public partial class Workspace
{
    partial void MoreTabs(Action<string, Control> tab)
    {
        tab(T("Гусеница", "Track"), Bar(B(T("+ Ведущее", "+ Drive"), () => Add(Kind.Drive)), B(T("+ Направляющее", "+ Idler"), () => Add(Kind.Idler)), B(T("+ Поддерживающий", "+ Return"), () => Add(Kind.Return)), B(T("Параметры", "Parameters"), () => { VM.Select([]); })));
        SolverTabs(tab);
    }
    partial void SolverTabs(Action<string, Control> tab);
    partial void WheelFields(Wheel w)
    {
        if (w.Pivot is { } p)
        {
            var a = Lever.From(w);
            fields.Children.Add(Label($"l = {1000 * a.Length:F2} mm     θ = {a.Angle.In(Unit.Degree):F2}°"));
            Field("θ min, °", p.Min, x => VM.Change(w with { Pivot = p with { Min = x } }), Unit.Degree);
            Field("θ max, °", p.Max, x => VM.Change(w with { Pivot = p with { Max = x } }), Unit.Degree);
            if (!w.LockX && !w.LockY && p.Max > p.Min && a.Angle >= p.Min && a.Angle <= p.Max)
            {
                var slider = new Slider { Minimum = p.Min, Maximum = p.Max, Value = a.Angle };
                slider.ValueChanged += (_, _) => { var pos = a.At(slider.Value); View.PreviewArm(w.Move(pos.X, pos.Y)); };
                fields.Children.Add(slider);
                fields.Children.Add(B(T("Применить угол", "Apply angle"), () => { var pos = a.At(slider.Value); VM.Change(w.Move(pos.X, pos.Y)); }));
            }
        }
    }
    partial void BeltFields()
    {
        var d = VM.Data;
        var b = d.Belt;
        var r = d.Requirements;
        Field("K", r.Safety, x => VM.Apply(d with { Requirements = r with { Safety = x } }), Unit.Ratio);
        Field("α ↑, °", r.Up, x => VM.Apply(d with { Requirements = r with { Up = x } }), Unit.Degree);
        Field("α ↓, °", r.Down, x => VM.Apply(d with { Requirements = r with { Down = x } }), Unit.Degree);
        void Set(Belt v) => VM.Apply(d with
        {
            Belt = v
        });
        Field(T("Шаг", "Pitch"), b.Pitch, x => Set(b with { Pitch = x }));
        Field(T("Корд", "Cord"), b.Cord, x => Set(b with { Cord = x }));
        Field(T("Толщина", "Thickness"), b.Thickness, x => Set(b with { Thickness = x }));
        Field(T("Ширина ленты", "Belt width"), b.Width, x => Set(b with { Width = x }));
        var links = new TextBox { Watermark = T("Число шагов", "Links"), Text = b.Links?.ToString() };
        fields.Children.Add(links);
        fields.Children.Add(B(T("Задать число шагов", "Set link count"), () => Set(b with { Links = string.IsNullOrWhiteSpace(links.Text) ? null : int.Parse(links.Text) })));
    }
    partial void Results()
    {
        var d = VM.Data;
        var ws = VM.Wheels;
        var b = d.Belt;
        var path = Envelope.Wrap(ws, b.Cord);
        if (path.Length > 0)
        {
            var length = path.Sum(s => s.Length);
            output.Children.Add(Label(T("Обвод по корду", "Cord length") + $"   {length * 1000:F2} mm" + (b.Links is int n ? $"     ΔL = {(length - n * b.Pitch) * 1000:F2} mm" : "")));
        }
        foreach (var (a, z) in Envelope.Overlaps(ws))
            output.Children.Add(Label(T("Пересечение проекций", "Projected overlap") + $"   {Array.IndexOf(ws, a) + 1} / {Array.IndexOf(ws, z) + 1}"));
        Solve();
        foreach (var (i, s) in path.Select((item, index) => (index, item)))
            output.Children.Add(Label($"#{i + 1}     W{Array.IndexOf(ws, s.Arc.Wheel) + 1}     φ = {s.Arc.Sweep.In(Unit.Degree):F2}°     ⌒ {s.Arc.Sweep * s.Arc.Radius * 1000:F2} mm      ─ {s.Straight * 1000:F2} mm"));
    }
    partial void Solve();
}
