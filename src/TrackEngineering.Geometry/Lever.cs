namespace TrackEngineering;

public record Lever(Arm Axis, double Length, double Angle)
{
    public static Lever From(Wheel w)
    {
        var a = w.Pivot ?? throw new ArgumentException(nameof(w));
        return new(a, double.Hypot(w.X - a.X, w.Y - a.Y), Math.Atan2(w.Y - a.Y, w.X - a.X));
    }
    public Point2 At(double t) => new(Axis.X + Length * Math.Cos(t), Axis.Y + Length * Math.Sin(t));
}
