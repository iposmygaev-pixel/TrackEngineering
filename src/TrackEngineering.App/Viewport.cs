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
    bool panning, additive;
    Rect? marquee;
    IPointer? captured;
    Wheel[]? group;
    Plane plane;
    public void Cancel()
    {
        captured?.Capture(null);
        vertex = null;
        cursor = null;
        group = null;
        marquee = null;
        drag = preview = null;
        InvalidateVisual();
    }
    public void SetPlane(Plane next)
    {
        if (plane == next)
            return;
        Cancel();
        vm.CancelTool();
        plane = next;
        Fit();
        vm.Refresh();
    }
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
        var ws = vm.Wheels;
        var x0 = ws.Select(w => w.X - w.Radius).Append(b.X).Concat(vm.Data.Masses.Select(m => m.X)).Min();
        var x1 = ws.Select(w => w.X + w.Radius).Append(b.X + b.Length).Concat(vm.Data.Masses.Select(m => m.X)).Max();
        var y0 = ws.Select(w => w.Y - w.Radius).Append(0).Concat(vm.Data.Masses.Select(m => m.Y)).Min();
        var y1 = ws.Select(w => w.Y + w.Radius).Append(b.Height + b.Clearance).Concat(vm.Data.Masses.Select(m => m.Y)).Max();
        if (plane != Plane.Side)
        {
            var extents = Projection.Bounds(vm.Data, plane);
            (x0, x1, y0, y1) = extents;
        }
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
        if (plane == Plane.Side)
            a = new Point(a.X - vm.Data.Datum.X, a.Y - vm.Data.Datum.Y);
        var axes = plane switch
        {
            Plane.Side => "XY",
            Plane.Front => "ZY",
            _ => "XZ"
        };
        status($"{axes[0]}   {a.X * 1000:F1}     {axes[1]}   {a.Y * 1000:F1}    mm      |      {scale:F0} px/m");
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        Focus();
        var a = e.GetCurrentPoint(this);
        start = a.Position;
        if (a.Properties.IsMiddleButtonPressed || a.Properties.IsLeftButtonPressed && e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            panning = true;
            pan = origin;
            Capture(e);
            return;
        }
        if (!a.Properties.IsLeftButtonPressed)
        {
            if (vm.Tool != DraftTool.None || vm.Adding != null || vm.PlacingPivot)
            {
                vm.CancelTool();
                vm.Refresh();
            }
            else
                OpenActions();
            return;
        }
        if (plane != Plane.Side)
            return;
        try
        {
            if (vm.Tool == DraftTool.EditOutline && vm.Data.Outline is { } outline)
            {
                vertex = Array.FindIndex(outline, v => ((Vector)(Pixel(v.Point) - start)).Length < 10);
                if (vertex >= 0)
                {
                    cursor = start;
                    Capture(e);
                }
                else
                    vertex = null;
                return;
            }
            if (vm.Tool != DraftTool.None)
            {
                vm.Pick(PickPoint(start));
                return;
            }
            if (vm.Adding is { } kind)
            {
                var point = Snap(World(start));
                vm.Add(kind, point.X, point.Y);
                return;
            }
            if (vm.PlacingPivot && vm.Current is { } target)
            {
                var point = Snap(World(start));
                vm.Change(target with
                {
                    Pivot = new(point.X, point.Y)
                });
                return;
            }
            additive = (e.KeyModifiers & (KeyModifiers.Meta | KeyModifiers.Control)) != 0;
            var hit = vm.Wheels.Where(w => Distance(w) <= scale * w.Radius + 4).MinBy(Distance);
            double Distance(Wheel w) => ((Vector)(Screen(w.X, w.Y) - start)).Length;
            if (hit == null)
                marquee = new Rect(start, start);
            else
            {
                if (additive)
                {
                    vm.Select([hit.Id], true);
                    return;
                }
                if (!vm.Selected.Contains(hit.Id))
                    vm.Select([hit.Id]);
                drag = hit;
            }
            Capture(e);
        }
        catch (Exception ex) { status(ex.Message); }
    }
    void Capture(PointerPressedEventArgs e)
    {
        captured = e.Pointer;
        captured.Capture(this);
    }
    Point Snap(Point p, bool moving = false)
    {
        if (vm.ObjectSnap)
        {
            var points = OutlineGeometry.Points(vm.Data).Select(q => new Point(q.X, q.Y)).ToList();
            foreach (var w in vm.Wheels)
            {
                if (moving && vm.Selected.Contains(w.Id))
                    continue;
                points.Add(new(w.X, w.Y));
                if (w.Pivot is { } pivot)
                    points.Add(new(pivot.X, pivot.Y));
            }
            var nearest = points.MinBy(q => ((Vector)(q - p)).Length);
            if (((Vector)(nearest - p)).Length * scale <= 8)
                return nearest;
        }
        var zero = vm.Data.Datum;
        return vm.Snap ? new(zero.X + Math.Round((p.X - zero.X) * 100) / 100, zero.Y + Math.Round((p.Y - zero.Y) * 100) / 100) : p;
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var p = e.GetPosition(this);
        Info(p);
        if (panning)
            origin = pan + (p - start);
        else if (vertex.HasValue || vm.Tool != DraftTool.None)
            cursor = Pixel(PickPoint(p).Resolve(vm.Data)!.Value);
        else if (marquee != null)
            marquee = new Rect(start, p).Normalize();
        else if (drag is { } w)
        {
            var v = (p - start) / scale;
            var q = Snap(new(w.X + v.X, w.Y - v.Y), true);
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                q = Math.Abs(v.X) > Math.Abs(v.Y) ? new(q.X, w.Y) : new(w.X, q.Y);
            var selected = vm.Wheels.Where(t => vm.Selected.Contains(t.Id)).ToArray();
            var dx = selected.Any(t => t.LockX) ? 0 : q.X - w.X;
            var dy = selected.Any(t => t.LockY) ? 0 : q.Y - w.Y;
            group = selected.Select(t => t.Move(t.X + dx, t.Y + dy)).ToArray();
            preview = group.First(t => t.Id == w.Id);
        }
        else
            return;
        InvalidateVisual();
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (captured != e.Pointer)
            return;
        var index = vertex;
        var point = cursor;
        var changes = group;
        var box = marquee;
        e.Pointer.Capture(null);
        try
        {
            if (index.HasValue && point is { } pixel && pixel != start)
            {
                var world = World(pixel);
                vm.ChangeVertex(index.Value, new(world.X, world.Y));
            }
            else if (changes != null)
                vm.ChangeMany(changes);
            else if (box is { } rect)
                vm.Select(vm.Wheels.Where(w => rect.Contains(Screen(w.X, w.Y))).Select(w => w.Id), additive);
        }
        catch (Exception ex) { status(ex.Message); }
    }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        captured = null;
        panning = false;
        Cancel();
    }
    static SolidColorBrush ColorOf(string hex) => new(Color.Parse(hex));
    public override void Render(DrawingContext c)
    {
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
            var gridZero = plane == Plane.Side ? Pixel(vm.Data.Datum) : origin;
            for (double x = gridZero.X % step; x < Bounds.Width; x += step)
                Line(new(x, 0), new(x, Bounds.Height), grid);
            for (double y = gridZero.Y % step; y < Bounds.Height; y += step)
                Line(new(0, y), new(Bounds.Width, y), grid);
        }
        if (plane != Plane.Side)
        {
            DrawProjection(c, ink, accent);
            return;
        }
        Line(new(0, origin.Y), new(Bounds.Width, origin.Y), ink, 1.5);
        if (BodyVisible)
            DrawBody(c, ink);
        var ws = vm.Wheels.Select(w => group?.FirstOrDefault(t => t.Id == w.Id) ?? (preview?.Id == w.Id ? preview : w)).ToArray();
        foreach (var w in ws)
        {
            var p = Screen(w.X, w.Y);
            var selected = vm.Selected.Contains(w.Id);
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
        if (ShowDimensions && road.Length > 1)
        {
            var a = Screen(road.First().X, 0) + new Vector(0, 30);
            var z = Screen(road.Last().X, 0) + new Vector(0, 30);
            Line(a, z, accent);
            foreach (var p in new[] { a, z })
                Line(p - new Vector(0, 25), p + new Vector(0, 6), accent);
            Text(a + new Vector((z.X - a.X) / 2 - 25, 3), $"{(z.X - a.X) * 1000 / scale:F1} mm", accent);
        }
        if (ShowMasses)
        {
            var m = MassProperties.Centre(vm.Data.Masses);
            foreach (var (i, part) in vm.Data.Masses.Select((item, index) => (index, item)))
            {
                if (part.Kg <= 0)
                    continue;
                var centre = Screen(part.X, part.Y);
                c.DrawEllipse(light, new Pen(ink), centre, 4, 4);
                if (Result == null && (part.X != m.X || part.Y != m.Y))
                    Text(centre + new Vector(8, -20), $"m{i + 1}   {part.Kg:G5} kg", ink);
            }
            var g = Screen(m.X, m.Y);
            var orange = ColorOf("#df7024");
            c.DrawEllipse(light, new Pen(orange, 2), g, 8, 8);
            Line(g - new Vector(13, 0), g + new Vector(13, 0), orange, 2);
            Line(g - new Vector(0, 13), g + new Vector(0, 13), orange, 2);
            Text(g + new Vector(15, -18), $"{vm.Lang.T("ЦМ", "CG")}   {m.Kg:G5} kg", ink);
        }
        Text(new(14, 12), vm.Lang.T("ВИД СБОКУ    /    X–Y", "SIDE VIEW    /    X–Y"), ink);
        Extra(c, ws);
        DrawDimensions(c, accent, light, ws);
        if (marquee is { } rect)
            c.DrawRectangle(ColorOf("#2074b8ff"), new Pen(accent), rect);
    }
    partial void Extra(DrawingContext c, Wheel[] wheels);
}
