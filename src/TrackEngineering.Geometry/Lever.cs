namespace TrackEngineering;

public record Lever(Arm Axis, double Length, double Angle)
{
    // 40° initial travel from horizontal, reflected with the chosen pivot.
    public static Arm Place(Wheel w, double x, double y)
    {
        const double span = 2 * Math.PI / 9;
        var min = y > w.Y ? -span : 0;
        var max = min + span;
        return x <= w.X ? new(x, y, min, max) : new(x, y, Math.PI - max, Math.PI - min);
    }
    public static Lever From(Wheel w)
    {
        var a = w.Pivot ?? throw new ArgumentException(nameof(w));
        double dx = w.X - a.X, dy = w.Y - a.Y;
        var angle = Math.Atan2(dy, dx);
        // Keep a mirrored lever on its configured continuous angular interval.
        var candidate = angle + Math.Tau * Math.Round((a.Min / 2 + a.Max / 2 - angle) / Math.Tau);
        if (candidate >= a.Min - 1e-12 && candidate <= a.Max + 1e-12)
            angle = Math.Clamp(candidate, a.Min, a.Max);
        return new(a, double.Hypot(dx, dy), angle);
    }
    public Point2 At(double t) => new(Axis.X + Length * Math.Cos(t), Axis.Y + Length * Math.Sin(t));
}
