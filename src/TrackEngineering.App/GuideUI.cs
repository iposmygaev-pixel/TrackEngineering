using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
namespace TrackEngineering;

public partial class Workspace
{
    void OpenGuide()
    {
        View.SetPlane(Plane.Side);
        var idler = VM.Current is { Kind: Kind.Idler, Pivot: null } selected ? selected :
            VM.Wheels.First(w => w.Kind == Kind.Idler && w.Pivot == null);
        Navigate(Section.Guide, idler.Id, VM.Right);
    }

    void GuideFields(Wheel w)
    {
        if (!w.HasGuide)
        {
            GroupTitle(T("Тип механизма", "Mechanism"));
            Hint(T("Допущение — ход ±50 мм вдоль X от текущего центра.",
                "Assumption: ±50 mm along X from the current centre."));
            fields.Children.Add(B(T("Добавить направляющую", "Add guide"), () => VM.Change(w with { Guide = new(-.05, .05, 0) })));
            Hint(T("Допущение — ось на 150 мм выше центра, углы от −120° до −60°.",
                "Assumption: pivot 150 mm above centre, range −120° to −60°."));
            fields.Children.Add(B(T("Добавить дуговой натяжитель", "Add rotary tensioner"), () =>
                VM.Change(w with
                {
                    Rotary = new(.15, -2 * Math.PI / 3, -Math.PI / 3, -Math.PI / 2)
                })));
            return;
        }
        if (w.Rotary is { } arc)
        {
            void Configure(RotaryGuide next) => VM.Change(w with
            {
                Rotary = next
            });
            GroupTitle(T("Дуговой натяжитель", "Rotary tensioner"));
            Field(T("Радиус", "Radius"), arc.Radius, v => Configure(arc with { Radius = v }));
            Field(T("Установка θ", "Setup θ"), arc.Angle, v => Configure(arc with { Angle = v }), Unit.Degree);
            Field(T("Мин. угол", "Lower limit"), arc.Min, v => Configure(arc with { Min = v }), Unit.Degree);
            Field(T("Макс. угол", "Upper limit"), arc.Max, v => Configure(arc with { Max = v }), Unit.Degree);
            var axis = arc.Axis(w);
            var datum = VM.Data.Datum;
            ValueRow(T("Ось X / Y", "Pivot X / Y"), $"{(axis.X - datum.X) * 1000:F2} / {(axis.Y - datum.Y) * 1000:F2} {Mm}");
        }
        else if (w.Guide is { } g)
        {
            GroupTitle(T("Линейная направляющая", "Linear guide"));
            void Set(LinearGuide next) => VM.Change(w with
            {
                Guide = next
            });
            Field(T("Направление", "Direction"), g.Direction, a => Set(g with { Direction = a }), Unit.Degree);
            Field(T("Мин. ход", "Lower limit"), g.Min, a => Set(g with { Min = a }));
            Field(T("Макс. ход", "Upper limit"), g.Max, a => Set(g with { Max = a }));
        }
        var belt = VM.Data.Belt;
        var active = VM.Wheels.Where(x => TrackContact.InWidth(x, belt)).ToArray();
        if (!TrackContact.InWidth(w, belt))
            Hint(T("Колесо вне ширины ленты.", "Wheel outside belt width."));
        else if (active.Length < 2)
            Hint(T("Добавьте второе колесо.", "Add another wheel."));
        else
        {
            var travel = new IdlerTravel(active, w.Id, belt.Cord);
            if (travel.Blocked)
                Hint(T("Координата вдоль хода закреплена.", "A coordinate along the guide is locked."));
            else
                TravelFields(w, travel, belt);
        }
        fields.Children.Add(B(T("Снять направляющую", "Remove guide"), () => VM.Change(w with { Guide = null, Rotary = null })));
    }

