namespace TrackEngineering;

// The aggregate validates its own shape, including when a project is read without a UI.
public static class OutlineGeometry
{
    const double Tolerance = 1e-9;
    public static XY[] Rectangle(Body b) => [new(b.X,b.Clearance),new(b.X+b.Length,b.Clearance),
        new(b.X+b.Length,b.Clearance+b.Height),new(b.X,b.Clearance+b.Height)];
    public static XY[] Points(Model m) => m.Outline?.Select(v => v.Point).ToArray() ?? Rectangle(m.Body);
    public static Body Bounds(Body prior, Vertex[] vertices)
    {
        if (vertices.Length is < 3 or > 512 || vertices.Any(v => v is null || v.Id == Guid.Empty || !v.Point.Finite || v.Y < 0)
           || vertices.DistinctBy(v => v.Id).Count() != vertices.Length)
            throw new InvalidDataException("Контур • Outline: 3…512, Y ≥ 0");
        var minX = vertices.Min(v => v.X);
        var minY = vertices.Min(v => v.Y);
        return prior with
        {
            X = minX,
            Clearance = minY,
            Length = vertices.Max(v => v.X) - minX,
            Height = vertices.Max(v => v.Y) - minY
        };
    }

    public static Vertex[] Resize(Vertex[] shape, Body from, Body to) => shape.Select(v => v with
    {
        X = to.X + (v.X - from.X) * to.Length / from.Length,
        Y = to.Clearance + (v.Y - from.Clearance) * to.Height / from.Height
    }).ToArray();

    static double Turn(XY a, XY b, XY c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
    static bool Crosses(XY a, XY b, XY c, XY d)
    {
        static bool Gap(double a, double b, double c, double d) =>
            Math.Max(Math.Min(a, b), Math.Min(c, d)) > Math.Min(Math.Max(a, b), Math.Max(c, d)) + Tolerance;
        if (Gap(a.X, b.X, c.X, d.X) || Gap(a.Y, b.Y, c.Y, d.Y))
            return false;
        static int Sign(double d) => Math.Abs(d) < 1e-14 ? 0 : Math.Sign(d);
        return Sign(Turn(a, b, c)) * Sign(Turn(a, b, d)) <= 0 && Sign(Turn(c, d, a)) * Sign(Turn(c, d, b)) <= 0;
    }
    public static void Validate(Vertex[] shape, Body body)
    {
        var box = Bounds(body, shape);
        if (Math.Abs(body.Length - box.Length) > Tolerance || Math.Abs(body.Height - box.Height) > Tolerance ||
            Math.Abs(body.Clearance - box.Clearance) > Tolerance || Math.Abs(body.X - box.X) > Tolerance)
            throw new InvalidDataException("Габариты контура / Outline bounds");
        var n = shape.Length;
        XY P(int i) => shape[i % n].Point;
        for (int i = 0; i < n; i++)
        {
            var a = P(i);
            var b = P(i + 1);
            var c = P(i + 2);
            if (a.Distance(b) < Tolerance || Math.Abs(Turn(a, b, c)) < 1e-14 && (a.X - b.X) * (c.X - b.X) + (a.Y - b.Y) * (c.Y - b.Y) > 0)
                throw new InvalidDataException("Наложение рёбер / Overlapping edges");
            for (int j = i + 2; j < n; j++)
                if (!(i == 0 && j == n - 1) && Crosses(a, b, P(j), P(j + 1)))
                    throw new InvalidDataException("Самопересечение / Self-intersection");
        }
    }
}
