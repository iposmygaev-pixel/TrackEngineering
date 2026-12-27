namespace TrackEngineering;

public enum Unit
{
    Acceleration, Ratio, Millimetre, Metre, Kilogram, Newton, Kilonewton, NewtonPerMm, NewtonPerM, NewtonMetre, MPa, KPa, Degree, Rpm, Kmh, KW
}
public static class Units
{
    static double Scale(Unit u) => u switch
    {
        Unit.Millimetre => .001,
        Unit.Kilonewton or Unit.NewtonPerMm or Unit.KPa or Unit.KW => 1000,
        Unit.MPa => 1e6,
        Unit.Degree => Math.PI / 180,
        Unit.Rpm => Math.PI / 30,
        Unit.Kmh => 1 / 3.6,
        Unit.Acceleration or Unit.Ratio or Unit.Metre or Unit.Kilogram or Unit.Newton or Unit.NewtonPerM or Unit.NewtonMetre => 1,
        _ => throw new ArgumentOutOfRangeException(nameof(u))
    };
    public static double SI(this double value, Unit unit) => value * Scale(unit);
    public static double In(this double value, Unit unit) => value / Scale(unit);
}
