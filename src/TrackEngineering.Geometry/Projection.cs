namespace TrackEngineering;

public enum Plane
{
    Side, Front, Top
}
public record Extent(double Left, double Right, double Bottom, double Top);
public static class Projection
{
    public static Extent Body(Model model, Plane plane)
    {
        var b = model.Body;
        return plane switch
        {
            Plane.Top => new(b.X, b.X + b.Length, -b.Width / 2, b.Width / 2),
            Plane.Front => new(-b.Width / 2, b.Width / 2, b.Clearance, b.Clearance + b.Height),
            _ => throw new ArgumentOutOfRangeException(nameof(plane))
        };
    }
    public static IEnumerable<Extent> Wheels(Model model, Plane plane)
    {
        foreach (var side in new[] { -1, 1 })
        {
            foreach (var w in side < 0 ? model.Wheels : model.RightWheels ?? model.Wheels)
            {
                var z = Clearance.Z(w, model.Belt.Gauge, side > 0);
                yield return plane switch
                {
                    Plane.Top => new(w.X - w.Radius, w.X + w.Radius, z - w.Width / 2, z + w.Width / 2),
                    Plane.Front => new(z - w.Width / 2, z + w.Width / 2, w.Y - w.Radius, w.Y + w.Radius),
                    _ => throw new ArgumentOutOfRangeException(nameof(plane))
                };
            }
        }
    }
    public static Extent Bounds(Model model, Plane plane)
    {
        var boxes = Wheels(model, plane).Append(Body(model, plane)).ToArray();
        return new(boxes.Min(e => e.Left), boxes.Max(e => e.Right), Math.Min(0, boxes.Min(e => e.Bottom)), boxes.Max(e => e.Top));
    }
}
