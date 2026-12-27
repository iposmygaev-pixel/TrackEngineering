namespace TrackEngineering;

// Optional inputs are absent until an engineer supplies them. The persisted values are SI.
public enum Input
{
    FrontOverhang, RearOverhang, MaxTrackLength, MaxTrackWidth, MaxTrackHeight,
    ObstacleSpeed, Deceleration, ReverseGrade, LogDiameter, Approach, Departure, Ramp, TurnRadius, PivotTurn,
    MaxPressure, LateralSafety, DynamicFactor, MaxOverload, MinReaction, StrengthSafety, SuspensionReserve,
    TensionerReserve, Adhesion, Resistance, Slip, Efficiency
}
public record Provenance(string Source, bool Assumed);
public record Loading(string Name, Mass[] Parts, double? UnsprungKg, Dictionary<string, Provenance> Sources);
public record Specification
{
    public Dictionary<Input, double> Values { get; init; } = new();
    public Dictionary<string, Provenance> Sources { get; init; } = new();
    public double? UnsprungKg
    {
        get; init;
    }
    public Loading[] Loadings { get; init; } = [];

    public static bool Accepts(Input input, double value)
    {
        if (!Enum.IsDefined(input) || !double.IsFinite(value) || value < 0)
            return false;
        return input switch
        {
            Input.PivotTurn => value is 0 or 1,
            Input.Efficiency => value > 0 && value <= 1,
            Input.Slip => value <= 1,
            Input.ReverseGrade or Input.Approach or Input.Departure => value < Math.PI / 2,
            Input.Ramp => value < Math.PI,
            Input.MaxOverload => value >= 1,
            Input.MaxTrackLength or Input.MaxTrackWidth or Input.MaxTrackHeight or Input.MaxPressure or Input.LateralSafety or Input.DynamicFactor or Input.StrengthSafety or Input.SuspensionReserve or Input.TensionerReserve => value > 0,
            _ => true
        };
    }

    public static bool ValidLoading(Mass[] parts, double? unsprung)
    {
        if (parts is not { Length: > 0 } || parts.Any(m => m == null || !double.IsFinite(m.Kg) || m.Kg < 0 ||
            !double.IsFinite(m.X) || !double.IsFinite(m.Y) || !double.IsFinite(m.Z)))
            return false;
        var total = parts.Sum(m => m.Kg);
        return double.IsFinite(total) && total > 0 && (unsprung == null || unsprung >= 0 && unsprung <= total);
    }
    public void Validate(Model m)
    {
        static bool ValidSources(Dictionary<string, Provenance> sources) => sources != null && sources.All(p => p.Value != null && !string.IsNullOrWhiteSpace(p.Value.Source));
        var r = m.Requirements;
        if (!ValidLoading(m.Masses, UnsprungKg) || Values == null || !ValidSources(Sources) || Loadings == null ||
           Loadings.Any(l => l == null || string.IsNullOrWhiteSpace(l.Name) || !ValidLoading(l.Parts, l.UnsprungKg) || !ValidSources(l.Sources)) ||
           Loadings.DistinctBy(l => l.Name, StringComparer.OrdinalIgnoreCase).Count() != Loadings.Length ||
           Values.Any(p => !Accepts(p.Key, p.Value)) ||
           new[] { r.Speed, r.WorkMin, r.WorkMax, r.Acceleration, r.Up, r.Down, r.Side, r.Wall, r.Gap, r.Safety }.Any(x => !double.IsFinite(x) || x < 0)
           || r.Side >= Math.PI / 2 || r.WorkMin > r.WorkMax || r.WorkMax > r.Speed)
            throw new InvalidDataException("Проверьте ТЗ, массы и диапазон скоростей / Check specification, masses and speed range");
    }
}
