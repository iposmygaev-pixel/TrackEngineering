using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using System.Globalization;
namespace TrackEngineering;

public partial class Viewport
{
    int? vertex;
    Point? cursor;
    public bool BodyVisible = true, ShowMasses = true, ShowDimensions = true, ShowTrack = true;
    Point Pixel(XY point) => Screen(point.X, point.Y);
    Anchor PickPoint(Point screen)
    {
        if (vm.Tool is DraftTool.Distance or DraftTool.Angle)
        {
            var candidates = new List<Anchor>();
            foreach (var w in vm.Wheels)
            {
                candidates.Add(new(AnchorKind.Wheel, w.Id));
                if (w.Pivot != null)
                    candidates.Add(new(AnchorKind.Pivot, w.Id));
            }
            if (BodyVisible)
            {
                if (vm.Data.Outline is { } outline)
                    candidates.AddRange(outline.Select(v => new Anchor(AnchorKind.Vertex, v.Id)));
                else
                    for (int i = 0; i < 4; i++)
                        candidates.Add(new(AnchorKind.Corner, Corner: i));
            }
            double Distance(Anchor a) => ((Vector)(Pixel(a.Resolve(vm.Data)!.Value) - screen)).Length;
            if (candidates.MinBy(Distance) is { } best && Distance(best) <= 10)
                return best;
        }
        var p = Snap(World(screen));
        return new(AnchorKind.Free, Position: new(p.X, p.Y));
    }
    void DrawBody(DrawingContext c, IBrush ink)
    {
        if (!BodyVisible)
            return;
        var shape = OutlineGeometry.Points(vm.Data).Select(Pixel).ToArray();
        if (vertex is int i && cursor is { } p && i < shape.Length)
            shape[i] = p;
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(shape[0], true);
            foreach (var q in shape.Skip(1))
                path.LineTo(q);
            path.EndFigure(true);
        }
        c.DrawGeometry(ColorOf(Dark ? "#803b5267" : "#99d6e5f1"), new Pen(ink, 1.5), geometry);
    }
    void DrawDimensions(DrawingContext c, IBrush accent, IBrush bg, Wheel[] wheels)
    {
        void LabelAt(Point p, string text)
        {
            var t = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 12, accent);
            c.FillRectangle(bg, new Rect(p.X - 3, p.Y - 1, t.Width + 6, t.Height + 2));
            c.DrawText(t, p);
        }
        var pen = new Pen(accent, 1.3);
        if (ShowDimensions)
        {
            var model = vm.Right ? vm.Data with
            {
                RightWheels = wheels
            } : vm.Data with
            {
                Wheels = wheels
            };
            foreach (var d in model.Dimensions.Where(d => d.Visible(wheels)))
            {
                var a = Pixel(d.A.Resolve(model)!.Value);
                var b = Pixel(d.B.Resolve(model)!.Value);
                if (Measurements.Value(model, d) is not double val)
                    continue;
                if (d.C?.Resolve(model) is { } last)
                {
                    var r = Pixel(last);
                    c.DrawLine(pen, b, a);
                    c.DrawLine(pen, b, r);
                    c.DrawEllipse(accent, null, b, 3, 3);
                    LabelAt(b + new Vector(8, -20), $"{val.In(Unit.Degree):F2}°");
                }
                else
                {
                    var v = (Vector)(b - a);
                    var n = new Vector(-v.Y, v.X) / Math.Max(v.Length, 1);
                    var shift = n * 28;
                    c.DrawLine(pen, a, a + n * 34);
                    c.DrawLine(pen, b, b + n * 34);
                    c.DrawLine(pen, a + shift, b + shift);
                    c.DrawEllipse(accent, null, a + shift, 2, 2);
                    c.DrawEllipse(accent, null, b + shift, 2, 2);
                    LabelAt(a + v * .5 + shift - new Vector(25, 7), $"{val * 1000:F2} mm");
                }
            }
        }
        if (vm.Tool == DraftTool.EditOutline && vm.Data.Outline is { } outline)
        {
            for (int i = 0; i < outline.Length; i++)
            {
                var p = vertex == i && cursor.HasValue ? cursor.Value : Pixel(outline[i].Point);
                c.DrawRectangle(bg, pen, new Rect(p.X - 5, p.Y - 5, 10, 10));
                LabelAt(p + new Vector(6, -18), (i + 1).ToString());
            }
        }
        Point? previous = null;
        foreach (var a in vm.Pending)
        {
            var point = Pixel(a.Resolve(vm.Data)!.Value);
            if (previous is { } startPoint)
                c.DrawLine(pen, startPoint, point);
            c.DrawEllipse(accent, null, point, 4, 4);
            previous = point;
        }
        if (cursor is { } pointer && vm.Tool is DraftTool.Angle or DraftTool.Distance or DraftTool.Outline or DraftTool.Datum)
        {
            if (previous is { } p)
                c.DrawLine(pen, p, pointer);
            c.DrawEllipse(null, pen, pointer, 5, 5);
        }
        if (vm.Data.Datum != default)
        {
            var o = Pixel(vm.Data.Datum);
            c.DrawLine(pen, o, o + new Vector(32, 0));
            c.DrawLine(pen, o, o - new Vector(0, 32));
            LabelAt(o + new Vector(3, 3), "0");
        }
    }
}

