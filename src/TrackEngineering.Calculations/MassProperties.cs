namespace TrackEngineering;

public static class MassProperties
{
    public static Mass Centre(Mass[] parts)
    {
        double m = parts.Sum(p => p.Kg);
        if (!double.IsFinite(m) || m <= 0 || parts.Any(p => p.Kg < 0))
            throw new ArgumentException(nameof(parts));
        return new(m, parts.Sum(p => p.X * p.Kg) / m, parts.Sum(p => p.Y * p.Kg) / m, parts.Sum(p => p.Z * p.Kg) / m);
    }
}
