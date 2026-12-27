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
    public Plane CurrentPlane => plane;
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
    internal ArmMode ArmDrag
    {
        get; set;
    }
    ArmMode dragging;
    Wheel? drag, preview;
    public void PreviewWheel(Wheel? w)
    {
        preview = w;
        InvalidateVisual();
    }
    internal Action<Wheel>? PivotSelected
    {
        get; set;
    }
    internal bool ShowArmPath
    {
        get; set;
    }
    public bool Dark;
    public Point Screen(double x, double y) => origin + new Vector(scale * x, -scale * y);
    Point World(Point p) => new((p.X - origin.X) / scale, (origin.Y - p.Y) / scale);
    public void Fit()
    {
        var b = vm.Data.Body;
        var ws = vm.Wheels;
        var joints = ws.Where(w => w.Pivot != null).Select(w => w.Pivot!).ToArray();
        var x0 = ws.Select(w => w.X - w.Radius).Append(b.X).Concat(joints.Select(p => p.X)).Concat(vm.Data.Masses.Select(m => m.X)).Min();
        var x1 = ws.Select(w => w.X + w.Radius).Append(b.X + b.Length).Concat(joints.Select(p => p.X)).Concat(vm.Data.Masses.Select(m => m.X)).Max();
        var y0 = ws.Select(w => w.Y - w.Radius).Append(0).Concat(joints.Select(p => p.Y)).Concat(vm.Data.Masses.Select(m => m.Y)).Min();
        var y1 = ws.Select(w => w.Y + w.Radius).Append(b.Height + b.Clearance).Concat(joints.Select(p => p.Y)).Concat(vm.Data.Masses.Select(m => m.Y)).Max();
        if (plane != Plane.Side)
        {
            var extents = Projection.Bounds(vm.Data, plane);
            (x0, x1, y0, y1) = extents;
        }
        scale = Math.Clamp(Math.Min((Bounds.Width - 90) / (x1 - x0), (Bounds.Height - 120) / (y1 - y0)), 1, 100000);
        origin = new((Bounds.Width - scale * (x0 + x1)) / 2, (Bounds.Height + scale * (y0 + y1)) / 2);
        Info(new Point(Bounds.Width / 2, Bounds.Height / 2), false);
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
    void Info(Point p, bool pointer = true)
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
        string coord = pointer ? $"{axes[0]}   {a.X * 1000:F1}     {axes[1]}   {a.Y * 1000:F1}    " + vm.Lang.T("мм", "mm") + "     |     " : "";
        status(coord + $"{scale:F0} " + vm.Lang.T("пикс/м", "px/m"));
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
                    Pivot = Lever.Place(target, point.X, point.Y)
                });
                PivotSelected?.Invoke(target);
                return;
            }
            additive = (e.KeyModifiers & (KeyModifiers.Meta | KeyModifiers.Control)) != 0;
            if (!additive && PivotSelected != null)
            {
                var joint = vm.Wheels.FirstOrDefault(w => w.Pivot is { } pivot &&
                    ((Vector)(Screen(pivot.X, pivot.Y) - start)).Length <= Math.Min(10, scale * Lever.From(w).Length * .45));
                if (joint != null)
                {
                    PivotSelected(joint);
                    dragging = ArmMode.Pivot;
                    drag = joint;
                    Capture(e);
                    return;
                }
            }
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
                dragging = ShowArmPath && vm.Selected.Count == 1 && hit.Pivot != null ? ArmDrag : ArmMode.Free;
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
            var pivot = dragging == ArmMode.Pivot ? w.Pivot : null;
            var x = pivot?.X ?? w.X;
            var y = pivot?.Y ?? w.Y;
            var q = Snap(new(x + v.X, y - v.Y), true);
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                q = Math.Abs(v.X) > Math.Abs(v.Y) ? new(q.X, y) : new(x, q.Y);
            if (w.Pivot != null && vm.Selected.Count == 1)
            {
                var next = ((Vector)(p - start)).Length < 2 ? w : ArmMotion.Move(w, dragging, q.X, q.Y);
                group = [next];
                var l = Lever.From(next);
                status($"{l.Length * 1000:F2} " + vm.Lang.T("мм", "mm") +
                    $"    θ {l.Angle.In(Unit.Degree):F2}°    ΔX {(next.X - w.X) * 1000:F2}    ΔY {(next.Y - w.Y) * 1000:F2}");
            }
            else
            {
                var selected = vm.Wheels.Where(t => vm.Selected.Contains(t.Id)).ToArray();
                var dx = selected.Any(t => t.LockX) ? 0 : q.X - w.X;
                var dy = selected.Any(t => t.LockY) ? 0 : q.Y - w.Y;
                group = selected.Select(t => t.Move(t.X + dx, t.Y + dy)).ToArray();
            }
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
        var ink = ColorOf(Dark ? "#bfd2e3" : "#354F67");
        var copper = ColorOf(Dark ? "#FFB565" : "#B8520B");
        var rim = ColorOf(Dark ? "#41566B" : "#CDDBE6");
        var fill = ColorOf(Dark ? "#2D3C4B" : "#F3F7FA");
        var screenBlue = ColorOf(Dark ? "#143F61" : "#D7ECFF");
        var typeface = OperatingSystem.IsLinux() ? new Typeface("DejaVu Sans") : Typeface.Default;
        var accent = ColorOf(Dark ? "#53bcff" : "#0073c5");
        var light = ColorOf(Dark ? "#202a34" : "#fbfcfe");
        c.FillRectangle(light, new Rect(Bounds.Size));
        void Line(Point p, Point q, IBrush brush, double t = 1) => c.DrawLine(new Pen(brush, t), p, q);
        void Text(Point p, string s, IBrush brush) => c.DrawText(new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 12, brush), p);
        void Tag(Point center, string value, IBrush brush)
        {
            var text = new FormattedText(value, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 12, brush);
            var p = center - new Vector(text.Width / 2, text.Height / 2);
            c.FillRectangle(light, new Rect(p.X - 4, p.Y - 2, text.Width + 8, text.Height + 4));
            c.DrawText(text, p);
        }
        if (vm.Grid)
        {
            double step = scale * .05;
            while (step < 16)
                step *= 2;
            while (step > 65)
                step /= 2;
            var grid = ColorOf(Dark ? "#2c3845" : "#EBF0F6");
            var major = ColorOf(Dark ? "#354454" : "#DCE5ED");
            var gridZero = plane == Plane.Side ? Pixel(vm.Data.Datum) : origin;
            for (double x = gridZero.X % step; x < Bounds.Width; x += step)
                Line(new(x, 0), new(x, Bounds.Height), grid);
            for (double x = gridZero.X % (step * 5); x < Bounds.Width; x += step * 5)
                Line(new(x, 0), new(x, Bounds.Height), major);
            for (double y = gridZero.Y % step; y < Bounds.Height; y += step)
                Line(new(0, y), new(Bounds.Width, y), grid);
            for (double y = gridZero.Y % (step * 5); y < Bounds.Height; y += step * 5)
                Line(new(0, y), new(Bounds.Width, y), major);
        }
        if (plane != Plane.Side)
        {
            DrawProjection(c, ink, accent);
            return;
        }
        for (double x = 0; x < Bounds.Width; x += 12)
            Line(new(x, origin.Y + 8), new(x + 8, origin.Y), rim);
        Line(new(0, origin.Y), new(Bounds.Width, origin.Y), ink, 1.5);
        if (BodyVisible)
            DrawBody(c, ink);
        var ws = vm.Wheels.Select(w => group?.FirstOrDefault(t => t.Id == w.Id) ?? (preview?.Id == w.Id ? preview : w)).ToArray();
        foreach (var w in ws)
        {
            var p = Screen(w.X, w.Y);
            var selected = vm.Selected.Contains(w.Id);
            var edge = selected ? accent : ink;
            var radius = w.Radius * scale;
            var hub = Math.Clamp(radius * .18, 3, 10);
            c.DrawEllipse(selected ? screenBlue : rim, new Pen(edge, selected ? 2.7 : 1.6), p, radius, radius);
            c.DrawEllipse(selected ? screenBlue : fill, new Pen(edge, 1), p, radius * .81, radius * .81);
            if (radius > 34)
                c.DrawEllipse(null, new Pen(selected ? accent : rim, 1), p, radius * .69, radius * .69);
            c.DrawEllipse(light, new Pen(edge, 1.5), p, hub, hub);
            c.DrawEllipse(edge, null, p, hub * .46, hub * .46);
            if (w.Kind == Kind.Road && radius > 31)
            {
                var offset = ShowArmPath && selected && w.Pivot is { } joint
                    ? new Vector((w.X >= joint.X ? 1 : -1) * radius * .36, radius * .34)
                    : new Vector(0, radius * .45);
                Text(p + offset - new Vector(8, 7), $"{Array.IndexOf(ws, w) + 1:00}", edge);
            }
        }
        // Arms lie in a separate lateral plane. Draw the visible joints over the wheels.
        foreach (var w in ws)
        {
            if (w.Pivot is { } pivot)
            {
                var p = Screen(w.X, w.Y);
                var a = Screen(pivot.X, pivot.Y);
                var selected = vm.Selected.Contains(w.Id);
                var width = Math.Clamp(w.Radius * scale * .17, 4, 10);
                var arm = selected ? copper : ink;
                Line(a, p, arm, width);
                Line(a, p, selected ? ColorOf("#FFAD56") : ColorOf(Dark ? "#829FB3" : "#7F99AF"), width * .56);
                c.DrawEllipse(light, new Pen(ink, 2), p, width * .72, width * .72);
                c.DrawEllipse(ink, null, p, width * .34, width * .34);
                c.DrawEllipse(light, new Pen(copper, 2), a, width * .84, width * .84);
                c.DrawEllipse(copper, null, a, width * .44, width * .44);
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
        }
        var road = ws.Where(w => w.Kind == Kind.Road).OrderBy(w => w.X).ToArray();
        if (ShowDimensions && road.Length > 1)
        {
            var a = Screen(road.First().X, 0) + new Vector(0, 30);
            var z = Screen(road.Last().X, 0) + new Vector(0, 30);
            Line(a, z, accent);
            foreach (var p in new[] { a, z })
                Line(p - new Vector(0, 25), p + new Vector(0, 6), accent);
            foreach (var p in new[] { a, z })
                Line(p - new Vector(4, -4), p + new Vector(4, -4), accent, 1.6);
            Tag(a + new Vector((z.X - a.X) / 2, 0), $"{(z.X - a.X) * 1000 / scale:F1} " + vm.Lang.T("мм", "mm"), accent);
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
                {
                    int direction = i % 2 == 0 ? -1 : 1;
                    var elbow = centre + new Vector(direction * 19, -15);
                    Line(centre + new Vector(3 * direction, -3), elbow, ink);
                    Line(elbow, elbow + new Vector(10 * direction, 0), ink);
                    Tag(elbow + new Vector(53 * direction, 0), $"m{i + 1}   {part.Kg:G5} " + vm.Lang.T("кг", "kg"), ink);
                }
            }
            var g = Screen(m.X, m.Y);
            var orange = ColorOf("#df7024");
            c.DrawEllipse(light, new Pen(orange, 2), g, 8, 8);
            Line(g - new Vector(13, 0), g + new Vector(13, 0), orange, 2);
            Line(g - new Vector(0, 13), g + new Vector(0, 13), orange, 2);
            Tag(g + new Vector(59, -5), vm.Lang.T("ЦМ", "CG") + $"   {m.Kg:G5} " + vm.Lang.T("кг", "kg"), ink);
        }
        Tag(new(79, 20), vm.Lang.T("ВИД СБОКУ   /   X–Y", "SIDE VIEW   /   X–Y"), ink);
        if (Bounds.Width > 545 && ws.Any(w => w.Pivot != null))
        {
            var key = new Point(Bounds.Width - 149, 20);
            c.DrawEllipse(light, new Pen(copper, 2), key, 6, 6);
            c.DrawEllipse(copper, null, key, 3, 3);
            Tag(key + new Vector(78, 0), vm.Lang.T("Ось балансира", "Fixed arm pivot"), ink);
        }
        var mark = new Point(24, Bounds.Height - 23);
        Line(mark, mark + new Vector(25, 0), accent, 1.5);
        Line(mark, mark - new Vector(0, 25), ink, 1.5);
        foreach (var i in new[] { -3, 3 })
        {
            Line(mark + new Vector(25, 0), mark + new Vector(19, i), accent, 1.5);
            Line(mark - new Vector(0, 25), mark + new Vector(i, -19), ink, 1.5);
        }
        Text(mark + new Vector(29, -7), "X", accent);
        Text(mark - new Vector(4, 42), "Y", ink);
        if (Highlight is { } pair && preview == null)
            Tag(new(Bounds.Width / 2, 20), vm.Lang.T("Мин. зазор", "Min. gap") + $"   {pair.Minimum.Gap * 1000:F3} " + vm.Lang.T("мм", "mm"), copper);
        if (preview != null && drag == null)
            Tag(new(Bounds.Width / 2, 20), vm.Lang.T("ПРЕДПРОСМОТР", "PREVIEW"), copper);
        Extra(c, ws);
        DrawDimensions(c, accent, light, ws);
        if (marquee is { } rect)
            c.DrawRectangle(ColorOf("#2074b8ff"), new Pen(accent), rect);
    }
    partial void Extra(DrawingContext c, Wheel[] wheels);
}