    void TravelFields(Wheel w, IdlerTravel travel, Belt belt)
    {
        var arc = w.Rotary;
        var suffix = arc == null ? Mm : "°";
        var symbol = arc == null ? "s" : "θ";
        double Display(double s) => arc == null ? s * 1000 : (s / arc.Radius).In(Unit.Degree);
        double Position(double shown)
        {
            if (shown == Display(travel.Position))
                return travel.Position;
            var s = arc == null ? shown / 1000 : shown.SI(Unit.Degree) * arc.Radius;
            return Math.Clamp(s, travel.Min, travel.Max);
        }
        GroupTitle(T($"Положение {symbol} · предпросмотр", $"Position {symbol} · preview"));
        var editor = new RangeInput("Travel", T("Положение", "Position"), Display(travel.Min), Display(travel.Max),
            Display(travel.Position), suffix: suffix)
        {
            Margin = new(10, 0)
        };
        fields.Children.Add(editor);
        var value = Caption("", Blue, 12, true);
        value.Margin = new(10, 6);
        fields.Children.Add(value);
        var apply = B(T("Применить ход", "Apply position"), () =>
        {
            if (editor.Number is double shown)
                VM.Change(travel.At(Position(shown)));
        });
        apply.Background = SelectColor;
        apply.Foreground = Blue;
        apply.Margin = new(8, 2);
        fields.Children.Add(Bar(apply, B(T("Сброс", "Reset"), () => editor.SetNumber(Display(travel.Position)))));
        void Preview()
        {
            if (editor.Number is not double shown)
            {
                value.Text = T("Ход вне пределов", "Outside travel limits");
                apply.IsEnabled = false;
                View.PreviewWheel(null);
                return;
            }
            double s = Position(shown);
            var candidate = travel.At(s);
            var length = travel.Length(s);
            var otherSide = VM.Right ? VM.Data.Wheels : VM.Data.RightWheels ?? VM.Data.Wheels;
            var across = otherSide.Any(b => travel.Along(s, b, Clearance.Z(candidate, belt.Gauge, VM.Right),
                Clearance.Z(b, belt.Gauge, !VM.Right)).State == ContactState.Interference);
            var overlap = across || VM.Wheels.Any(b => b.Id != w.Id && travel.Along(s, b, w.OffsetZ, b.OffsetZ).State == ContactState.Interference);
            value.Foreground = overlap ? SymbolColor("delete") : Blue;
            value.Text = overlap ? T("Пересечение на пути колеса", "Interference during travel") :
                $"L  {length * 1000:F3} {Mm}" + (belt.Nominal is double target ? $"   ΔL  {(length - target) * 1000:+0.0000;-0.0000;0} {Mm}" : "");
            apply.IsEnabled = !overlap && s != travel.Position;
            View.PreviewWheel(s == travel.Position ? null : candidate);
        }
        editor.Changed += Preview;
        Preview();
        GroupTitle(T("Подбор по длине корда", "Fit to cord length"));
        if (belt.Nominal is double target)
        {
            var result = travel.Solve(target);
            ValueRow("L₀", $"{target * 1000:G10} {Mm}");
            if (result.State != FitState.NotConverged)
                ValueRow(T("Диапазон L", "L range"), $"{result.MinLength * 1000:F2} … {result.MaxLength * 1000:F2} {Mm}");
            if (result.State != FitState.Solved)
                Hint(result.State switch
                {
                    FitState.Unreachable => T("Недостаточно хода для заданной длины.", "Length is outside the travel range."),
                    FitState.NonUnique => T("Длина постоянна в пределах допуска. Единственного положения нет.", "Length is constant within tolerance. No unique position."),
                    FitState.NoWrap => T("Нет рабочего охвата. Подбор невозможен.", "No effective wrap. Cannot fit."),
                    _ => T("Расчёт не сошёлся.", "Solver did not converge.")
                });
            foreach (var solution in result.Solutions)
            {
                var choose = B(T("Показать ", "Preview ") + $"{symbol} = {Display(solution.Position):F4} {suffix}", () => editor.SetNumber(Display(solution.Position)));
                choose.Margin = new(10, 3);
                fields.Children.Add(choose);
                Hint($"ΔL = {solution.Residual * 1000:E2} {Mm}   •   " + T("делений", "bisections") + $" {solution.Iterations}");
            }
            if (arc != null)
                Hint(T("Установка меняет ось при заданном центре колеса. При подборе ось неподвижна.", "Setup moves the pivot around the wheel. Travel keeps the pivot fixed."));
            Hint(T("Нерастяжимый корд. Силы натяжения не определяются.", "Inextensible cord. Tension forces excluded."));
        }
        else
            Hint(T("Задайте число шагов или полную длину ленты.", "Set pitch count or belt length."));
        fields.Children.Add(B(T("Параметры ленты", "Belt parameters"), () => Navigate(Section.Belt)));
    }
}

public partial class Viewport
{
    internal bool ShowGuide
    {
        get; set;
    }
    void DrawGuide(DrawingContext c)
    {
        if (Highlight != null || !ShowGuide || vm.Current is not { HasGuide: true } wheel)
            return;
        if (drag?.Id == wheel.Id && preview != null)
            wheel = preview;
        var pen = new Pen(ColorOf(Dark ? "#FFB565" : "#B8520B"), 2);
        var origin = Screen(wheel.X, wheel.Y);
        c.DrawEllipse(null, new Pen(pen.Brush, 1, DashStyle.Dash), origin, wheel.Radius * scale, wheel.Radius * scale);
        if (wheel.Rotary is { } arc)
        {
            var a = arc.Axis(wheel);
            var pivot = Screen(a.X, a.Y);
            Point AtAngle(double angle) => Screen(a.X + arc.Radius * Math.Cos(angle), a.Y + arc.Radius * Math.Sin(angle));
            var curve = new StreamGeometry();
            using (var ctx = curve.Open())
            {
                var radius = new Size(arc.Radius * scale, arc.Radius * scale);
                ctx.BeginFigure(AtAngle(arc.Min), false);
                ctx.ArcTo(AtAngle((arc.Min + arc.Max) / 2), radius, 0, false, SweepDirection.CounterClockwise);
                ctx.ArcTo(AtAngle(arc.Max), radius, 0, false, SweepDirection.CounterClockwise);
                ctx.EndFigure(false);
            }
            c.DrawGeometry(null, pen, curve);
            c.DrawLine(pen, pivot, AtAngle(preview?.Rotary?.Angle ?? arc.Angle));
            c.DrawEllipse(null, pen, pivot, 6, 6);
            foreach (var t in new[] { arc.Min, arc.Max })
                c.DrawEllipse(pen.Brush, null, AtAngle(t), 4, 4);
            return;
        }
        var g = wheel.Guide!;
        var axis = new Vector(Math.Cos(g.Direction), -Math.Sin(g.Direction));
        var normal = new Vector(-axis.Y, axis.X);
        Point At(double s) => origin + axis * ((s - g.Position) * scale);
        c.DrawLine(pen, At(g.Min), At(g.Max));
        foreach (var s in new[] { g.Min, g.Max })
            c.DrawLine(pen, At(s) - normal * 7, At(s) + normal * 7);
    }
}
