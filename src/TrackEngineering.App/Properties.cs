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
    void TextField(string label, string? value, Action<string> commit)
    {
        var box = new TextBox { Text = value, Watermark = T("Не задано", "Unspecified"), MinHeight = 26, CornerRadius = new(0) };
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Execute(() => commit(box.Text?.Trim() ?? "")); };
        var row = new Grid { ColumnDefinitions = new("135,*"), Margin = new(0, 1, 7, 1) };
        Put(row, Label(label), 0, 0);
        Put(row, box, 1, 0);
        fields.Children.Add(row);
    }
    static double? OptionalValue(string input)
    {
        if (string.IsNullOrEmpty(input))
            return null;
        var value = double.Parse(input.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture);
        if (!double.IsFinite(value) || value < 0)
            throw new FormatException("≥ 0");
        return value;
    }
    void Properties()
    {
        View.PreviewArm(null);
        fields.Children.Clear();
        var d = VM.Data;
        fields.Children.Add(Label(T("Enter — применить значение", "Enter to apply value")));
        if (VM.Tool == DraftTool.EditOutline)
        {
            VertexProperties();
            return;
        }
        if (d.Datum != default)
            fields.Children.Add(Label(T("Локальные X, Y", "Local X, Y")));
        if (VM.Current is { } w)
        {
            if (VM.Selected.Count > 1)
                fields.Children.Add(Label(T("Выделено", "Selected") + $"   {VM.Selected.Count}   •   " + T("свойства последнего", "last item shown")));
            var kind = new ComboBox { ItemsSource = Enum.GetValues<Kind>().Select(k => VM.Lang.WheelName((int)k)).ToArray(), SelectedIndex = (int)w.Kind, Margin = new(6, 2) };
            kind.SelectionChanged += (_, _) => { if (kind.SelectedIndex >= 0) Execute(() => VM.Change(w with { Kind = (Kind)kind.SelectedIndex })); };
            fields.Children.Add(kind);
            Field("X", w.X - d.Datum.X, x => VM.Change(w with { X = x + d.Datum.X }), locked: w.LockX);
            Field("Y", w.Y - d.Datum.Y, x => VM.Change(w with { Y = x + d.Datum.Y }), locked: w.LockY);
            fields.Children.Add(Bar(B((w.LockX ? "✓ " : "") + T("Фикс. X", "Lock X"), () => VM.Change(w with { LockX = !w.LockX })), B((w.LockY ? "✓ " : "") + T("Фикс. Y", "Lock Y"), () => VM.Change(w with { LockY = !w.LockY }))));
            Field(T("Диаметр", "Diameter"), 2 * w.Radius, x => VM.Change(w with { Radius = x / 2 }));
            Field(T("Ширина", "Width"), w.Width, x => VM.Change(w with { Width = x }));
            Field("k, N/mm", w.K, x => VM.Change(w with { K = x }), Unit.NewtonPerMm);
            if (w.Pivot is { } a)
            {
                fields.Children.Add(Label(T("Балансир", "Arm")));
                Field("Xa", a.X - d.Datum.X, x => VM.Change(w with { Pivot = a with { X = x + d.Datum.X } }));
                Field("Ya", a.Y - d.Datum.Y, x => VM.Change(w with { Pivot = a with { Y = x + d.Datum.Y } }));
            }
            TextField("m, kg", w.Kg?.ToString("G11"), x => VM.Change(w with { Kg = OptionalValue(x) }));
            TextField("J, kg·m²", w.Inertia?.ToString("G11"), x => VM.Change(w with { Inertia = OptionalValue(x) }));
            TextField(T("Бандаж", "Tread"), w.Material, x => VM.Change(w with { Material = x }));
            WheelFields(w);
            if (w.Pivot != null)
                SpringFields(w);
        }
        else
        {
            var b = d.Body;
            if (VM.Path == null && !VM.IsDemo)
                fields.Children.Add(new TextBlock { Text = T("Шаблон • начальные размеры и массы приняты как допущения.", "Template • initial dimensions and masses are assumptions."), TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new(7, 3) });
            fields.Children.Add(Label(T("Корпус", "Body")));
            Field("X", b.X - d.Datum.X, x => VM.Apply(d with { Body = b with { X = x + d.Datum.X } }));
            Field(T("Длина", "Length"), b.Length, x => VM.Apply(d with { Body = b with { Length = x } }));
            Field(T("Ширина", "Width"), b.Width, x => VM.Apply(d with { Body = b with { Width = x } }));
            Field(T("Крепления", "Mount spacing"), b.Mounts, x => VM.Apply(d with { Body = b with { Mounts = x } }));
            Field(T("Колея", "Gauge"), d.Belt.Gauge, x => VM.Apply(d with { Belt = d.Belt with { Gauge = x } }));
            Field(T("Высота", "Height"), b.Height, x => VM.Apply(d with { Body = b with { Height = x } }));
            Field(T("Клиренс", "Clearance"), b.Clearance, x => VM.Apply(d with { Body = b with { Clearance = x } }));
            foreach (var (i, m) in d.Masses.Select((item, index) => (index, item)))
            {
                fields.Children.Add(Label(i == 0 ? T("Машина", "Vehicle") : i == 1 ? T("Груз", "Payload") : T("Компонент ", "Component ") + (i + 1)));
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
                Field("X", m.X - d.Datum.X, x => Set(m with { X = x + d.Datum.X }));
                Field("Y", m.Y - d.Datum.Y, x => Set(m with { Y = x + d.Datum.Y }));
                Field("Z", m.Z, x => Set(m with { Z = x }));
                if (i > 1)
                    fields.Children.Add(B(T("Удалить компонент", "Remove component"), () => VM.Apply(d with { Masses = d.Masses.Where((_, j) => j != i).ToArray() })));
            }
            fields.Children.Add(B(T("+ Компонент массы", "+ Mass component"), () => VM.Apply(d with { Masses = [.. d.Masses, new Mass(0, 0, 0)] })));
            LoadingFields();
            BeltFields();
        }
        fields.Children.Add(new TextBlock { Text = T("Допущения примера • размеры колёс, положение верхнего ряда, смещение корпуса и толщина ленты.", "Demo assumptions • wheel sizes, upper centres, body offset and belt thickness."), TextWrapping = Avalonia.Media.TextWrapping.Wrap, Margin = new(8) });
    }
    partial void WheelFields(Wheel w);
    partial void BeltFields();
}
