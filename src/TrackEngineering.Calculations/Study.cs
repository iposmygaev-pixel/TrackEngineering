namespace TrackEngineering;

public record CheckCase(double Angle, double Acceleration = 0);
public record CheckResult(Wheel[] Wheels, Equilibrium State, double Load, double EffectiveX, double FrontAngle, double RearAngle);
public record DesignInput(double Safety, double Incline, double Descent);
public record DesignResult(double FrontDistance, double RearDistance, double MinimumBase);
public static class Study
{
    public const double Gravity = 9.81;
    public static DesignResult Design(Mass centre, DesignInput input)
    {
        if (centre.Y <= 0 || input.Safety <= 0 || input.Incline < 0 || input.Descent < 0 || Math.Max(input.Incline, input.Descent) >= Math.PI / 2)
            throw new ArgumentException("α, K, Y");
        double front = input.Safety * centre.Y * Math.Tan(input.Descent), rear = input.Safety * centre.Y * Math.Tan(input.Incline);
        return new(front, rear, front + rear);
    }
    public static CheckResult Check(Model d, CheckCase test)
    {
        if (d.RightWheels != null)
            throw new ArgumentException("L ≠ R");
        var m = MassProperties.Centre(d.Masses);
        var wheels = d.Wheels.Where(w => w.Kind == Kind.Road).OrderBy(w => w.X).ToArray();
        if (Math.Abs(test.Angle) >= Math.PI / 2 || m.Y <= 0 || Math.Abs(m.Z) > 1e-10)
            throw new ArgumentException("α, Yc, Zc");
        if (wheels.Any(w => !TrackContact.InWidth(w, d.Belt)))
            throw new ArgumentException("Каток вне ширины ленты / Road wheel outside belt width");
        if (wheels.Length < 2 || wheels.Any(w => w.K <= 0))
            throw new ArgumentException("N ≥ 2, k > 0");
        if (wheels.Any(w => Math.Abs(w.Y - w.Radius - d.Belt.Thickness) > 1e-7) || d.Wheels.Any(w => TrackContact.InWidth(w, d.Belt) && w.Y - w.Radius < d.Belt.Thickness - 1e-7))
            throw new ArgumentException("Y − R ≠ t");
        var x = wheels.Select(w => w.X).ToArray();
        double g = Gravity * Math.Cos(test.Angle), load = m.Kg * g / 2;
        double q = m.X + m.Y * (Math.Tan(test.Angle) + test.Acceleration / g);
        var s = Statics.Balance(x, wheels.Select(w => w.K).ToArray(), load, q);
        return new(wheels, s, load, q, Math.Atan2(m.X - x.First(), m.Y), Math.Atan2(x.Last() - m.X, m.Y));
    }
}
