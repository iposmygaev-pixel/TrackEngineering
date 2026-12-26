using Avalonia.Controls;
using Avalonia.Input;
using System.Globalization;
namespace TrackEngineering;

public partial class Workspace
{
    void Field(string name, double value, Action<double> change, Unit u = Unit.Millimetre, bool locked = false)
    {
        var box = new TextBox { Text = value.In(u).ToString("G11"), IsReadOnly = locked, MinHeight = 26, CornerRadius = new(0) };
        box.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter)
                return;
            try
            {
                var x = double.Parse(box.Text!.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture).SI(u);
                if (!double.IsFinite(x) || Math.Abs(x) > 1e8)
                    throw new FormatException();
                change(x);
            }
            catch (Exception) { status.Text = T("Недопустимое значение", "Invalid value"); }
        };
        var g = new Grid { ColumnDefinitions = new("135,*"), Margin = new(0, 1, 7, 1) };
        Put(g, Label(name), 0, 0);
        Put(g, box, 1, 0);
        fields.Children.Add(g);
    }
    void Properties()
    {
        View.PreviewArm(null);
        fields.Children.Clear();
        var d = VM.Data;
        fields.Children.Add(Label(T("Enter — применить значение", "Enter to apply value")));
        if (VM.Current is { } w)
        {
            fields.Children.Add(Label(VM.Lang.WheelName((int)w.Kind)));
            Field("X", w.X, x => VM.Change(w with { X = x }), locked: w.LockX);
            Field("Y", w.Y, x => VM.Change(w with { Y = x }), locked: w.LockY);
            fields.Children.Add(Bar(B((w.LockX ? "✓ " : "") + T("Фикс. X", "Lock X"), () => VM.Change(w with { LockX = !w.LockX })), B((w.LockY ? "✓ " : "") + T("Фикс. Y", "Lock Y"), () => VM.Change(w with { LockY = !w.LockY }))));
            Field(T("Диаметр", "Diameter"), 2 * w.Radius, x => VM.Change(w with { Radius = x / 2 }));
            Field(T("Ширина", "Width"), w.Width, x => VM.Change(w with { Width = x }));
            Field("k, N/mm", w.K, x => VM.Change(w with { K = x }), Unit.NewtonPerMm);
            if (w.Pivot is { } a)
            {
                fields.Children.Add(Label(T("Балансир", "Arm")));
                Field("Xa", a.X, x => VM.Change(w with { Pivot = a with { X = x } }));
                Field("Ya", a.Y, x => VM.Change(w with { Pivot = a with { Y = x } }));
            }
            WheelFields(w);
            if (w.Pivot != null)
                SpringFields(w);
        }
        else
        {
            var b = d.Body;
            Field("X", b.X, x => VM.Apply(d with { Body = b with { X = x } }));
            Field(T("Длина", "Length"), b.Length, x => VM.Apply(d with { Body = b with { Length = x } }));
            Field(T("Высота", "Height"), b.Height, x => VM.Apply(d with { Body = b with { Height = x } }));
            Field(T("Клиренс", "Clearance"), b.Clearance, x => VM.Apply(d with { Body = b with { Clearance = x } }));
            foreach (var (i, m) in d.Masses.Index())
            {
                fields.Children.Add(Label(i == 0 ? T("Машина", "Vehicle") : T("Груз", "Payload")));
                void Set(Mass mass)
                {
                    var ms = d.Masses.ToArray();
                    ms[i] = mass;
                    VM.Apply(d with
                    {
                        Masses = ms
                    });
                }
                Field("m, kg", m.Kg, x => Set(m with { Kg = x }), Unit.Kilogram);
                Field("X", m.X, x => Set(m with { X = x }));
                Field("Y", m.Y, x => Set(m with { Y = x }));
                Field("Z", m.Z, x => Set(m with { Z = x }));
            }
            BeltFields();
        }
        fields.Children.Add(new TextBlock { Text = T("Допущения примера • размеры колёс, положение верхнего ряда, смещение корпуса и толщина ленты.", "Demo assumptions • wheel sizes, upper centres, body offset and belt thickness."), TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new(8) });
    }
    partial void WheelFields(Wheel w);
    partial void BeltFields();
}
