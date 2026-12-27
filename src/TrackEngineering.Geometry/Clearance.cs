namespace TrackEngineering;

public enum ContactState
{
    Clear, Touching, Interference
}

public readonly record struct Separation(double Radial, double Axial)
{
    // Signed cylinder distance. The negative part is minimum translation to separate.
    public double Gap => Math.Max(Radial, Axial) <= 0 ? Math.Max(Radial, Axial)
        : double.Hypot(Math.Max(0, Radial), Math.Max(0, Axial));
    public ContactState State => Gap switch
    {
        < -1e-9 => ContactState.Interference,
        > 1e-9 => ContactState.Clear,
        _ => ContactState.Touching
    };
}

public readonly record struct Pose(Point2 Center, double? Angle);
public record ClearancePair(int First, int Second, bool Across, Separation Current,
    Separation Minimum, Pose FirstPose, Pose SecondPose);

public static class Clearance
{
    // Local positive offset points outwards on either side.
    public static double Z(Wheel wheel, double gauge, bool right) =>
        (right ? 1 : -1) * (gauge / 2 + wheel.OffsetZ);

    public static Separation At(Wheel a, Wheel b, double za, double zb) =>
        new(double.Hypot(a.X - b.X, a.Y - b.Y) - a.Radius - b.Radius,
            Math.Abs(za - zb) - (a.Width + b.Width) / 2);

    // All pairs on the selected side. Opposite wheels only need testing if
    // their axial intervals overlap or touch, since travel is confined to XY.
    public static IEnumerable<ClearancePair> Check(Model model, bool right)
    {
        var left = model.Wheels;
        var other = model.RightWheels ?? left;
        var wheels = right ? other : left;
        var opposite = right ? left : other;
        double gauge = model.Belt.Gauge;
        for (int i = 0; i < wheels.Length; ++i)
        {
            var a = wheels[i];
            double za = Z(a, gauge, right);
            for (int j = i + 1; j < wheels.Length; ++j)
                yield return Pair(a, wheels[j], za, Z(wheels[j], gauge, right), i, j);
            for (int j = 0; j < opposite.Length; ++j)
            {
                var b = opposite[j];
                double zb = Z(b, gauge, !right);
                if (Math.Abs(za - zb) <= (a.Width + b.Width) / 2 + 1e-9)
                    yield return Pair(a, b, za, zb, i, j, true);
            }
        }
    }

    public static ClearancePair Pair(Wheel a, Wheel b, double za, double zb, int i = 0, int j = 1, bool across = false)
    {
        var current = At(a, b, za, zb);
        var first = new Path(a);
        var second = new Path(b);
        var bestA = first.Start;
        var bestB = second.Start;
        double distance = double.PositiveInfinity;
        void Test(Pose p, Pose q)
        {
            double d = double.Hypot(p.Center.X - q.Center.X, p.Center.Y - q.Center.Y);
            if (d >= distance)
                return;
            (distance, bestA, bestB) = (d, p, q);
        }

        // Boundary of the angle rectangle, including a stationary wheel.
        void FromFirst(Pose p)
        {
            Test(p, second.Start);
            Test(p, second.End);
            if (second.Toward(p.Center) is { } q)
                Test(p, q);
        }
        FromFirst(first.Start);
        FromFirst(first.End);
        if (first.Toward(second.Start.Center) is { } s)
            Test(s, second.Start);
        if (first.Toward(second.End.Center) is { } e)
            Test(e, second.End);

        if (first.Arm is { } la && second.Arm is { } lb)
        {
            double dx = lb.Axis.X - la.Axis.X, dy = lb.Axis.Y - la.Axis.Y;
            double d = double.Hypot(dx, dy);
            // Concentric arcs attain the minimum on the boundary.
            if (d > 0)
            {
                double phi = Math.Atan2(dy, dx);
                // At a nonzero interior minimum both radii lie on the centre line.
                for (int m = 0; m < 2; ++m)
                    for (int n = 0; n < 2; ++n)
                        if (first.At(phi + m * Math.PI) is { } p && second.At(phi + n * Math.PI) is { } q)
                            Test(p, q);

                // Intersections of the centre trajectories are also stationary.
                double r = la.Length, t = lb.Length;
                if (d >= Math.Abs(r - t) && d <= r + t)
                {
                    double x = (d + (r - t) * (r + t) / d) / 2;
                    double y = Math.Sqrt(Math.Max(0, (r - x) * (r + x)));
                    for (int sign = -1; sign <= 1; sign += 2)
                        if (first.At(phi + Math.Atan2(sign * y, x)) is { } p &&
                            second.At(phi + Math.Atan2(sign * y, x - d)) is { } q)
                            Test(p, q);
                }
            }
        }
        return new(i, j, across, current, new(distance - a.Radius - b.Radius, current.Axial), bestA, bestB);
    }

    readonly struct Path
    {
        public readonly Lever? Arm;
        public readonly Pose Start, End;
        public Path(Wheel w)
        {
            Arm = w.Pivot == null ? null : Lever.From(w);
            Start = End = new(new(w.X, w.Y), null);
            if (Arm != null)
            {
                Start = new(Arm.At(Arm.Axis.Min), Arm.Axis.Min);
                End = new(Arm.At(Arm.Axis.Max), Arm.Axis.Max);
            }
        }
        public Pose? Toward(Point2 p) => Arm == null ? null :
            At(Math.Atan2(p.Y - Arm.Axis.Y, p.X - Arm.Axis.X));

        public Pose? At(double theta)
        {
            if (Arm == null)
                return null;
            var axis = Arm.Axis;
            theta += Math.Tau * Math.Ceiling((axis.Min - theta - 1e-12) / Math.Tau);
            if (theta > axis.Max + 1e-12)
                return null;
            theta = Math.Clamp(theta, axis.Min, axis.Max);
            return new(Arm.At(theta), theta);
        }
    }
}
