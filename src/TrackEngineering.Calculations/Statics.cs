namespace TrackEngineering;

public record CalculationTrace(string Formula, string Inputs, double Result, string Unit, string Source);
public record Equilibrium(double[] Forces, double Slope, double Settlement, double ForceResidual, double MomentResidual,
    int Iterations, CalculationTrace[] Trace)
{
    public double? Beta => Forces.Min() > 0 ? Forces.Max() / Forces.Min() : null;
}
public static class Statics
{
    public static Equilibrium Balance(double[] x, double[] k, double load, double q)
    {
        if (x.Length < 2 || k.Length != x.Length || x.Any(v => !double.IsFinite(v)) || k.Any(v => !double.IsFinite(v) || v <= 0)
           || !double.IsFinite(q) || !double.IsFinite(load) || load <= 0)
            throw new ArgumentException("SI");
        double min = x.Min(), span = x.Max() - min;
        if (span <= 0 || !double.IsFinite(span))
            throw new ArgumentException("ΔX = 0");
        if (q <= min || q >= x.Max())
            throw new InvalidOperationException("q ∉ (Xmin, Xmax)");
        var u = x.Select(t => (t - q) / span).ToArray();
        var active = x.Select(_ => true).ToArray();
        var log = new List<CalculationTrace>();
        for (int iter = 1; iter <= x.Length * 2; iter++)
        {
            double a = 0, b = 0;
            for (int i = 0; i < x.Length; i++)
                if (active[i])
                {
                    a += k[i];
                    b += k[i] * u[i];
                }
            double mean = b / a, j = 0;
            for (int i = 0; i < x.Length; i++)
                if (active[i])
                    j += k[i] * Math.Pow(u[i] - mean, 2);
            if (!(j > 0))
                throw new InvalidOperationException("J = 0");
            double slope = -load * mean / j, h = load / a;
            var raw = u.Select(t => h + slope * (t - mean)).ToArray();
            log.Add(new("c = −Q ū / (J L)", $"#{iter}   Q={load:G9}   ū={mean:G9}   J={j:G9}   L={span:G9}", slope / span, "1", "§13.5"));
            var next = raw.Select(v => v > 0).ToArray();
            if (!next.SequenceEqual(active))
            {
                active = next;
                continue;
            }
            var forces = raw.Select((v, i) => k[i] * Math.Max(v, 0)).ToArray();
            double df = forces.Sum() - load, dm = forces.Select((f, i) => f * (x[i] - q)).Sum();
            if (!(Math.Abs(df) <= load * 1e-9 && Math.Abs(dm) <= load * span * 1e-9))
                break;
            for (int i = 0; i < x.Length; i++)
                log.Add(new("P = k max(0, Q/A + c L (u − ū))", $"P{i + 1}   k={k[i]:G9}   Q/A={h:G9}   cL={slope:G9}   u−ū={u[i] - mean:G9}", forces[i], "N", "§13.5"));
            return new(forces, slope / span, h - slope * mean, df, dm, iter, log.ToArray());
        }
        throw new ArithmeticException("ΣP, ΣM");
    }
}
