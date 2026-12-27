namespace TrackEngineering;

public enum FitState
{
    Solved, Unreachable, NoWrap, NotConverged, NonUnique
}
public record IdlerSolution(double Position, double Residual, int Iterations);
public record IdlerFit(FitState State, double MinLength, double MaxLength, IdlerSolution[] Solutions, int Evaluations);

// Undeformable cord. Position s is always a length in metres, including s = Rθ for a rotary guide.
public sealed class IdlerTravel
{
    readonly Wheel wheel;
    readonly RotaryGuide? rotary;
    public double Min
    {
        get;
    }
    public double Max
    {
        get;
    }
    public double Position
    {
        get;
    }
    readonly Section[] stationary;
    readonly double baseLength, singleLength;
    readonly double ux, uy;
    public bool Blocked => rotary != null ? wheel.LockX || wheel.LockY : (wheel.LockX && ux != 0) || (wheel.LockY && uy != 0);

    public IdlerTravel(Wheel[] wheels, Guid id, double cord)
    {
        wheel = wheels.Single(w => w.Id == id);
        if (wheel.Kind != Kind.Idler || wheel.Pivot != null || !wheel.HasGuide || wheel.Guide is { Valid: false }
            || wheel.Rotary is { Valid: false } || wheel.Guide != null && wheel.Rotary != null
            || wheels.Length < 2 || cord < 0 || !double.IsFinite(cord))
            throw new ArgumentException(nameof(wheels));
        rotary = wheel.Rotary;
        if (rotary != null)
        {
            Min = rotary.Min * rotary.Radius;
            Max = rotary.Max * rotary.Radius;
            Position = rotary.Angle * rotary.Radius;
        }
        else
        {
            var g = wheel.Guide!;
            (Min, Max, Position) = (g.Min, g.Max, g.Position);
            ux = Component(Math.Cos(g.Direction));
            uy = Component(Math.Sin(g.Direction));
        }
        static double Component(double value) => Math.Abs(value) < 1e-14 ? 0 : value;
        stationary = Envelope.Wrap(wheels.Where(w => w.Id != id).ToArray(), cord);
        baseLength = stationary.Sum(s => s.Length);
        singleLength = Math.Tau * (wheel.Radius + cord);
    }

    public Wheel At(double s)
    {
        if (!double.IsFinite(s) || s < Min || s > Max)
            throw new ArgumentOutOfRangeException(nameof(s));
        if (Blocked && s != Position)
            throw new InvalidOperationException("Locked coordinate");
        if (s == Position)
            return wheel;
        if (rotary != null)
        {
            var axis = rotary.Axis(wheel);
            var theta = Math.Clamp(s / rotary.Radius, rotary.Min, rotary.Max);
            return wheel with
            {
                X = axis.X + rotary.Radius * Math.Cos(theta),
                Y = axis.Y + rotary.Radius * Math.Sin(theta),
                Rotary = rotary with
                {
                    Angle = theta
                }
            };
        }
        return wheel with
        {
            X = wheel.X + (s - Position) * ux,
            Y = wheel.Y + (s - Position) * uy,
            Guide = wheel.Guide! with
            {
                Position = s
            }
        };
    }

    // Closest point of the requested motion to a stationary wheel.
    public Separation Along(double s, Wheel other, double z, double otherZ)
    {
        var end = At(s);
        if (rotary != null)
        {
            var axis = rotary.Axis(wheel);
            double a = rotary.Angle, b = end.Rotary!.Angle;
            var arc = wheel with
            {
                Rotary = null,
                Pivot = new(axis.X, axis.Y, Math.Min(a, b), Math.Max(a, b))
            };
            return Clearance.Pair(arc, other with
            {
                Pivot = null
            }, z, otherZ).Minimum;
        }
        double dx = end.X - wheel.X, dy = end.Y - wheel.Y;
        double distance = double.Hypot(dx, dy);
        if (distance == 0)
            return Clearance.At(wheel, other, z, otherZ);
        double projected = (other.X - wheel.X) * (dx / distance) + (other.Y - wheel.Y) * (dy / distance);
        double t = Math.Clamp(projected / distance, 0, 1);
        var point = wheel with
        {
            X = wheel.X + dx * t,
            Y = wheel.Y + dy * t
        };
        return Clearance.At(point, other, z, otherZ);
    }

    public double Length(double s) => Evaluate(At(s)).Length;

