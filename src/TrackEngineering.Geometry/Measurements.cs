namespace TrackEngineering;

public static class Measurements
{
    // Null represents missing references or an undefined angle after moving a part.
    public static double? Value(Model model, Dimension dimension)
    {
        if (dimension.A.Resolve(model) is not { } a || dimension.B.Resolve(model) is not { } b)
            return null;
        if (dimension.C == null)
            return a.Distance(b);
        if (dimension.C.Resolve(model) is not { } c || a.Distance(b) < 1e-12 || c.Distance(b) < 1e-12)
            return null;
        var u = new XY(a.X - b.X, a.Y - b.Y);
        var v = new XY(c.X - b.X, c.Y - b.Y);
        return Math.Atan2(Math.Abs(u.X * v.Y - u.Y * v.X), u.X * v.X + u.Y * v.Y);
    }
}
