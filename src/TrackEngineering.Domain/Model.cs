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
public record Wheel(Guid Id, Kind Kind, double X, double Y, double Radius, double K = 0,
    bool LockX = false, bool LockY = false, Arm? Pivot = null, double Width = .08, double? Kg = null, double? Inertia = null, string Material = "—", Coil? Spring = null)
{
    public Wheel Move(double x, double y) => this with { X = LockX ? X : x, Y = LockY ? Y : y };
}
public record Body(double X = -.3, double Length = 1.6, double Width = 1.15, double Height = .43, double Clearance = .19, double Mounts = .6);
public record Belt(double Gauge = .88, double Width = .25, double Pitch = .05, int Teeth = 10, int? Links = null, double Cord = .008, double Thickness = .016);
public record Requirements(double Speed = 14 / 3.6, double WorkMin = 10 / 3.6, double WorkMax = 12 / 3.6, double Acceleration = 2,
    double Up = 35 * Math.PI / 180, double Down = 30 * Math.PI / 180, double Side = 20 * Math.PI / 180, double Wall = .2, double Gap = .2, double Safety = 1.5);
public record Model(Body Body, Belt Belt, Mass[] Masses, Wheel[] Wheels, Requirements Requirements, int Version = 1, string Kernel = "0.4")
{
    public static Model Demo()
    {
        var wheels = new List<Wheel>();
        foreach (var (x, k) in new[] { (0d, 80), (.333333333, 60), (.666666667, 60), (1d, 80) })
            wheels.Add(new(Guid.NewGuid(), Kind.Road, x, .136, .12, k * 1000, Pivot: new(x - .15 * Math.Cos(Math.PI / 9), .136 - .15 * Math.Sin(Math.PI / 9))));
        wheels.Add(new(Guid.NewGuid(), Kind.Drive, -.2, .31, .08));
        wheels.Add(new(Guid.NewGuid(), Kind.Idler, 1.2, .31, .095));
        wheels.Add(new(Guid.NewGuid(), Kind.Return, .5, .34, .05));
        return new(new(), new(), [new(500, .45, .35), new(300, .45, .7)], wheels.ToArray(), new());
    }
    public void Validate()
    {
        if (Version != 1 || Body is null || Belt is null || Requirements is null || Masses is not { Length: > 0 }
           || Wheels is null || Wheels.Length > 256 || Masses.Any(m => m is null || m.Kg < 0) || !(Masses.Sum(m => m.Kg) > 0)
           || Wheels.Any(w => w is null || w.Id == Guid.Empty || !Enum.IsDefined(w.Kind) || w.Radius <= 0 || w.Width <= 0 || w.K < 0 || w.Kg < 0 || w.Inertia < 0
               || w.Spring is { Valid: false } || w.Pivot is { } p && (p.Min > p.Max || p.X == w.X && p.Y == w.Y))
           || Wheels.DistinctBy(w => w.Id).Count() != Wheels.Length || Belt.Cord < 0 || Belt.Thickness < Belt.Cord || Belt.Pitch <= 0 || Belt.Links <= 0
           || Belt.Width <= 0 || Belt.Gauge <= 0 || Belt.Teeth < 3 || Body.Length <= 0 || Body.Height <= 0 || Body.Width <= 0 || Body.Clearance < 0)
            throw new InvalidDataException("Проверьте параметры / Invalid model");
    }
}
