namespace TrackEngineering;

public enum FitState
{
    Solved, Unreachable, NoWrap, NotConverged
}
public record IdlerSolution(double Position, double Residual, int Iterations);
public record IdlerFit(FitState State, double MinLength, double MaxLength, IdlerSolution[] Solutions, int Evaluations);

// Linear guide, undeformable cord. All dimensions in metres and radians.
public sealed class IdlerTravel
{
    readonly Wheel wheel;
    readonly LinearGuide guide;
    readonly Section[] stationary;
    readonly double baseLength, singleLength;
    readonly double ux, uy;
    public bool Blocked => (wheel.LockX && ux != 0) || (wheel.LockY && uy != 0);

    public IdlerTravel(Wheel[] wheels, Guid id, double cord)
    {
        wheel = wheels.Single(w => w.Id == id);
        if (wheel.Kind != Kind.Idler || wheel.Pivot != null || wheel.Guide is not { Valid: true } g
            || wheels.Length < 2 || cord < 0 || !double.IsFinite(cord))
            throw new ArgumentException(nameof(wheels));
        guide = g;
        ux = Component(Math.Cos(g.Direction));
        uy = Component(Math.Sin(g.Direction));
        static double Component(double value) => Math.Abs(value) < 1e-14 ? 0 : value;
        stationary = Envelope.Wrap(wheels.Where(w => w.Id != id).ToArray(), cord);
        baseLength = stationary.Sum(s => s.Length);
        singleLength = Math.Tau * (wheel.Radius + cord);
    }

    public Wheel At(double s)
    {
        if (!double.IsFinite(s) || s < guide.Min || s > guide.Max)
            throw new ArgumentOutOfRangeException(nameof(s));
        if (Blocked && s != guide.Position)
            throw new InvalidOperationException("Locked coordinate");
        return wheel with
        {
            X = wheel.X + (s - guide.Position) * ux,
            Y = wheel.Y + (s - guide.Position) * uy,
            Guide = guide with
            {
                Position = s
            }
        };
    }

    // Closest point of the requested straight motion to a stationary wheel.
    public Separation Along(double s, Wheel other, double z, double otherZ)
    {
        var end = At(s);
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

    public double Length(double s)
    {
        var moving = At(s);
        double total = baseLength;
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
            double Gain(double lo, double hi) => dr * (hi - lo)
                + dx * (Math.Sin(hi) - Math.Sin(lo)) - dy * (Math.Cos(hi) - Math.Cos(lo));
            if (dr >= d)
            {
                total += Gain(a.From, a.To);
                continue;
            }
            double half = Math.Acos(-dr / d);
            int k = (int)Math.Ceiling((a.From - phi - half) / Math.Tau);
            for (double mid = phi + k * Math.Tau; mid - half < a.To; mid += Math.Tau)
            {
                double lo = Math.Max(a.From, mid - half), hi = Math.Min(a.To, mid + half);
                if (hi > lo)
                    total += Math.Max(0, Gain(lo, hi));
            }
        }
        return total;
    }

    public IdlerFit Solve(double target)
    {
        if (Blocked)
            throw new InvalidOperationException("Locked coordinate");
        if (!(target > 0) || !double.IsFinite(target))
            throw new ArgumentOutOfRangeException(nameof(target));
        const double tolerance = 1e-9;
        int evaluations = 0;
        double L(double s)
        {
            evaluations++;
            return Length(s);
        }
        // Integral of a maximum of affine functions of s is convex. Find
        // the minimum first, then bracket a root on each monotone branch.
        double left = guide.Min, right = guide.Max;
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
            (center, minimum) = (guide.Min, lowEnd);
        if (highEnd <= minimum)
            (center, minimum) = (guide.Max, highEnd);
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
        else if (!Branch(guide.Min, lowEnd) || !Branch(guide.Max, highEnd) || solutions.Count == 0)
            return Failure(FitState.NotConverged);
        return new(FitState.Solved, minimum, maximum, solutions.ToArray(), evaluations);
    }
}
