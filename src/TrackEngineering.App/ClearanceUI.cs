using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace TrackEngineering;

public partial class Workspace
{
    string PairName(ClearancePair p) => $"{p.First + 1:00} / " +
        (p.Across ? VM.Right ? T("Л", "L") : T("П", "R") : "") + $"{p.Second + 1:00}";

    string Contact(Separation s) => s.State switch
    {
        ContactState.Touching => T("Касание", "Touching"),
        ContactState.Interference => T("Пересечение", "Interference"),
        _ when s.Radial < 0 => T("Разнесены по Z", "Axial separation"),
        _ => T("Зазор", "Clearance")
    };

    void ShowClearances(ClearancePair[] pairs)
    {
        if (pairs.Length == 0)
        {
            output.Children.Add(Label(T("Нет пар для проверки. Добавьте колёса.", "No pairs to check. Add wheels.")));
            return;
        }
        var sorted = pairs.OrderBy(x => x.Minimum.Gap).ToArray();
        const int pageSize = 50;
        int offset = 0;
        var list = new StackPanel();
        var summary = Caption("", Muted, 12);
        Button previous = null!, next = null!;
        previous = B("‹", () => { offset -= pageSize; Page(); });
        next = B("›", () => { offset += pageSize; Page(); });
        var bar = Bar(previous, next, summary);
        bar.Spacing = 6;
        bar.Margin = new(8, 0);
        output.Children.Add(bar);
        output.Children.Add(list);
        Grid Line(bool header, params string[] labels)
        {
            var row = new Grid { ColumnDefinitions = new("89,124,111,113,102,92,92,172"), Background = header ? Band : Surface };
            for (int i = 0; i < labels.Length; i++)
            {
                var cell = Caption(labels[i], header ? Muted : Ink, 12, header || i == 2);
                cell.Margin = new(9, 5);
                Put(row, cell, i, 0);
            }
            return row;
        }
        static string Angle(Pose p) => p.Angle is double v ? $"{v.In(Unit.Degree):F3}°" : "—";
        void Page()
        {
            list.Children.Clear();
            previous.IsEnabled = offset > 0;
            next.IsEnabled = offset + pageSize < sorted.Length;
            summary.Text = $"{offset + 1}–{Math.Min(offset + pageSize, sorted.Length)} / {sorted.Length}    " +
                T("Колёса, полный ход балансиров. Нажмите строку для показа положения минимума.",
                  "Wheels over full arm travel. Click a row to show the minimum clearance pose.");
            list.Children.Add(Line(true, T("Пара", "Pair"), T("Сейчас, мм", "Current, mm"), T("Мин., мм", "Min., mm"),
                T("XY мин., мм", "XY min., mm"), T("По Z, мм", "Axial, mm"), "θ₁", "θ₂", T("За ход", "Over travel")));
            Button? selected = null;
            foreach (var pair in sorted.Skip(offset).Take(pageSize))
            {
                var gap = pair.Minimum;
                var row = Line(false, PairName(pair), $"{pair.Current.Gap * 1000:F3}", $"{gap.Gap * 1000:F3}",
                    $"{gap.Radial * 1000:F3}", $"{gap.Axial * 1000:F3}", Angle(pair.FirstPose), Angle(pair.SecondPose), Contact(gap));
                if (gap.State != ContactState.Clear)
                    ((TextBlock)row.Children[^1]).Foreground = gap.State == ContactState.Touching ? Copper : SymbolColor("delete");
                var button = new Button { Content = row, Padding = new(0), BorderThickness = new(0), Background = Surface, CornerRadius = new(0) };
                button.Click += (_, _) =>
                {
                    if (View.CurrentPlane != Plane.Side)
                    {
                        View.SetPlane(Plane.Side);
                    }
                    if (selected != null)
                        ((Grid)selected.Content!).Background = Surface;
                    bool hide = selected == button;
                    selected = hide ? null : button;
                    row.Background = hide ? Surface : SelectColor;
                    View.Highlight = hide ? null : pair;
                    View.InvalidateVisual();
                };
                list.Children.Add(button);
            }
            View.Highlight = null;
            View.InvalidateVisual();
        }
        Page();
    }
}

public partial class Viewport
{
    internal ClearancePair? Highlight
    {
        get; set;
    }
    void DrawClearance(DrawingContext c)
    {
        if (Highlight is not { } pair || preview != null)
            return;
        var color = ColorOf(pair.Minimum.State == ContactState.Interference ? "#DF4444" : Dark ? "#FFC15B" : "#B85A12");
        var opposite = vm.Right ? vm.Data.Wheels : vm.Data.RightWheels ?? vm.Data.Wheels;
        void Ghost(Wheel wheel, Pose pose)
        {
            var centre = Screen(pose.Center.X, pose.Center.Y);
            if (wheel.Pivot is { } axis)
                c.DrawLine(new Pen(color, 2), Screen(axis.X, axis.Y), centre);
            c.DrawEllipse(null, new Pen(color, 2, DashStyle.Dash), centre, wheel.Radius * scale, wheel.Radius * scale);
            c.DrawEllipse(color, null, centre, 4, 4);
        }
        Ghost(vm.Wheels[pair.First], pair.FirstPose);
        Ghost((pair.Across ? opposite : vm.Wheels)[pair.Second], pair.SecondPose);
    }
}
