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
        GroupTitle(T("Линейная направляющая", "Linear guide"));
        void Set(LinearGuide? next) => VM.Change(w with
        {
            Guide = next
        });
        if (w.Guide is not { } g)
        {
            Hint(T("Текущий центр задаёт ноль хода. Начальное допущение — ход ±50 мм вдоль X.",
                "Current centre defines zero. Initial assumption is ±50 mm along X."));
            fields.Children.Add(B(T("Добавить направляющую", "Add guide"), () => Set(new(-.05, .05, 0))));
            return;
        }
        Field(T("Направление", "Direction"), g.Direction, a => Set(g with { Direction = a }), Unit.Degree);
        Field(T("Мин. ход", "Lower limit"), g.Min, a => Set(g with { Min = a }));
        Field(T("Макс. ход", "Upper limit"), g.Max, a => Set(g with { Max = a }));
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
                TravelFields(w, g, travel, belt);
        }
        fields.Children.Add(B(T("Снять направляющую", "Remove guide"), () => Set(null)));
    }

    void TravelFields(Wheel w, LinearGuide g, IdlerTravel travel, Belt belt)
    {
        GroupTitle(T("Положение s · предпросмотр", "Position s · preview"));
        var editor = new RangeInput("Travel", T("Положение", "Position"), g.Min * 1000, g.Max * 1000,
            g.Position * 1000, suffix: Mm)
        {
            Margin = new(10, 0)
        };
        fields.Children.Add(editor);
        var value = Caption("", Blue, 12, true);
        value.Margin = new(10, 6);
        fields.Children.Add(value);
        double Position(double mm) => Math.Clamp(mm / 1000, g.Min, g.Max);
        var apply = B(T("Применить ход", "Apply position"), () =>
        {
            if (editor.Number is double mm)
                VM.Change(travel.At(Position(mm)));
        });
        apply.Background = SelectColor;
        apply.Foreground = Blue;
        apply.Margin = new(8, 2);
        fields.Children.Add(Bar(apply, B(T("Сброс", "Reset"), () => editor.SetNumber(g.Position * 1000))));
        void Preview()
        {
            if (editor.Number is not double mm)
            {
                value.Text = T("Ход вне пределов", "Outside travel limits");
                apply.IsEnabled = false;
                View.PreviewWheel(null);
                return;
            }
            double s = Position(mm);
            var candidate = travel.At(s);
            var length = travel.Length(s);
            var otherSide = VM.Right ? VM.Data.Wheels : VM.Data.RightWheels ?? VM.Data.Wheels;
            var across = otherSide.Any(b => travel.Along(s, b, Clearance.Z(candidate, belt.Gauge, VM.Right),
                Clearance.Z(b, belt.Gauge, !VM.Right)).State == ContactState.Interference);
            var overlap = across || VM.Wheels.Any(b => b.Id != w.Id && travel.Along(s, b, w.OffsetZ, b.OffsetZ).State == ContactState.Interference);
            value.Foreground = overlap ? SymbolColor("delete") : Blue;
            value.Text = overlap ? T("Пересечение на пути колеса", "Interference during travel") :
                $"L  {length * 1000:F3} {Mm}" + (belt.Nominal is double target ? $"   ΔL  {(length - target) * 1000:+0.0000;-0.0000;0} {Mm}" : "");
            apply.IsEnabled = !overlap && s != g.Position;
            View.PreviewWheel(s == g.Position ? null : candidate);
        }
        editor.Changed += Preview;
        Preview();
        GroupTitle(T("Подбор по длине корда", "Fit to cord length"));
        if (belt.Nominal is double target)
        {
            var result = travel.Solve(target);
            ValueRow("L₀", $"{target * 1000:G10} {Mm}");
            ValueRow(T("Диапазон L", "L range"), $"{result.MinLength * 1000:F2} … {result.MaxLength * 1000:F2} {Mm}");
            if (result.State != FitState.Solved)
                Hint(result.State switch
                {
                    FitState.Unreachable => T("Недостаточно хода для заданной длины.", "Length is outside the travel range."),
                    FitState.NoWrap => T("Нет рабочего охвата. Подбор невозможен.", "No effective wrap. Cannot fit."),
                    _ => T("Расчёт не сошёлся.", "Solver did not converge.")
                });
            foreach (var solution in result.Solutions)
            {
                var choose = B(T("Показать s", "Preview s") + $" = {solution.Position * 1000:F4} {Mm}", () => editor.SetNumber(solution.Position * 1000));
                choose.Margin = new(10, 3);
                fields.Children.Add(choose);
                Hint($"ΔL = {solution.Residual * 1000:E2} {Mm}   •   " + T("делений", "bisections") + $" {solution.Iterations}");
            }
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
        if (Highlight != null || !ShowGuide || vm.Current is not { Guide: { } g } wheel)
            return;
        var axis = new Vector(Math.Cos(g.Direction), -Math.Sin(g.Direction));
        var normal = new Vector(-axis.Y, axis.X);
        var origin = Screen(wheel.X, wheel.Y);
        var pen = new Pen(ColorOf(Dark ? "#FFB565" : "#B8520B"), 2);
        Point At(double s) => origin + axis * ((s - g.Position) * scale);
        c.DrawLine(pen, At(g.Min), At(g.Max));
        foreach (var s in new[] { g.Min, g.Max })
            c.DrawLine(pen, At(s) - normal * 7, At(s) + normal * 7);
        c.DrawEllipse(null, new Pen(pen.Brush, 1, DashStyle.Dash), origin, wheel.Radius * scale, wheel.Radius * scale);
    }
}
