using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using System.Globalization;
namespace TrackEngineering;

public partial class Workspace
{
    bool design, check, trace;
    double angle, acceleration;
    TextBlock angleLabel = Label("0°");
    partial void SolverTabs(Action<string, Control> tab)
    {
        angleLabel = Label($"{angle:F1}°");
        var slider = new Slider { Minimum = -55, Maximum = 55, Width = 215, Value = angle, TickFrequency = .5, IsSnapToTickEnabled = true };
        void Run()
        {
            check = true;
            design = false;
            angle = slider.Value;
            angleLabel.Text = $"{angle:F1}°";
            Refresh();
        }
        slider.ValueChanged += (_, _) => Run();
        var accel = new NumericUpDown { Minimum = -10, Maximum = 10, Increment = .1m, Value = (decimal)acceleration, Width = 105, FormatString = "F1" };
        accel.ValueChanged += (_, _) => { acceleration = (double)(accel.Value ?? 0); Run(); };
        tab(T("Проектирование", "Design"), Bar(B(T("Минимальная база", "Minimum base"), () => { design = true; check = false; Refresh(); })));
        tab(T("Поверка", "Check"), Bar(B(T("Рассчитать", "Calculate"), Run), slider, angleLabel, Label("a, m/s²"), accel,
            B(T("Показать расчёт", "Trace"), () => { trace = !trace; Run(); }), B(T("Скрыть силы", "Hide forces"), () => { check = false; Refresh(); })));
    }
    partial void Solve()
    {
        View.Result = null;
        try
        {
            var d = VM.Data;
            if (design)
            {
                var r = d.Requirements;
                var z = Study.Design(MassProperties.Centre(d.Masses), new(r.Safety, r.Up, r.Down));
                output.Children.Add(Label(T("Жёсткая схема • от ЦМ до границ опоры", "Rigid body • CG to support limits") + $"     K = {r.Safety:G4}    +{r.Up.In(Unit.Degree):F1}° / −{r.Down.In(Unit.Degree):F1}°"));
                output.Children.Add(Label($"Xmin ←   {z.FrontDistance * 1000:F1} mm    |    {z.RearDistance * 1000:F1} mm   → Xmax       Lmin = {z.MinimumBase * 1000:F1} mm"));
            }
            if (!check)
                return;
            if (d.RightWheels != null)
            {
                output.Children.Add(Label(T("Линейная поверка доступна только для симметричных бортов", "Linear check requires symmetric sides")));
                return;
            }
            if (d.Wheels.Any(w => w.Spring != null))
                output.Children.Add(Label(T("Поверка использует заданные k, без влияния пружин", "Check uses specified k only, coils excluded")));
            var result = Study.Check(d, new(angle.SI(Unit.Degree), acceleration));
            View.Result = result;
            var s = result.State;
            var beta = s.Beta?.ToString("F3") ?? T("Опора разгружена", "Unloaded support");
            output.Children.Add(Label(T("Линейная схема • борт", "Linear • per side") + $"    α = {angle:F1}°    Q = {result.Load:F2} N    q = {result.EffectiveX * 1000:F2} mm     β = {beta}"));
            output.Children.Add(Label(string.Join("          ", s.Forces.Select((f, i) => $"P{i + 1}   {f:F2} N"))));
            output.Children.Add(Label(T("Опрокидывание вперёд / назад", "Forward / rear tipping") + $"   {result.FrontAngle.In(Unit.Degree):F2}° / {result.RearAngle.In(Unit.Degree):F2}°     ΔF = {s.ForceResidual:E2} N     ΔM = {s.MomentResidual:E2} N·m     n = {s.Iterations}"));
            if (trace)
                foreach (var step in s.Trace)
                    output.Children.Add(Label($"{step.Formula}      {step.Inputs}      →   {step.Result:G9} {step.Unit}     {step.Source}"));
        }
        catch (Exception e) { output.Children.Add(Label(T("Расчёт не выполнен • ", "No result • ") + e.Message)); }
    }
}
public partial class Viewport
{
    public CheckResult? Result;
    partial void Forces(DrawingContext c)
    {
        if (Result is not { } r || preview != null)
            return;
        var high = r.State.Forces.Max();
        foreach (var (i, w) in r.Wheels.Select((item, index) => (index, item)))
        {
            var f = r.State.Forces[i];
            var p = Screen(w.X, w.Y);
            var q = p - new Vector(0, 115 * f / high);
            var brush = ColorOf(f > 0 ? (Dark ? "#40d4ae" : "#007653") : "#df7024");
            if (f > 0)
            {
                var pen = new Pen(brush, 2.5);
                c.DrawLine(pen, p, q);
                foreach (var dx in new[] { -4, 4 })
                    c.DrawLine(pen, q, q + new Vector(dx, 7));
            }
            c.DrawText(new FormattedText($"{f:F0} N", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 13, brush), q - new Vector(18, 20));
        }
    }
}
