namespace TrackEngineering;

public record SpringState(double Length, double Force, double MomentArm, double Energy, double Ratio, double Load, double Rate);
public static class Spring
{
    // Anchor is fixed in body coordinates, attachment is on the arm centreline.
    public static SpringState At(Lever lever, Coil coil, double angle)
    {
        var (s, c) = Math.SinCos(angle);
        if (lever.Length <= 0 || Math.Abs(c) < 1e-9 || angle < lever.Axis.Min || angle > lever.Axis.Max || !coil.Valid)
            throw new ArgumentOutOfRangeException(nameof(angle));
        double ax = coil.X - lever.Axis.X, ay = coil.Y - lever.Axis.Y;
        double x = coil.Distance * c, y = coil.Distance * s;
        double l = double.Hypot(ax - x, ay - y);
        if (l < 1e-10 || l < coil.Minimum)
            throw new InvalidOperationException("l < l min");
        double dl = (ax * y - ay * x) / l, ddl = (ax * x + ay * y - dl * dl) / l;
        double dy = lever.Length * c, ddy = -lever.Length * s;
        double ratio = dl / dy, curvature = (ddl * dy - dl * ddy) / (dy * dy * dy);
        double def = l - coil.Free;
        if (coil.Tension ? def < 0 : def > 0)
            return new(l, 0, Math.Abs(dl), 0, ratio, 0, 0);
        double force = coil.Rate * def;
        return new(l, Math.Abs(force), Math.Abs(dl), .5 * force * def, ratio, force * ratio, coil.Rate * ratio * ratio + force * curvature);
    }
}
