using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using System.Globalization;
namespace TrackEngineering;

public partial class Workspace
{
    bool design, check, trace;
    void StartCheck()
    {
        CancelCommand();
        ribbon.SelectedIndex = 4;
        check = true;
        design = false;
        ShowOutput(Report.Study);
    }
    double? slopeDegrees = 0;
    double acceleration;
    partial void SolverTabs(Action<string, Control> tab)
    {
        var slope = new AngleInput("Slope", T("Уклон", "Slope"), -55, 55, slopeDegrees, .5) { Width = 270 };
        void Run()
        {
            check = true;
            design = false;
            slopeDegrees = slope.Degrees;
            ShowOutput(Report.Study);
        }
        slope.Changed += Run;
        var accel = new NumericUpDown { Minimum = -10, Maximum = 10, Increment = .1m, Value = (decimal)acceleration, Width = 128, Height = 34, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center, FormatString = "F1" };
        accel.ValueChanged += (_, _) => { acceleration = (double)(accel.Value ?? 0); Run(); };
        tab(T("Проектирование", "Design"), Bar(Tool("distance", T("Минимальная база", "Minimum base"), () => { design = true; check = false; ShowOutput(Report.Study); }), Tool("list", T("Техническое задание", "Design specification"), ShowBrief)));
        tab(T("Поверка", "Check"), Bar(Tool("calc", T("Рассчитать", "Calculate"), Run), Divide(), Label(T("Уклон", "Slope")), slope, Label(T("Ускорение, м/с²", "Acceleration, m/s²")), accel, Divide(),
            Tool("list", T("Показать расчёт", "Trace"), () => { trace = !trace; Run(); }, active: () => trace && check), Tool("eye", T("Скрыть силы", "Hide forces"), () => { check = false; ShowOutput(Report.Overview); }, enabled: () => check)));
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
                studyRows.Children.Add(Label(T("Жёсткая схема • от ЦМ до границ опоры", "Rigid body • CG to support limits") + $"     K = {r.Safety:G4}    +{r.Up.In(Unit.Degree):F1}° / −{r.Down.In(Unit.Degree):F1}°"));
                studyRows.Children.Add(Label($"Xmin ←   {z.FrontDistance * 1000:F1} mm    |    {z.RearDistance * 1000:F1} mm   → Xmax       Lmin = {z.MinimumBase * 1000:F1} mm"));
            }
            if (!check)
                return;
            if (slopeDegrees is not double angle)
            {
                studyRows.Children.Add(Label(T("Введите уклон от −55° до +55°", "Enter a slope from −55° to +55°")));
                return;
            }
            if (d.RightWheels != null)
            {
                studyRows.Children.Add(Label(T("Линейная поверка доступна только для симметричных бортов", "Linear check requires symmetric sides")));
                return;
            }
            if (d.Wheels.Any(w => w.Spring != null))
                studyRows.Children.Add(Label(T("Поверка использует заданные k, без влияния пружин", "Check uses specified k only, coils excluded")));
            var result = Study.Check(d, new(angle.SI(Unit.Degree), acceleration));
            View.Result = result;
            var s = result.State;
            var beta = s.Beta?.ToString("F3") ?? T("Опора разгружена", "Unloaded support");
            studyRows.Children.Add(Label(T("Линейная схема • борт", "Linear • per side") + $"    α = {angle:G15}°    Q = {result.Load:F2} N    q = {result.EffectiveX * 1000:F2} mm     β = {beta}"));
            studyRows.Children.Add(Label(string.Join("          ", s.Forces.Select((f, i) => $"P{i + 1}   {f:F2} N"))));
            studyRows.Children.Add(Label(T("Опрокидывание вперёд / назад", "Forward / rear tipping") + $"   {result.FrontAngle.In(Unit.Degree):F2}° / {result.RearAngle.In(Unit.Degree):F2}°     ΔF = {s.ForceResidual:E2} N     ΔM = {s.MomentResidual:E2} N·m     n = {s.Iterations}"));
            if (trace)
                foreach (var step in s.Trace)
                    studyRows.Children.Add(Label($"{step.Formula}      {step.Inputs}      →   {step.Result:G9} {step.Unit}     {step.Source}"));
        }
        catch (Exception e) { studyRows.Children.Add(Label(T("Расчёт не выполнен • ", "No result • ") + e.Message)); }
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
            var label = new FormattedText($"{f:F0} N", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 13, brush);
            var position = q - new Vector(label.Width / 2, label.Height + 4);
            c.FillRectangle(ColorOf(Dark ? "#202a34" : "#fbfcfe"), new Rect(position.X - 3, position.Y - 1, label.Width + 6, label.Height + 2));
            c.DrawText(label, position);
        }
    }
}
