namespace TrackEngineering;

public readonly record struct Point2(double X, double Y);
public record Arc(Wheel Wheel, double Radius, double From, double To)
{
    public double Sweep => To - From;
    public Point2 At(double t) => new(Wheel.X + Radius * Math.Cos(t), Wheel.Y + Radius * Math.Sin(t));
    public Point2 Start => At(From);
    public Point2 End => At(To);
}
public record Section(Arc Arc, Point2 Next)
{
    public double Straight => double.Hypot(Next.X - Arc.End.X, Next.Y - Arc.End.Y);
    public double Length => Arc.Radius * Arc.Sweep + Straight;
}
public static class Envelope
{
    // Winner of the support function may change only at pairwise ties.
    public static Section[] Wrap(Wheel[] wheels, double offset = 0)
    {
        if (wheels.Length == 0)
            return [];
        if (wheels.Any(w => !(w.Radius + offset > 0)))
            throw new ArgumentException(nameof(offset));
        var angles = new List<double> { 0, Math.Tau };
        for (int i = 0; i < wheels.Length; i++)
            for (int j = 0; j < i; j++)
            {
                var a = wheels[i];
                var b = wheels[j];
                double dx = b.X - a.X, dy = b.Y - a.Y, d = double.Hypot(dx, dy), delta = a.Radius - b.Radius;
                if (d <= Math.Abs(delta))
                    continue;
                double phi = Math.Atan2(dy, dx), alpha = Math.Acos(delta / d);
                angles.Add((phi + alpha + Math.Tau) % Math.Tau);
                angles.Add((phi - alpha + Math.Tau) % Math.Tau);
            }
        angles.Sort();
        var arcs = new List<Arc>();
        for (int i = 1; i < angles.Count; i++)
        {
            double a = angles[i - 1], b = angles[i], t = (a + b) / 2;
            if (a == b)
                continue;
            double x = Math.Cos(t), y = Math.Sin(t);
            var active = wheels.MaxBy(w => w.X * x + w.Y * y + w.Radius)!;
            if (arcs.Count > 0 && arcs[^1].Wheel == active)
                arcs[^1] = arcs[^1] with
                {
                    To = b
                };
            else
                arcs.Add(new(active, active.Radius + offset, a, b));
        }
        if (arcs.Count > 1 && arcs[0].Wheel == arcs[^1].Wheel)
        {
            arcs[0] = arcs[0] with
            {
                From = arcs[^1].From - Math.Tau
            };
            arcs.RemoveAt(arcs.Count - 1);
        }
        return arcs.Select((arc, i) => new Section(arc, arcs[(i + 1) % arcs.Count].Start)).ToArray();
    }
    public static IEnumerable<(Wheel, Wheel)> Overlaps(Wheel[] wheels)
    {
        for (int i = 0; i < wheels.Length; i++)
            for (int j = 0; j < i; j++)
            {
                var a = wheels[i];
                var b = wheels[j];
                if (double.Hypot(a.X - b.X, a.Y - b.Y) < a.Radius + b.Radius)
                    yield return (a, b);
            }
    }
}
