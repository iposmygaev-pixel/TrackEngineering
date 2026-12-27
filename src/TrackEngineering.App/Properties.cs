using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Layout;
using System.Globalization;
namespace TrackEngineering;

public partial class Workspace
{
    void FieldTitle(string title, string icon)
    {
        var line = Bar(new Symbol(icon, SymbolColor(icon), 20), Caption(title, Ink, 15, true));
        line.Spacing = 8;
        line.Margin = new(10, 12, 8, 7);
        fields.Children.Add(line);
    }
    void GroupTitle(string title)
    {
        fields.Children.Add(new Border { Background = Band, Margin = new(0, 8, 0, 4), Padding = new(10, 5), Child = Caption(title, Muted, 12, true) });
    }
    void Hint(string text)
    {
        fields.Children.Add(new TextBlock { Text = text, Foreground = Muted, TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new(10, 6) });
    }
    void ValueRow(string name, string value, IBrush? color = null)
    {
        var g = new Grid { ColumnDefinitions = new("*,Auto"), Margin = new(10, 4) };
        Put(g, Caption(name, Muted), 0, 0);
        Put(g, Caption(value, color ?? Ink, 13, true), 1, 0);
        fields.Children.Add(g);
    }
    string Mm => T("мм", "mm");
    string UnitLabel(Unit unit) => unit switch
    {
        Unit.Millimetre => Mm,
        Unit.Kilogram => T("кг", "kg"),
        Unit.Degree => "°",
        Unit.NewtonPerMm => T("Н/мм", "N/mm"),
        _ => ""
    };
    void InputLine(string name, TextBox input, string unit, Action? toggle = null)
    {
        var row = new Grid { ColumnDefinitions = new("*,123,43"), Margin = new(10, 2, 2, 2) };
        input.BorderBrush = Rule;
        input.BorderThickness = new(1);
        input.Padding = new(6, 4);
        input.FontSize = 13;
        input.HorizontalContentAlignment = HorizontalAlignment.Right;
        input.Background = input.IsReadOnly ? Band : Surface;
        ToolTip.SetTip(input, T("Enter — применить", "Enter to apply"));
        var label = Caption(name, Ink);
        if (toggle == null)
            Put(row, label, 0, 0);
        else
        {
            var locked = input.IsReadOnly;
            var button = Small(locked ? "lock" : "unlock", locked ? T("Снять фиксацию", "Unlock") : T("Зафиксировать координату", "Lock coordinate"), toggle, locked ? Blue : Muted);
            button.Background = locked ? SelectColor : Brushes.Transparent;
            var line = Bar(button, label);
            line.Spacing = 6;
            Put(row, line, 0, 0);
        }
        Put(row, input, 1, 0);
        var suffix = Caption(unit, Muted, 11);
        suffix.Margin = new(5, 0, 0, 0);
        Put(row, suffix, 2, 0);
        fields.Children.Add(row);
    }
    void Field(string name, double value, Action<double> change, Unit u = Unit.Millimetre, bool locked = false, Action? toggle = null)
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
        InputLine(name, box, UnitLabel(u), toggle);
    }
    void TextField(string label, string? value, Action<string> commit, string unit = "")
    {
        var box = new TextBox { Text = value, Watermark = T("Нет данных", "No data"), MinHeight = 26, CornerRadius = new(0) };
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Execute(() => commit(box.Text?.Trim() ?? "")); };
        InputLine(label, box, unit);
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
        View.PreviewWheel(null);
        View.ShowGuide = section == Section.Guide;
        fields.Children.Clear();
        var d = VM.Data;
        if (VM.Tool == DraftTool.EditOutline)
        {
            FieldTitle(T("Вершины корпуса", "Body vertices"), "vertices");
            VertexProperties();
            return;
        }
        if (d.Datum != default)
            Hint(T("Координаты от локального нуля", "Local coordinates"));
        if (VM.Current is { } w)
        {
            FieldTitle(WheelTitle(w), WheelIcon(w));
            if (VM.Selected.Count > 1)
                Hint(T("Выделено", "Selected") + $"  {VM.Selected.Count}   •   " + T("свойства последнего", "last item shown"));
            Button Page(Section id, string title)
            {
                var tab = B(title, () => Navigate(id, w.Id, VM.Right));
                tab.Padding = new(8, 5);
                tab.Background = section == id ? SelectColor : Brushes.Transparent;
                tab.Foreground = section == id ? Blue : Muted;
                tab.BorderThickness = new(0, 0, 0, 2);
                tab.BorderBrush = section == id ? Blue : Brushes.Transparent;
                return tab;
            }
            if (w.Pivot != null)
            {
                var pages = Bar(Page(Section.Wheel, T("Колесо", "Wheel")), Page(Section.Arm, T("Балансир", "Arm")), Page(Section.Spring, T("Пружина", "Spring")));
                pages.Margin = new(6, 0);
                fields.Children.Add(pages);
            }
            else if (w.Kind == Kind.Idler)
            {
                var pages = Bar(Page(Section.Wheel, T("Колесо", "Wheel")), Page(Section.Guide, T("Натяжитель", "Tensioner")));
                pages.Margin = new(6, 0);
                fields.Children.Add(pages);
            }
            if (section == Section.Guide)
                GuideFields(w);
            else if (section == Section.Arm && w.Pivot is { } pivot)
            {
                bool free = !w.LockX && !w.LockY;
                if (!free && View.ArmDrag is ArmMode.Resize or ArmMode.Rotate)
                    View.ArmDrag = ArmMode.Free;
                var drag = new ComboBox
                {
                    Name = "ArmDragMode",
                    ItemsSource = new[]
                    {
                        new ComboBoxItem { Content = T("Каток · свободно", "Wheel · free") },
                        new ComboBoxItem { Content = T("Каток · поворот вокруг оси", "Wheel · rotate about pivot"), IsEnabled = free },
                        new ComboBoxItem { Content = T("Каток · изменить длину", "Wheel · resize arm"), IsEnabled = free },
                        new ComboBoxItem { Content = T("Перенести всю подвеску", "Move complete suspension"), IsEnabled = !w.LockX || !w.LockY }
                    },
                    SelectedIndex = (int)View.ArmDrag,
                    Margin = new(10, 4),
                    FontSize = 13,
                    HorizontalAlignment = HorizontalAlignment.Stretch
                };
                ToolTip.SetTip(drag, T("Тяните за каток. За оранжевую ось можно перемещать только ось.",
                    "Drag the wheel. Drag the orange pivot to move only the pivot."));
                drag.SelectionChanged += (_, _) =>
                {
                    if (drag.SelectedIndex >= 0)
                        View.ArmDrag = (ArmMode)drag.SelectedIndex;
                };
                fields.Children.Add(drag);
                GroupTitle(T("Неподвижная ось", "Fixed pivot"));
                Field("Xa", pivot.X - d.Datum.X, x => VM.Change(w with { Pivot = pivot with { X = x + d.Datum.X } }));
                Field("Ya", pivot.Y - d.Datum.Y, x => VM.Change(w with { Pivot = pivot with { Y = x + d.Datum.Y } }));
                ValueRow(T("От низа корпуса", "From lower bound"), $"{(pivot.Y - d.Body.Clearance) * 1000:+0.00;-0.00;0} {Mm}", pivot.Y < d.Body.Clearance ? Copper : Ink);
                WheelFields(w);
                var remove = B(T("Снять балансир", "Remove arm"), ArmToggle);
                remove.Background = Brushes.Transparent;
                remove.Foreground = SymbolColor("delete");
                remove.Margin = new(10, 0);
                fields.Children.Add(remove);
            }
            else if (section == Section.Spring)
            {
                GroupTitle(T("Упругий элемент", "Elastic element"));
                SpringFields(w);
            }
            else
            {
                GroupTitle(T("Положение центра", "Centre position"));
                Field("X", w.X - d.Datum.X, x => VM.Change(w with { X = x + d.Datum.X }), locked: w.LockX, toggle: () => VM.Change(w with { LockX = !w.LockX }));
                Field("Y", w.Y - d.Datum.Y, x => VM.Change(w with { Y = x + d.Datum.Y }), locked: w.LockY, toggle: () => VM.Change(w with { LockY = !w.LockY }));
                Field(T("ΔZ наружу", "ΔZ outward"), w.OffsetZ, x => VM.Change(w with { OffsetZ = x }));
                GroupTitle(T("Геометрия", "Geometry"));
                Field(T("Диаметр", "Diameter"), 2 * w.Radius, x => VM.Change(w with { Radius = x / 2 }));
                Field(T("Ширина", "Width"), w.Width, x => VM.Change(w with { Width = x }));
                Field(T("Жёсткость", "Stiffness"), w.K, x => VM.Change(w with { K = x }), Unit.NewtonPerMm);
                if (w.Pivot != null)
                {
                    var arm = Lever.From(w);
                    ValueRow(T("Балансир", "Arm"), $"{arm.Length * 1000:F1} {Mm}   /   {arm.Angle.In(Unit.Degree):F1}°", Copper);
                }
                else if (!w.HasGuide)
                    fields.Children.Add(B(T("Добавить балансир", "Add arm"), ArmToggle));
                GroupTitle(T("Конструкция", "Construction"));
                var kind = new ComboBox { ItemsSource = Enum.GetValues<Kind>().Select(k => VM.Lang.WheelName((int)k)).ToArray(), SelectedIndex = (int)w.Kind, Margin = new(10, 4), HorizontalAlignment = HorizontalAlignment.Stretch };
                kind.IsEnabled = !w.HasGuide;
                kind.SelectionChanged += (_, _) => { if (kind.SelectedIndex >= 0) Execute(() => VM.Change(w with { Kind = (Kind)kind.SelectedIndex })); };
                fields.Children.Add(kind);
                TextField(T("Масса", "Mass"), w.Kg?.ToString("G11"), x => VM.Change(w with { Kg = OptionalValue(x) }), T("кг", "kg"));
                TextField(T("Инерция J", "Inertia J"), w.Inertia?.ToString("G11"), x => VM.Change(w with { Inertia = OptionalValue(x) }), T("кг·м²", "kg·m²"));
                TextField(T("Бандаж", "Tread"), w.Material, x => VM.Change(w with { Material = x }));
            }
        }
        else if (section == Section.Loads)
            LoadingFields();
        else if (section == Section.Belt)
        {
            FieldTitle(T("Гусеничная лента", "Belt"), "track");
            BeltFields();
        }
        else if (section == Section.Body)
        {
            var b = d.Body;
            FieldTitle(T("Корпус", "Body"), "body");
            GroupTitle(T("Габариты", "Dimensions"));
            Field("X", b.X - d.Datum.X, x => VM.Apply(d with { Body = b with { X = x + d.Datum.X } }));
            Field(T("Длина", "Length"), b.Length, x => VM.Apply(d with { Body = b with { Length = x } }));
            Field(T("Ширина", "Width"), b.Width, x => VM.Apply(d with { Body = b with { Width = x } }));
            Field(T("Крепления", "Mount spacing"), b.Mounts, x => VM.Apply(d with { Body = b with { Mounts = x } }));
            Field(T("Колея", "Gauge"), d.Belt.Gauge, x => VM.Apply(d with { Belt = d.Belt with { Gauge = x } }));
            Field(T("Высота", "Height"), b.Height, x => VM.Apply(d with { Body = b with { Height = x } }));
            Field(T("Клиренс", "Clearance"), b.Clearance, x => VM.Apply(d with { Body = b with { Clearance = x } }));
            fields.Children.Add(B(T("Редактировать контур", "Edit outline"), () => { ribbon.SelectedIndex = 6; StartDrawing(DraftTool.EditOutline); }));
            var r = d.Requirements;
            GroupTitle(T("Устойчивость", "Stability"));
            Field("K", r.Safety, x => VM.Apply(d with { Requirements = r with { Safety = x } }), Unit.Ratio);
            Field("α ↑", r.Up, x => VM.Apply(d with { Requirements = r with { Up = x } }), Unit.Degree);
            Field("α ↓", r.Down, x => VM.Apply(d with { Requirements = r with { Down = x } }), Unit.Degree);
            if (VM.Path == null && !VM.IsDemo)
                Hint(T("Начальные размеры и массы шаблона — допущения.", "Initial dimensions and masses are assumptions."));
        }
        else
        {
            FieldTitle(T("Массы и центр масс", "Masses and CG"), "mass");
            foreach (var (i, m) in d.Masses.Select((item, index) => (index, item)))
            {
                GroupTitle(i == 0 ? T("Машина", "Vehicle") : i == 1 ? T("Груз", "Payload") : T("Компонент ", "Component ") + (i + 1));
                void Set(Mass mass)
                {
                    var ms = d.Masses.ToArray();
                    ms[i] = mass;
                    VM.Apply(d with
                    {
                        Masses = ms
                    });
                }
                Field(T("Масса", "Mass"), m.Kg, x => Set(m with { Kg = x }), Unit.Kilogram);
                Field("X", m.X - d.Datum.X, x => Set(m with { X = x + d.Datum.X }));
                Field("Y", m.Y - d.Datum.Y, x => Set(m with { Y = x + d.Datum.Y }));
                Field("Z", m.Z, x => Set(m with { Z = x }));
                if (i > 1)
                    fields.Children.Add(B(T("Удалить компонент", "Remove component"), () => VM.Apply(d with { Masses = d.Masses.Where((_, j) => j != i).ToArray() })));
            }
            fields.Children.Add(B(T("+ Компонент массы", "+ Mass component"), () => VM.Apply(d with { Masses = [.. d.Masses, new Mass(0, 0, 0)] })));
            fields.Children.Add(B(T("Варианты загрузки", "Load configurations"), () => Navigate(Section.Loads)));
        }
        Hint(T("Enter — применить значение", "Enter to apply a value"));
    }
    partial void WheelFields(Wheel w);
    partial void BeltFields();
}
