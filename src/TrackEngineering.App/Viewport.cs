using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using System.Globalization;
namespace TrackEngineering;

public partial class Viewport(Editor vm, Action<string> status) : Control
{
    double scale = 400;
    Point origin;
    Point start, pan;
    bool panning;
    Wheel? drag, preview;
    public void PreviewArm(Wheel? w)
    {
        preview = w;
        InvalidateVisual();
    }
    public bool Dark;
    public Point Screen(double x, double y) => origin + new Vector(scale * x, -scale * y);
    Point World(Point p) => new((p.X - origin.X) / scale, (origin.Y - p.Y) / scale);
    public void Fit()
    {
        var b = vm.Data.Body;
        var ws = vm.Data.Wheels;
        var x0 = ws.Select(w => w.X - w.Radius).Append(b.X).Min();
        var x1 = ws.Select(w => w.X + w.Radius).Append(b.X + b.Length).Max();
        var y0 = ws.Select(w => w.Y - w.Radius).Append(0).Min();
        var y1 = ws.Select(w => w.Y + w.Radius).Append(b.Height + b.Clearance).Max();
        scale = Math.Clamp(Math.Min((Bounds.Width - 90) / (x1 - x0), (Bounds.Height - 120) / (y1 - y0)), 1, 100000);
        origin = new((Bounds.Width - scale * (x0 + x1)) / 2, (Bounds.Height + scale * (y0 + y1)) / 2);
        InvalidateVisual();
    }
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Fit();
    }
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        var p = e.GetPosition(this);
        var k = Math.Clamp(scale * Math.Pow(1.15, e.Delta.Y), 1, 100000) / scale;
        origin = p + (origin - p) * k;
        scale *= k;
        InvalidateVisual();
        Info(p);
        e.Handled = true;
    }
    void Info(Point p)
    {
        var a = World(p);
        status($"X   {a.X * 1000:F1}     Y   {a.Y * 1000:F1}    mm      |      {scale:F0} px/m");
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var a = e.GetCurrentPoint(this);
        start = a.Position;
        if (a.Properties.IsMiddleButtonPressed)
        {
            panning = true;
            pan = origin;
            e.Pointer.Capture(this);
            return;
        }
        if (!a.Properties.IsLeftButtonPressed)
        {
            vm.Adding = null;
            vm.Refresh();
            return;
        }
        if (vm.Adding is { } kind)
        {
            var q = Snap(World(start));
            vm.Add(kind, q.X, q.Y);
            return;
        }
        drag = vm.Data.Wheels.Where(w => ((Vector)(Screen(w.X, w.Y) - start)).Length <= scale * w.Radius + 4).MinBy(w => ((Vector)(Screen(w.X, w.Y) - start)).Length);
        vm.Selection = drag?.Id;
        vm.Refresh();
        if (drag != null)
            e.Pointer.Capture(this);
    }
    Point Snap(Point p) => vm.Snap ? new(Math.Round(p.X * 100) / 100, Math.Round(p.Y * 100) / 100) : p;
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var p = e.GetPosition(this);
        Info(p);
        if (panning)
            origin = pan + (p - start);
        else if (drag is { } w)
        {
            var v = (p - start) / scale;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                v = Math.Abs(v.X) > Math.Abs(v.Y) ? new(v.X, 0) : new(0, v.Y);
            var q = Snap(new(w.X + v.X, w.Y - v.Y));
            preview = w.Move(q.X, q.Y);
        }
        else
            return;
        InvalidateVisual();
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        var w = drag == null ? null : preview;
        e.Pointer.Capture(null);
        if (w != null)
            try
            {
                vm.Change(w);
            }
            catch (Exception ex) { status(ex.Message); }
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        drag = preview = null;
        panning = false;
        InvalidateVisual();
    }
    static SolidColorBrush ColorOf(string hex) => new(Color.Parse(hex));
    public override void Render(DrawingContext c)
    {
        var b = vm.Data.Body;
        var ink = ColorOf(Dark ? "#bed3e5" : "#405970");
        var accent = ColorOf(Dark ? "#53bcff" : "#0073c5");
        var light = ColorOf(Dark ? "#202a34" : "#fbfcfe");
        c.FillRectangle(light, new Rect(Bounds.Size));
        void Line(Point p, Point q, IBrush brush, double t = 1) => c.DrawLine(new Pen(brush, t), p, q);
        void Text(Point p, string s, IBrush brush) => c.DrawText(new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 12, brush), p);
        if (vm.Grid)
        {
            double step = scale * .05;
            while (step < 16)
                step *= 2;
            while (step > 65)
                step /= 2;
            var grid = ColorOf(Dark ? "#2c3845" : "#e6ecf2");
            for (double x = origin.X % step; x < Bounds.Width; x += step)
                Line(new(x, 0), new(x, Bounds.Height), grid);
            for (double y = origin.Y % step; y < Bounds.Height; y += step)
                Line(new(0, y), new(Bounds.Width, y), grid);
        }
        Line(new(0, origin.Y), new(Bounds.Width, origin.Y), ink, 1.5);
        var r = new Rect(Screen(b.X, b.Clearance + b.Height), Screen(b.X + b.Length, b.Clearance));
        c.DrawRectangle(ColorOf(Dark ? "#803b5267" : "#99d6e5f1"), new Pen(ink, 1.5), r);
        var ws = vm.Data.Wheels.Select(w => preview?.Id == w.Id ? preview : w).ToArray();
        foreach (var w in ws)
        {
            var p = Screen(w.X, w.Y);
            var selected = vm.Selection == w.Id;
            var pen = new Pen(selected ? accent : ink, selected ? 3 : 1.6);
            c.DrawEllipse(light, pen, p, w.Radius * scale, w.Radius * scale);
            c.DrawEllipse(null, new Pen(ink), p, w.Radius * scale * .78, w.Radius * scale * .78);
            if (w.Pivot is { } pivot)
            {
                var a = Screen(pivot.X, pivot.Y);
                Line(a, p, ink, 7);
                c.DrawEllipse(light, pen, a, 5, 5);
                if (w.Spring is { } coil)
                {
                    var l = Lever.From(w);
                    var foot = Screen(pivot.X + coil.Distance * Math.Cos(l.Angle), pivot.Y + coil.Distance * Math.Sin(l.Angle));
                    var top = Screen(coil.X, coil.Y);
                    var axis = (Vector)(top - foot);
                    var normal = new Vector(-axis.Y, axis.X) / Math.Max(1, axis.Length);
                    var last = foot;
                    for (int j = 1; j <= 14; j++)
                    {
                        var next = foot + axis * (j / 14d) + normal * (j == 14 ? 0 : j % 2 == 0 ? 4 : -4);
                        Line(last, next, accent, 2);
                        last = next;
                    }
                    c.DrawEllipse(accent, null, top, 4, 4);
                }
            }
            c.DrawEllipse(selected ? accent : ink, null, p, 5, 5);
            if (w.Kind == Kind.Road)
                Text(p + new Vector(-10, 10), $"{Array.IndexOf(ws, w) + 1:00}", ink);
        }
        var road = ws.Where(w => w.Kind == Kind.Road).OrderBy(w => w.X).ToArray();
        if (road.Length > 1)
        {
            var a = Screen(road.First().X, 0) + new Vector(0, 30);
            var z = Screen(road.Last().X, 0) + new Vector(0, 30);
            Line(a, z, accent);
            foreach (var p in new[] { a, z })
                Line(p - new Vector(0, 25), p + new Vector(0, 6), accent);
            Text(a + new Vector((z.X - a.X) / 2 - 25, 3), $"{(z.X - a.X) * 1000 / scale:F1} mm", accent);
        }
        var m = MassProperties.Centre(vm.Data.Masses);
        var g = Screen(m.X, m.Y);
        var orange = ColorOf("#df7024");
        c.DrawEllipse(light, new Pen(orange, 2), g, 8, 8);
        Line(g - new Vector(13, 0), g + new Vector(13, 0), orange, 2);
        Line(g - new Vector(0, 13), g + new Vector(0, 13), orange, 2);
        Text(g + new Vector(15, -18), $"{vm.Lang.T("ЦМ", "CG")}   {m.Kg:G5} kg", ink);
        Text(new(14, 12), vm.Lang.T("ВИД СБОКУ    /    X–Y", "SIDE VIEW    /    X–Y"), ink);
        Extra(c, ws);
    }
    partial void Extra(DrawingContext c, Wheel[] wheels);
}
