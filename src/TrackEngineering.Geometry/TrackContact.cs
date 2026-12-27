namespace TrackEngineering;

public enum TrackContactKind
{
    Wrapped, Tangent, Gap, OutsideWidth
}
public readonly record struct TrackContact(TrackContactKind Kind, double Sweep, double? Gap, Point2? Point)
{
    public static bool InWidth(Wheel w, Belt belt) => Math.Abs(w.OffsetZ) < (w.Width + belt.Width) / 2;

    // Signed normal distance to the tight inner envelope. The common cord
    // offset cancels when comparing the supports of two wheels.
    public static TrackContact Find(Wheel w, Belt belt, Section[] path)
    {
        if (!InWidth(w, belt))
            return new(TrackContactKind.OutsideWidth, 0, null, null);
        if (path.Length == 0)
            throw new ArgumentException(nameof(path));
        double gap = double.PositiveInfinity, normal = 0, sweep = 0;
        foreach (var section in path)
        {
            var a = section.Arc;
            double dx = a.Wheel.X - w.X, dy = a.Wheel.Y - w.Y;
            if (dx == 0 && dy == 0 && a.Wheel.Radius == w.Radius)
                sweep += a.Sweep;
            void Test(double angle)
            {
                double d = dx * Math.Cos(angle) + dy * Math.Sin(angle) + a.Wheel.Radius - w.Radius;
                if (d >= gap)
                    return;
                gap = d;
                normal = angle;
            }
            Test(a.From);
            Test(a.To);
            double opposite = Math.Atan2(-dy, -dx);
            opposite += Math.Tau * Math.Ceiling((a.From - opposite) / Math.Tau);
            if (opposite <= a.To)
                Test(opposite);
        }
        if (sweep > 1e-12)
            return new(TrackContactKind.Wrapped, sweep, 0, null);
        var point = new Point2(w.X + w.Radius * Math.Cos(normal), w.Y + w.Radius * Math.Sin(normal));
        return gap > 1e-9 ? new(TrackContactKind.Gap, 0, gap, point)
            : new(TrackContactKind.Tangent, 0, 0, point);
    }
}
