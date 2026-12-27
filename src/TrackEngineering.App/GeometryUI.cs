using Avalonia;
using Avalonia.Media;
using Avalonia.Controls;
using System.Globalization;
namespace TrackEngineering;

public partial class Viewport
{
    internal bool ShowSections
    {
        get; set;
    }
    internal bool ShowContacts
    {
        get; set;
    }
    partial void Extra(DrawingContext c, Wheel[] wheels)
    {
        var b = vm.Data.Belt;
        Point P(Point2 a) => Screen(a.X, a.Y);
        var stroke = ColorOf(Dark ? "#60dbce" : "#147c79");
        var belt = new Pen(ColorOf("#50387882"), Math.Max(1, b.Thickness * scale));
        var pen = new Pen(stroke, 1.6);
        if (ShowTrack)
        {
            var path = Envelope.Wrap(wheels.Where(x => TrackContact.InWidth(x, b)).ToArray(), b.Cord);
            int index = 0;
            foreach (var s in path)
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
                if (ShowSections)
                {
                    var normal = new Vector(Math.Cos(a.To), -Math.Sin(a.To));
                    var middle = P(a.End) + (P(s.Next) - P(a.End)) * .5;
                    var tag = middle + normal * (14 + b.Thickness * scale / 2);
                    var text = new FormattedText($"{++index:00}", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 12, stroke);
                    c.DrawRectangle(ColorOf(Dark ? "#202A34" : "#FFFFFF"), new Pen(stroke), new Rect(tag.X - 12, tag.Y - 9, 24, 18));
                    c.DrawText(text, tag - new Vector(text.Width / 2, text.Height / 2));
                }
            }
            if (ShowContacts)
                foreach (var wheel in wheels)
                {
                    var contact = TrackContact.Find(wheel, b, path);
                    if (contact.Kind is TrackContactKind.Gap or TrackContactKind.OutsideWidth)
                    {
                        var center = Screen(wheel.X, wheel.Y);
                        double r = wheel.Radius * scale;
                        var warning = ColorOf(Dark ? "#FFB565" : "#B8520B");
                        c.DrawEllipse(null, new Pen(warning, 2, DashStyle.Dash), center, r, r);
                        if (contact.Point is { } p && contact.Gap is double gap)
                            c.DrawLine(new Pen(warning, 2), P(p), P(p) + (P(p) - center) * (gap / wheel.Radius));
                    }
                    else if (contact.Point is { } tangent)
                        c.DrawEllipse(stroke, null, P(tangent), 4, 4);
                }
        }
        if (vm.Current is { Pivot: not null } w && ShowArmPath)
        {
            var l = Lever.From(wheels.First(t => t.Id == w.Id));
            Point A(int j) => P(l.At(l.Axis.Min + (l.Axis.Max - l.Axis.Min) * j / 32));
            var center = preview == null ? Screen(w.X, w.Y) : Screen(preview.X, preview.Y);
            var pathPen = new Pen(ColorOf(Dark ? "#FFB565" : "#B8520B"), 1.5);
            for (int i = 0; i < 32; i++)
                if (((Vector)(A(i) - center)).Length > 8)
                    c.DrawLine(pathPen, A(i), A(i + 1));
            foreach (int i in new[] { 0, 32 })
                c.DrawEllipse(null, pathPen, A(i), 3, 3);
        }
        DrawGuide(c);
        DrawClearance(c);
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
            Tool("idler", T("Натяжитель", "Tensioner"), OpenGuide, active: () => section == Section.Guide,
                enabled: () => VM.Wheels.Any(w => w.Kind == Kind.Idler && w.Pivot == null)),
            Tool("table", T("Участки обвода", "Wrap sections"), () => ShowOutput(Report.Wrap)),
            Tool("wheel", T("Контакты", "Contacts"), () => ShowOutput(Report.Contacts)),
            Tool("distance", T("Зазоры", "Clearances"), () => { View.SetPlane(Plane.Side); ShowOutput(Report.Clearances); })));
        SolverTabs(tab);
    }
    partial void SolverTabs(Action<string, Control> tab);
    partial void WheelFields(Wheel w)
    {
        if (w.Pivot is { } p)
        {
            var a = Lever.From(w);
            GroupTitle(T("Кинематика", "Kinematics"));
            Field(T("Длина рычага", "Arm length"), a.Length, x => VM.Change(ArmMotion.Resize(w, x)), locked: w.LockX || w.LockY);
            var angleText = Caption("", Blue, 13, true);
            void Show(double t) => angleText.Text = T("Угол", "Angle") + $"   {t.In(Unit.Degree):0.00####}°     ΔY  {(a.At(t).Y - w.Y) * 1000:+0.00;-0.00;0} {Mm}";
            Show(a.Angle);
            angleText.Margin = new(10, 6);
            fields.Children.Add(angleText);
            Field(T("Мин. угол", "Min. angle"), p.Min, x => VM.Change(w with { Pivot = p with { Min = x } }), Unit.Degree);
            Field(T("Макс. угол", "Max. angle"), p.Max, x => VM.Change(w with { Pivot = p with { Max = x } }), Unit.Degree);
            if (!w.LockX && !w.LockY && p.Max > p.Min && a.Angle >= p.Min && a.Angle <= p.Max)
            {
                var editor = new RangeInput("Arm", T("Угол балансира", "Arm angle"),
                    p.Min.In(Unit.Degree), p.Max.In(Unit.Degree), a.Angle.In(Unit.Degree))
                {
                    Margin = new(10, 0)
                };
                fields.Children.Add(editor);
                Wheel At(double degrees)
                {
                    var pos = a.At(degrees.SI(Unit.Degree));
                    return w.Move(pos.X, pos.Y);
                }
                var apply = B(T("Применить угол", "Apply angle"), () =>
                {
                    if (editor.Number is double degrees)
                        VM.Change(At(degrees));
                });
                editor.Changed += () =>
                {
                    apply.IsEnabled = editor.Number.HasValue;
                    if (editor.Number is double degrees)
                    {
                        Show(degrees.SI(Unit.Degree));
                        View.PreviewWheel(At(degrees));
                    }
                    else
                    {
                        angleText.Text = T("Проверьте угол и пределы", "Check angle and limits");
                        View.PreviewWheel(null);
                    }
                };
                apply.Background = SelectColor;
                apply.Foreground = Blue;
                apply.Margin = new(10, 4);
                fields.Children.Add(apply);
            }
            else if (w.LockX || w.LockY)
                Hint(T("Для поворота и изменения длины снимите фиксацию X и Y.", "Unlock X and Y to rotate or resize."));
            else
                Hint(T("Проверьте текущий угол и пределы хода.", "Check the current angle and travel limits."));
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
        GroupTitle(T("Номинальная длина корда", "Nominal cord length"));
        TextField(T("Число шагов", "Pitch count"), b.Links?.ToString(), text =>
        {
            if (text.Length != 0)
                Set(b with
                {
                    Links = int.Parse(text),
                    FixedLength = null
                });
            else if (b.Links != null)
                Set(b with
                {
                    Links = null
                });
        });
        TextField(T("Или длина", "Or length"), b.FixedLength?.In(Unit.Millimetre).ToString("G12"), text =>
        {
            if (text.Length != 0)
                Set(b with
                {
                    FixedLength = OptionalValue(text)!.Value.SI(Unit.Millimetre),
                    Links = null
                });
            else if (b.FixedLength != null)
                Set(b with
                {
                    FixedLength = null
                });
        }, Mm);
        if (b.Nominal is double length)
            ValueRow("L₀", $"{length * 1000:G12} {Mm}");
        Hint(T("Enter заменяет прежний способ задания длины. Очистите активное поле для сброса.",
            "Enter replaces the previous length definition. Clear the active field to reset."));
        if (VM.Wheels.Any(w => w.Kind == Kind.Idler && w.Pivot == null))
            fields.Children.Add(B(T("Натяжитель", "Tensioner"), OpenGuide));
    }
    partial void Solve();
}
