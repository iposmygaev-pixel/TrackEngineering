namespace TrackEngineering;

// Perimeter F(c) is convex in the idler centre and has subgradient norm <= 2.
// For c on a circle of radius R, L(theta) + R theta² is therefore convex.
// This supplies bounds even at a switch of the active wheels.
internal sealed class ArcFit(RotaryGuide guide, double target, double floor,
    Func<double, (double Length, double X, double Y)> evaluate, Func<double, double, double> capLength, bool constant)
{
    const double Tolerance = 1e-9;
    const int Budget = 32768;
    readonly record struct Sample(double Angle, double Length, double Slope);
    readonly List<IdlerSolution> roots = [];
    double minimum = double.PositiveInfinity, maximum = double.NegativeInfinity;
    int evaluations;
    bool unresolved;

    Sample Measure(double theta)
    {
        var (length, x, y) = evaluate(theta);
        ++evaluations;
        minimum = Math.Min(minimum, length);
        maximum = Math.Max(maximum, length);
        return new(theta, length, guide.Radius * (y * Math.Cos(theta) - x * Math.Sin(theta)));
    }

    public IdlerFit Solve()
    {
        var first = Measure(guide.Min);
        if (!constant)
            Scan(first, Measure(guide.Max), 0);
        IdlerFit Result(FitState state) => new(state, minimum, maximum, state == FitState.Solved ? roots.ToArray() : [], evaluations);
        if (unresolved)
            return Result(FitState.NotConverged);
        if (target < minimum - Tolerance || target > maximum + Tolerance)
            return Result(FitState.Unreachable);
        if (target <= floor + Tolerance)
            return Result(FitState.NoWrap);
        if (constant || maximum - minimum <= Tolerance)
            return Result(FitState.NonUnique);
        return Result(roots.Count == 0 ? FitState.NotConverged : FitState.Solved);
    }

    void Record(Sample point, int depth)
    {
        var candidate = new IdlerSolution(guide.Radius * point.Angle, point.Length - target, depth);
        if (Math.Abs(candidate.Residual) > Tolerance)
            return;
        // A grazing root can be reached from both sides. Retain one witness
        // if the intervening length is indistinguishable at solver tolerance.
        if (roots.Count > 0)
        {
            var last = roots[^1];
            double theta = Math.Clamp((last.Position / guide.Radius + point.Angle) / 2, guide.Min, guide.Max);
            if (Math.Abs(Measure(theta).Length - target) <= Tolerance &&
                Math.Abs(point.Angle - last.Position / guide.Radius) <= 1e-3)
            {
                if (Math.Abs(candidate.Residual) < Math.Abs(last.Residual))
                    roots[^1] = candidate;
                return;
            }
        }
        roots.Add(candidate);
    }

    void Scan(Sample a, Sample b, int depth)
    {
        if (unresolved)
            return;
        if (evaluations >= Budget || depth > 62)
        {
            unresolved = true;
            return;
        }
        double width = b.Angle - a.Angle, h = width / 2;
        double r = guide.Radius;
        // Monotonicity of the subgradient of L(theta) + R theta².
        if (a.Slope > 2 * r * width || b.Slope < -2 * r * width)
        {
            if (target > floor + Tolerance)
                Bracket(a, b, depth);
            return;
        }
        var mid = Measure(a.Angle + h);
        // The circular segment is contained in the triangle formed by its
        // endpoints and their tangent intersection. Convexity bounds the
        // perimeter throughout a flat (no wrap) interval by its vertex values.
        if (h < 1.5 && Math.Max(a.Length, b.Length) <= floor + Tolerance / 8 && mid.Length <= floor + Tolerance / 8)
        {
            evaluations++;
            if (capLength(mid.Angle, r / Math.Cos(h)) <= floor + Tolerance / 8)
                return;
        }
        double lower = Math.Max(floor, mid.Length - Math.Abs(mid.Slope) * h - r * h * h);
        double upper = Math.Max(a.Length, b.Length) + r * h * h;
        bool possible = target > floor + Tolerance && lower <= target + Tolerance && upper >= target - Tolerance;
        if (!possible && lower >= minimum - Tolerance / 4 && upper <= maximum + Tolerance / 4)
            return;
        if (upper - lower <= Tolerance / 4)
        {
            if (possible)
            {
                var best = Math.Abs(a.Length - target) < Math.Abs(b.Length - target) ? a : b;
                Record(Math.Abs(mid.Length - target) < Math.Abs(best.Length - target) ? mid : best, depth);
            }
            return;
        }
        Scan(a, mid, depth + 1);
        Scan(mid, b, depth + 1);
    }

    void Bracket(Sample a, Sample b, int depth)
    {
        if ((a.Length < target) == (b.Length < target))
        {
            Record(Math.Abs(a.Length - target) < Math.Abs(b.Length - target) ? a : b, depth);
            return;
        }
        for (int i = 0; i <= 62; i++)
        {
            var mid = Measure((a.Angle + b.Angle) / 2);
            if (Math.Abs(mid.Length - target) <= Tolerance && (b.Angle - a.Angle) * guide.Radius < 1e-10)
            {
                Record(mid, depth + i);
                return;
            }
            if ((a.Length < target) == (mid.Length < target))
                a = mid;
            else
                b = mid;
        }
        unresolved = true;
    }
}
