namespace TrackEngineering;

public enum DraftTool
{
    None, Outline, Distance, Angle, Datum, EditOutline
}
public partial class Editor
{
    public DraftTool Tool
    {
        get; private set;
    }
    public List<Anchor> Pending { get; } = [];
    public void StartTool(DraftTool tool)
    {
        CancelTool();
        Selection = null;
        Tool = tool;
        Refresh();
    }

    Model UpdateDrawing(Model next)
    {
        if (next.Outline is { } outline && Data.Outline == outline && Data.Body != next.Body)
            next = next with
            {
                Outline = OutlineGeometry.Resize(outline, Data.Body, next.Body)
            };
        // A dimension is deleted together with its owner in a single undo step.
        var valid = next.Dimensions.Where(d => d.Points.All(p => p.Resolve(next) != null)).ToArray();
        if (valid.Length != next.Dimensions.Length)
            next = next with
            {
                Dimensions = valid
            };
        return next;
    }

    public void Pick(Anchor anchor)
    {
        if (anchor.Resolve(Data) is not { } p)
            throw new InvalidOperationException();
        if (Tool == DraftTool.Datum)
        {
            Apply(Data with
            {
                Datum = p
            });
            return;
        }
        if (Tool == DraftTool.Outline)
        {
            if (Pending.Count >= 3 && Pending[0].Position.Distance(p) < 1e-9)
            {
                CloseOutline();
                return;
            }
            if (Pending.Count >= 512 || p.Y < 0 || Pending.Count > 0 && Pending[^1].Position.Distance(p) < 1e-9)
                throw new InvalidDataException(Lang.T("Проверьте вершину и высоту над опорой", "Check vertex and height above ground"));
            Pending.Add(new(AnchorKind.Free, Position: p));
        }
        else if (Tool is DraftTool.Distance or DraftTool.Angle)
        {
            if (Pending.Count > 0 && Pending[^1].Resolve(Data)!.Value.Distance(p) < 1e-12)
                throw new InvalidDataException(Lang.T("Точки совпадают", "Coincident points"));
            if (Tool == DraftTool.Distance && Pending.Count == 1 || Tool == DraftTool.Angle && Pending.Count == 2)
            {
                var dim = new Dimension(Guid.NewGuid(), Pending[0], Tool == DraftTool.Angle ? Pending[1] : anchor, Tool == DraftTool.Angle ? anchor : null);
                Apply(Data with
                {
                    Dimensions = [.. Data.Dimensions, dim]
                });
                return;
            }
            Pending.Add(anchor);
        }
        Refresh();
    }
    public void CloseOutline()
    {
        if (Tool != DraftTool.Outline || Pending.Count < 3)
            throw new InvalidOperationException(Lang.T("Задайте минимум три вершины", "Pick at least three vertices"));
        SetOutline(Pending.Select(a => new Vertex(Guid.NewGuid(), a.Position.X, a.Position.Y)).ToArray());
    }
    public void SetOutline(Vertex[]? shape)
    {
        if (shape == null)
            Apply(Data with
            {
                Outline = null
            });
        else
            Apply(Data with
            {
                Outline = shape,
                Body = OutlineGeometry.Bounds(Data.Body, shape)
            });
    }
    public void ChangeVertex(int i, XY point)
    {
        var shape = Data.Outline!.ToArray();
        shape[i] = shape[i] with
        {
            X = point.X,
            Y = point.Y
        };
        SetOutline(shape);
        StartTool(DraftTool.EditOutline);
    }
    public void EditOutline()
    {
        if (Data.Outline == null)
        {
            var shape = OutlineGeometry.Rectangle(Data.Body).Select(p => new Vertex(Guid.NewGuid(), p.X, p.Y)).ToArray();
            Anchor Convert(Anchor a) => a.Kind == AnchorKind.Corner ? new Anchor(AnchorKind.Vertex, shape[a.Corner].Id) : a;
            var dimensions = Data.Dimensions.Select(d => d with { A = Convert(d.A), B = Convert(d.B), C = d.C == null ? null : Convert(d.C) }).ToArray();
            Apply(Data with
            {
                Outline = shape,
                Dimensions = dimensions
            });
        }
        StartTool(DraftTool.EditOutline);
    }
    public void InsertVertex(int i)
    {
        var shape = Data.Outline!.ToList();
        var a = shape[i];
        var b = shape[(i + 1) % shape.Count];
        shape.Insert(i + 1, new(Guid.NewGuid(), (a.X + b.X) / 2, (a.Y + b.Y) / 2));
        SetOutline(shape.ToArray());
        StartTool(DraftTool.EditOutline);
    }
    public void RemoveVertex(int i)
    {
        SetOutline(Data.Outline!.Where((_, j) => j != i).ToArray());
        StartTool(DraftTool.EditOutline);
    }
}
