namespace TrackEngineering;

public enum Kind
{
    Road, Drive, Idler, Return
}
public record Mass(double Kg, double X, double Y, double Z = 0);
public record Arm(double X, double Y, double Min = 0, double Max = 40 * Math.PI / 180);
public record Coil(double X, double Y, double Distance, double Free, double Rate, double Minimum, bool Tension = false)
{
    [System.Text.Json.Serialization.JsonIgnore] public bool Valid => Distance > 0 && Rate > 0 && Free > 0 && Minimum >= 0 && Minimum < Free;
}
public record LinearGuide(double Min, double Max, double Direction, double Position = 0)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Valid => double.IsFinite(Direction) && double.IsFinite(Min) && double.IsFinite(Max)
        && Min < Max && Min <= Position && Position <= Max;
}
// Absolute angle from +X. Pivot is implicit in the current centre, angle and radius.
public record RotaryGuide(double Radius, double Min, double Max, double Angle)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Valid => double.IsFinite(Radius) && Radius > 0 && double.IsFinite(Min) && double.IsFinite(Max)
        && double.IsFinite(Min * Radius) && double.IsFinite(Max * Radius)
        && Min < Max && Max - Min <= Math.Tau && Min <= Angle && Angle <= Max;
    public XY Axis(Wheel w) => new(w.X - Radius * Math.Cos(Angle), w.Y - Radius * Math.Sin(Angle));
}
public record Wheel(Guid Id, Kind Kind, double X, double Y, double Radius, double K = 0,
    bool LockX = false, bool LockY = false, Arm? Pivot = null, double Width = .08, double? Kg = null, double? Inertia = null, string Material = "—", Coil? Spring = null, double OffsetZ = 0, LinearGuide? Guide = null, RotaryGuide? Rotary = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasGuide => Guide != null || Rotary != null;
    public Wheel Move(double x, double y) => this with { X = LockX ? X : x, Y = LockY ? Y : y };
}
public record Body(double X = -.3, double Length = 1.6, double Width = 1.15, double Height = .43, double Clearance = .19, double Mounts = .6);
public record Belt(double Gauge = .88, double Width = .25, double Pitch = .05, int Teeth = 10, int? Links = null, double Cord = .008, double Thickness = .016, double? FixedLength = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public double? Nominal => FixedLength ?? Links * Pitch;
}
public record Requirements(double Speed = 14 / 3.6, double WorkMin = 10 / 3.6, double WorkMax = 12 / 3.6, double Acceleration = 2,
    double Up = 35 * Math.PI / 180, double Down = 30 * Math.PI / 180, double Side = 20 * Math.PI / 180, double Wall = .2, double Gap = .2, double Safety = 1.5);
public record Model(Body Body, Belt Belt, Mass[] Masses, Wheel[] Wheels, Requirements Requirements, int Version = 3, string Kernel = "0.4", Wheel[]? RightWheels = null)
{
    public Specification Brief { get; init; } = new();
    public Vertex[]? Outline
    {
        get; init;
    }
    public Dimension[] Dimensions { get; init; } = [];
    public XY Datum
    {
        get; init;
    }
    public static Model NewLayout() => new(new(), new(), [new(500, .45, .35), new(0, .45, .7)], [], new());

    public static Model Demo()
    {
        // +X points aft. The vector from the fixed pivot to the wheel slopes down.
        const double armLength = .15, wheelY = .136, theta = -Math.PI / 9;
        var wheels = new List<Wheel>();
        foreach (var (x, k) in new[] { (0d, 80), (.333333333, 60), (.666666667, 60), (1d, 80) })
            wheels.Add(new(Guid.NewGuid(), Kind.Road, x, wheelY, .12, k * 1000,
                Pivot: new(x - armLength * Math.Cos(theta), wheelY - armLength * Math.Sin(theta), -2 * Math.PI / 9, 0)));
        wheels.Add(new(Guid.NewGuid(), Kind.Drive, -.2, .31, .08));
        wheels.Add(new(Guid.NewGuid(), Kind.Idler, 1.2, .31, .095));
        wheels.Add(new(Guid.NewGuid(), Kind.Return, .5, .34, .05));
        return new(new(), new(), [new(500, .45, .35), new(300, .45, .7)], wheels.ToArray(), new());
    }
    public void Validate()
    {
        if (Version != 3 || Body is null || Belt is null || Requirements is null || Masses is not { Length: > 0 }
           || Wheels is null || Wheels.Length > 256 || Masses.Any(m => m is null || m.Kg < 0) || !(Masses.Sum(m => m.Kg) > 0)
           || RightWheels is { Length: > 256 } || Wheels.Concat(RightWheels ?? []).Any(w => w is null || w.Id == Guid.Empty || !Enum.IsDefined(w.Kind) || w.Radius <= 0 || w.Width <= 0 || !double.IsFinite(w.OffsetZ) || w.K < 0 || w.Kg < 0 || w.Inertia < 0
               || w.HasGuide && (w.Pivot != null || w.Kind != Kind.Idler || w.Guide != null && w.Rotary != null)
               || w.Guide is { Valid: false } || w.Rotary is { Valid: false }
               || w.Spring != null && (w.Pivot == null || !w.Spring.Valid) || w.Pivot is { } p && (p.Min > p.Max || p.X == w.X && p.Y == w.Y))
           || Wheels.Concat(RightWheels ?? []).DistinctBy(w => w.Id).Count() != Wheels.Length + (RightWheels?.Length ?? 0)
           || Body.Mounts <= 0 || Requirements.Safety <= 0 || Requirements.Up < 0 || Requirements.Down < 0
           || Requirements.Up >= Math.PI / 2 || Requirements.Down >= Math.PI / 2 || Belt.Cord < 0 || Belt.Thickness < Belt.Cord || Belt.Pitch <= 0 || Belt.Links <= 0
           || Belt.FixedLength != null && Belt.Links != null || Belt.Nominal is double length && (!double.IsFinite(length) || length <= 0)
           || Belt.Width <= 0 || Belt.Gauge <= 0 || Belt.Teeth < 3 || Body.Length <= 0 || Body.Height <= 0 || Body.Width <= 0 || Body.Clearance < 0)
            throw new InvalidDataException("Проверьте параметры / Invalid model");
        if (Brief == null)
            throw new InvalidDataException("ТЗ / Specification");
        Brief.Validate(this);
        if (Outline != null)
            OutlineGeometry.Validate(Outline, Body);
        if (!Datum.Finite || Dimensions == null || Dimensions.Any(d => d == null || d.Id == Guid.Empty || d.Points.Any(p => p == null || p.Resolve(this) == null))
           || Dimensions.DistinctBy(d => d.Id).Count() != Dimensions.Length)
            throw new InvalidDataException("Размер / Dimension");
    }
}
