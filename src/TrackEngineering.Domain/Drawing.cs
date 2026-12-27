namespace TrackEngineering;

public readonly record struct XY(double X, double Y)
{
    public double Distance(XY other) => double.Hypot(X - other.X, Y - other.Y);
    [System.Text.Json.Serialization.JsonIgnore] public bool Finite => double.IsFinite(X) && double.IsFinite(Y);
}
public record Vertex(Guid Id, double X, double Y)
{
    [System.Text.Json.Serialization.JsonIgnore] public XY Point => new(X, Y);
}
public enum AnchorKind
{
    Free, Wheel, Pivot, Vertex, Corner
}
public record Anchor(AnchorKind Kind, Guid Id = default, XY Position = default, int Corner = 0)
{
    public XY? Resolve(Model model)
    {
        if (Kind == AnchorKind.Free)
            return Position.Finite ? Position : null;
        if (Kind == AnchorKind.Corner && Corner is >= 0 and < 4 && model.Outline == null)
            return OutlineGeometry.Rectangle(model.Body)[Corner];
        if (Kind == AnchorKind.Vertex)
            return model.Outline?.FirstOrDefault(v => v.Id == Id)?.Point;
        var wheel = model.Wheels.Concat(model.RightWheels ?? []).FirstOrDefault(w => w.Id == Id);
        return Kind switch
        {
            AnchorKind.Wheel when wheel != null => new(wheel.X, wheel.Y),
            AnchorKind.Pivot when wheel?.Pivot is { } p => new(p.X, p.Y),
            _ => null
        };
    }
}
public record Dimension(Guid Id, Anchor A, Anchor B, Anchor? C = null)
{
    [System.Text.Json.Serialization.JsonIgnore] public IEnumerable<Anchor> Points => C is null ? [A, B] : [A, B, C];
    public bool Visible(Wheel[] wheels) => Points.All(p => p.Kind is not (AnchorKind.Wheel or AnchorKind.Pivot) || wheels.Any(w => w.Id == p.Id));
}