public partial class Workspace
{
    void StartDrawing(DraftTool tool)
    {
        View.SetPlane(Plane.Side);
        View.BodyVisible = View.ShowDimensions = true;
        if (tool == DraftTool.EditOutline)
            VM.EditOutline();
        else
            VM.StartTool(tool);
    }
    void DrawingTab(Action<string, Control> tab)
    {
        tab(T("Чертёж", "Drawing"), Bar(
            Tool("outline", T("Контур", "Outline"), () => StartDrawing(DraftTool.Outline), active: () => VM.Tool == DraftTool.Outline),
            Tool("check", T("Замкнуть", "Close loop"), VM.CloseOutline, enabled: () => VM.Tool == DraftTool.Outline && VM.Pending.Count >= 3),
            Tool("vertices", T("Вершины", "Vertices"), () => StartDrawing(DraftTool.EditOutline), active: () => VM.Tool == DraftTool.EditOutline),
            Tool("rect", T("Прямоугольник", "Rectangle"), () => VM.SetOutline(null), enabled: () => VM.Data.Outline != null), Divide(),
            Tool("distance", T("Расстояние", "Distance"), () => StartDrawing(DraftTool.Distance), active: () => VM.Tool == DraftTool.Distance),
            Tool("angle", T("Угол", "Angle"), () => StartDrawing(DraftTool.Angle), active: () => VM.Tool == DraftTool.Angle),
            Tool("origin", T("Начало XY", "Set XY zero"), () => StartDrawing(DraftTool.Datum), active: () => VM.Tool == DraftTool.Datum),
            Tool("undo", T("Сброс XY", "Reset XY"), () => VM.Apply(VM.Data with { Datum = default }), enabled: () => VM.Data.Datum != default),
            Tool("check", T("Завершить", "Done"), CancelCommand, "Esc", enabled: () => HasTool)));
    }
    string ToolHint() => VM.Tool switch
    {
        DraftTool.Outline => T("Укажите вершины, затем «Замкнуть»", "Pick vertices, then Close loop") + $"   ({VM.Pending.Count})",
        DraftTool.EditOutline => T("Переместите вершину или задайте X и Y", "Drag vertex or enter X and Y"),
        DraftTool.Datum => T("Укажите локальный ноль XY", "Pick local XY zero"),
        DraftTool.Distance => T("Две точки", "Two points") + $"  {VM.Pending.Count}/2",
        DraftTool.Angle => T("Три точки, вторая — вершина угла", "Three points, vertex second") + $"  {VM.Pending.Count}/3",
        _ => ""
    };
    void VertexProperties()
    {
        var shape = VM.Data.Outline!;
        foreach (var (v, i) in shape.Select((v, i) => (v, i)))
        {
            fields.Children.Add(Bar(Label($"№ {i + 1}"), B(T("+ После", "+ After"), () => VM.InsertVertex(i)), B(T("Удалить", "Delete"), () => VM.RemoveVertex(i))));
            Field("X", v.X - VM.Data.Datum.X, x => VM.ChangeVertex(i, new(x + VM.Data.Datum.X, v.Y)));
            Field("Y", v.Y - VM.Data.Datum.Y, y => VM.ChangeVertex(i, new(v.X, y + VM.Data.Datum.Y)));
        }
    }
    void DimensionResults()
    {
        foreach (var d in VM.Data.Dimensions.Where(d => d.Visible(VM.Wheels)))
        {
            var value = Measurements.Value(VM.Data, d);
            string text = value == null ? T("Не определён", "Undefined") : d.C == null ? $"{value * 1000:F3} mm" : $"{value.Value.In(Unit.Degree):F3}°";
            output.Children.Add(Bar(Label(T("Размер", "Dimension") + "   " + text), B(T("Удалить", "Delete"), () => VM.Apply(VM.Data with { Dimensions = VM.Data.Dimensions.Where(x => x != d).ToArray() }))));
        }
    }
}
public partial class Viewport
{
    void OpenActions()
    {
        MenuItem Command(string title, Action action)
        {
            var item = new MenuItem { Header = title };
            item.Click += (_, _) => { try { action(); } catch (Exception ex) { status(ex.Message); } };
            return item;
        }
        var menu = new ContextMenu();
        menu.Items.Add(Command(vm.Lang.T("Вписать", "Fit"), Fit));
        if (plane == Plane.Side)
        {
            menu.Items.Add(Command(vm.Lang.T("Расстояние", "Distance"), () => vm.StartTool(DraftTool.Distance)));
            menu.Items.Add(Command(vm.Lang.T("Угол", "Angle"), () => vm.StartTool(DraftTool.Angle)));
            if (vm.Current != null)
            {
                menu.Items.Add(Command(vm.Lang.T("Копировать", "Copy"), vm.Copy));
                menu.Items.Add(Command(vm.Lang.T("Удалить", "Delete"), vm.Delete));
            }
        }
        menu.Open(this);
    }
}
