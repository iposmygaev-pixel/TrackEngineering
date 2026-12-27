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
        if (vm.Current is { Pivot: not null } w && ShowArmPath)
        {
            var l = Lever.From(w);
            Point A(int j) => P(l.At(l.Axis.Min + (l.Axis.Max - l.Axis.Min) * j / 32));
            var center = preview == null ? Screen(w.X, w.Y) : Screen(preview.X, preview.Y);
            var pathPen = new Pen(ColorOf(Dark ? "#FFB565" : "#B8520B"), 1.5);
            for (int i = 0; i < 32; i++)
                if (((Vector)(A(i) - center)).Length > 8)
                    c.DrawLine(pathPen, A(i), A(i + 1));
            foreach (int i in new[] { 0, 32 })
                c.DrawEllipse(null, pathPen, A(i), 3, 3);
        }
        Forces(c);
    }
    partial void Forces(DrawingContext c);
}
public partial class Workspace
{
    partial void MoreTabs(Action<string, Control> tab)
    {
        tab(T("Гусеница", "Track"), Bar(
            Tool("drive", T("Ведущее", "Drive"), () => Add(Kind.Drive), active: () => VM.Adding == Kind.Drive),
            Tool("idler", T("Направляющее", "Idler"), () => Add(Kind.Idler), active: () => VM.Adding == Kind.Idler),
            Tool("return", T("Поддерживающий", "Return roller"), () => Add(Kind.Return), active: () => VM.Adding == Kind.Return), Divide(),
            Tool("track", T("Лента", "Belt"), () => Navigate(Section.Belt)),
            Tool("table", T("Участки обвода", "Wrap sections"), () => ShowOutput(Report.Wrap))));
        SolverTabs(tab);
    }
    partial void SolverTabs(Action<string, Control> tab);
    partial void WheelFields(Wheel w)
    {
        if (w.Pivot is { } p)
        {
            var a = Lever.From(w);
            GroupTitle(T("Кинематика", "Kinematics"));
            ValueRow(T("Длина рычага", "Arm length"), $"{a.Length * 1000:F2} {Mm}");
            var angleText = Caption("", Blue, 13, true);
            void Show(double t) => angleText.Text = T("Угол", "Angle") + $"   {t.In(Unit.Degree):0.00####}°     ΔY  {(a.At(t).Y - w.Y) * 1000:+0.00;-0.00;0} {Mm}";
            Show(a.Angle);
            angleText.Margin = new(10, 6);
            fields.Children.Add(angleText);
            Field(T("Мин. угол", "Min. angle"), p.Min, x => VM.Change(w with { Pivot = p with { Min = x } }), Unit.Degree);
            Field(T("Макс. угол", "Max. angle"), p.Max, x => VM.Change(w with { Pivot = p with { Max = x } }), Unit.Degree);
            if (!w.LockX && !w.LockY && p.Max > p.Min && a.Angle >= p.Min && a.Angle <= p.Max)
            {
                var editor = new AngleInput("Arm", T("Угол балансира", "Arm angle"),
                    p.Min.In(Unit.Degree), p.Max.In(Unit.Degree), a.Angle.In(Unit.Degree)) { Margin = new(10, 0) };
                fields.Children.Add(editor);
                Wheel At(double degrees)
                {
                    var pos = a.At(degrees.SI(Unit.Degree));
                    return w.Move(pos.X, pos.Y);
                }
                var apply = B(T("Применить угол", "Apply angle"), () =>
                {
                    if (editor.Degrees is double degrees)
                        VM.Change(At(degrees));
                });
                editor.Changed += () =>
                {
                    apply.IsEnabled = editor.Degrees.HasValue;
                    if (editor.Degrees is double degrees)
                    {
                        Show(degrees.SI(Unit.Degree));
                        View.PreviewArm(At(degrees));
                    }
                    else
                    {
                        angleText.Text = T("Проверьте угол и пределы", "Check angle and limits");
                        View.PreviewArm(null);
                    }
                };
                apply.Background = SelectColor;
                apply.Foreground = Blue;
                apply.Margin = new(10, 4);
                fields.Children.Add(apply);
            }
        }
    }
    partial void BeltFields()
    {
        var d = VM.Data;
        var b = d.Belt;
        GroupTitle(T("Поперечное сечение и шаг", "Cross-section and pitch"));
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
    partial void Solve();
}