    // Integrate the active normals as well as length. At a tie this gives
    // one valid subgradient of the perimeter with respect to the centre.
    (double Length, double X, double Y) Evaluate(Wheel moving)
    {
        double total = baseLength, gx = 0, gy = 0;
        // Cauchy perimeter: integrate only the positive increment in the
        // support function over each stationary wheel's active normal interval.
        foreach (var section in stationary)
        {
            var a = section.Arc;
            double dx = moving.X - a.Wheel.X, dy = moving.Y - a.Wheel.Y;
            double dr = moving.Radius - a.Wheel.Radius, d = double.Hypot(dx, dy);
            if (dr <= -d)
                continue;
            double phi = Math.Atan2(dy, dx);
            void Add(double lo, double hi)
            {
                double x = Math.Sin(hi) - Math.Sin(lo), y = Math.Cos(lo) - Math.Cos(hi);
                total += Math.Max(0, dr * (hi - lo) + dx * x + dy * y);
                gx += x;
                gy += y;
            }
            if (dr >= d)
            {
                Add(a.From, a.To);
                continue;
            }
            double half = Math.Acos(-dr / d);
            int k = (int)Math.Ceiling((a.From - phi - half) / Math.Tau);
            for (double mid = phi + k * Math.Tau; mid - half < a.To; mid += Math.Tau)
            {
                double lo = Math.Max(a.From, mid - half), hi = Math.Min(a.To, mid + half);
                if (hi > lo)
                    Add(lo, hi);
            }
        }
        return (total, gx, gy);
    }

    public IdlerFit Solve(double target)
    {
        if (Blocked)
            throw new InvalidOperationException("Locked coordinate");
        if (!(target > 0) || !double.IsFinite(target))
            throw new ArgumentOutOfRangeException(nameof(target));
        if (rotary != null)
        {
            var axis = rotary.Axis(wheel);
            var constant = stationary.All(p => double.Hypot(p.Arc.Wheel.X - axis.X, p.Arc.Wheel.Y - axis.Y) < 1e-13);
            return new ArcFit(rotary, target, Math.Max(baseLength, singleLength),
                angle => Evaluate(At(angle * rotary.Radius)),
                (angle, distance) => Evaluate(wheel with
                {
                    X = axis.X + distance * Math.Cos(angle),
                    Y = axis.Y + distance * Math.Sin(angle)
                }).Length, constant).Solve();
        }
        const double tolerance = 1e-9;
        int evaluations = 0;
        double L(double s)
        {
            evaluations++;
            return Length(s);
        }
        // Integral of a maximum of affine functions of s is convex. Find
        // the minimum first, then bracket a root on each monotone branch.
        double left = Min, right = Max;
        double lowEnd = L(left), highEnd = L(right);
        double maximum = Math.Max(lowEnd, highEnd);
        for (int i = 0; i < 128 && right - left > 1e-12; i++)
        {
            double a = left + (right - left) / 3, b = right - (right - left) / 3;
            if (L(a) < L(b))
                right = b;
            else
                left = a;
        }
        double center = (left + right) / 2, minimum = L(center);
        if (lowEnd <= minimum)
            (center, minimum) = (Min, lowEnd);
        if (highEnd <= minimum)
            (center, minimum) = (Max, highEnd);
        IdlerFit Failure(FitState state) => new(state, minimum, maximum, [], evaluations);
        if (right - left > 1e-12)
            return Failure(FitState.NotConverged);
        if (target < minimum - tolerance || target > maximum + tolerance)
            return Failure(FitState.Unreachable);
        // No extra perimeter means the idler does not constrain the belt.
        if (target <= Math.Max(baseLength, singleLength) + tolerance)
            return Failure(FitState.NoWrap);
        var solutions = new List<IdlerSolution>();
        bool Branch(double outer, double endLength)
        {
            if (endLength < target - tolerance)
                return true;
            double inner = center;
            for (int n = 0; n <= 80; n++)
            {
                double s = n == 0 ? outer : (inner + outer) / 2;
                double residual = (n == 0 ? endLength : L(s)) - target;
                if (Math.Abs(residual) <= tolerance && (n == 0 || Math.Abs(outer - inner) <= 1e-10))
                {
                    solutions.Add(new(s, residual, n));
                    return true;
                }
                if (residual > 0)
                    outer = s;
                else
                    inner = s;
            }
            return false;
        }
        if (Math.Abs(minimum - target) <= tolerance)
            solutions.Add(new(center, minimum - target, 0));
        else if (!Branch(Min, lowEnd) || !Branch(Max, highEnd) || solutions.Count == 0)
            return Failure(FitState.NotConverged);
        return new(FitState.Solved, minimum, maximum, solutions.ToArray(), evaluations);
    }
}
