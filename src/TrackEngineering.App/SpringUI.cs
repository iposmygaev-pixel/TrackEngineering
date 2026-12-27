using Avalonia.Controls;
namespace TrackEngineering;

public partial class Workspace
{
    void SpringFields(Wheel w)
    {
        var lever = Lever.From(w);
        void Set(Coil? coil) => VM.Change(w with
        {
            Spring = coil
        });
        if (w.Spring is not { } s)
        {
            fields.Children.Add(B(T("+ Пружина (допущения)", "+ Coil (assumptions)"), () => Set(new(w.X, w.Y + .25, .8 * lever.Length, .3, 100000, .08))));
            return;
        }
        fields.Children.Add(Bar(B(s.Tension ? T("Растяжение", "Tension") : T("Сжатие", "Compression"), () => Set(s with { Tension = !s.Tension })), B(T("Снять", "Remove"), () => Set(null))));
        Field("Xs", s.X - VM.Data.Datum.X, x => Set(s with { X = x + VM.Data.Datum.X }));
        Field("Ys", s.Y - VM.Data.Datum.Y, x => Set(s with { Y = x + VM.Data.Datum.Y }));
        Field("r", s.Distance, x => Set(s with { Distance = x }));
        Field("l₀", s.Free, x => Set(s with { Free = x }));
        Field("l min", s.Minimum, x => Set(s with { Minimum = x }));
        Field("ks, N/mm", s.Rate, x => Set(s with { Rate = x }), Unit.NewtonPerMm);
        try
        {
            var a = Spring.At(lever, s, lever.Angle);
            fields.Children.Add(Label($"l = {1000 * a.Length:F2} mm   F = {a.Force:F1} N"));
            fields.Children.Add(Label($"P = {a.Load:F1} N   k = {a.Rate / 1000:F2} N/mm"));
            fields.Children.Add(Label($"dl/dy = {a.Ratio:F3}   U = {a.Energy:F2} J"));
            fields.Children.Add(Label($"b = {1000 * a.MomentArm:F2} mm"));
        }
        catch (Exception) { fields.Children.Add(Label(T("Проверьте длину и угол", "Check length and angle"))); }
    }
}
