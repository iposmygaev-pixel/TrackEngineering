using System.Globalization;
namespace TrackEngineering;

public sealed record InputRow(int Section, string Key, string Symbol, string Label, string UnitName, string Range,
    string Initial, Provenance Source, Action<string, Provenance>? Write);

public sealed class BriefDraft
{
    readonly Model original;
    readonly Language lang;
    Model model;
    readonly List<InputRow> rows = [];
    public IReadOnlyList<InputRow> Rows => rows;
    public BriefDraft(Model data, Language language)
    {
        original = data;
        lang = language;
        model = data with
        {
            Masses = data.Masses.ToArray(),
            Brief = data.Brief with
            {
                Sources = new(data.Brief.Sources),
                Values = new(data.Brief.Values)
            }
        };
        MassRows();
        Dimensions();
        Operation();
        AdditionalInputs();
    }
    string T(string ru, string en) => lang.T(ru, en);
    public Model Build()
    {
        var result = model;
        if (original.Outline != null && original.Body != result.Body)
            result = result with
            {
                Outline = OutlineGeometry.Resize(original.Outline, original.Body, result.Body)
            };
        result.Validate();
        return result;
    }
    void Row(int group, string key, string symbol, string text, Unit unit, double? value, Action<double>? set,
        string range = "≥ 0", bool optional = false, Action? clear = null, Func<double, bool>? valid = null)
    {
        string unitName = unit switch
        {
            Unit.Kilogram => "kg",
            Unit.Millimetre => "mm",
            Unit.Kmh => "km/h",
            Unit.Degree => "°",
            Unit.KPa => "kPa",
            Unit.Acceleration => "m/s²",
            Unit.Newton => "N",
            _ => "—"
        };
        var initial = value?.In(unit).ToString("G15") ?? "";
        var source = original.Brief.Sources.GetValueOrDefault(key) ?? (set == null ? new("§13.1", false) :
            value == null ? new(T("Инженер", "Engineer"), false) : new(T("Исходная модель", "Input model"), true));
        void Write(string input, Provenance metadata)
        {
            if (optional && string.IsNullOrWhiteSpace(input))
            {
                clear!();
                model.Brief.Sources.Remove(key);
                return;
            }
            if (!double.TryParse(input.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                throw new FormatException(symbol + " • " + range);
            var si = input == initial && value.HasValue ? value.Value : number.SI(unit);
            if (!double.IsFinite(si) || valid != null && !valid(si) || string.IsNullOrWhiteSpace(metadata.Source))
                throw new InvalidDataException(symbol + " • " + range);
            set!(si);
            model.Brief.Sources[key] = metadata;
        }
        rows.Add(new(group, key, symbol, text, unitName, range, initial, source, set == null ? null : Write));
    }
    void MassRows()
    {
        foreach (var (part, i) in original.Masses.Select((p, i) => (p, i)))
        {
            string title = i switch
            {
                0 => T("Машина", "Vehicle"),
                1 => T("Полезная нагрузка", "Payload"),
                _ => T("Компонент ", "Component ") + (i + 1)
            };
            string key = $"mass.{i}.";
            Row(0, key + "m", "m" + (i + 1), title, Unit.Kilogram, part.Kg, x => model.Masses[i] = model.Masses[i] with { Kg = x });
            Row(0, key + "x", "X" + (i + 1), title + " • X", Unit.Millimetre, part.X, x => model.Masses[i] = model.Masses[i] with { X = x }, "ℝ");
            Row(0, key + "y", "Y" + (i + 1), title + " • Y", Unit.Millimetre, part.Y, x => model.Masses[i] = model.Masses[i] with { Y = x }, "ℝ");
            Row(0, key + "z", "Z" + (i + 1), title + " • Z", Unit.Millimetre, part.Z, x => model.Masses[i] = model.Masses[i] with { Z = x }, "ℝ");
        }
        var m = MassProperties.Centre(original.Masses);
        Row(0, "mass.unsprung", "mu", T("Неподрессоренная часть", "Unsprung portion"), Unit.Kilogram, original.Brief.UnsprungKg,
            x => model = model with { Brief = model.Brief with { UnsprungKg = x } }, "0 … M", true, () => model = model with { Brief = model.Brief with { UnsprungKg = null } });
        Row(4, "M", "M", T("Общая масса", "Total mass"), Unit.Kilogram, m.Kg, null, "> 0");
        Row(4, "ms", "ms", T("Подрессоренная масса", "Sprung mass"), Unit.Kilogram, m.Kg - original.Brief.UnsprungKg, null, "0 … M");
        Row(4, "Xc", "Xc", T("Центр масс • X", "Centre of mass • X"), Unit.Millimetre, m.X, null, "ℝ");
        Row(4, "Yc", "Yc", T("Центр масс • Y", "Centre of mass • Y"), Unit.Millimetre, m.Y, null, "ℝ");
        Row(4, "Zc", "Zc", T("Центр масс • Z", "Centre of mass • Z"), Unit.Millimetre, m.Z, null, "ℝ");
    }
    void Dimensions()
    {
        void BodyValue(string id, string label, double value, Func<Body, double, Body> set, string range = "> 0") =>
            Row(1, id, id, label, Unit.Millimetre, value, v => model = model with { Body = set(model.Body, v) }, range);
        var b = original.Body;
        BodyValue("X0", T("Начало корпуса", "Body origin"), b.X, (o, v) => o with { X = v }, "ℝ");
        BodyValue("L", T("Длина корпуса", "Body length"), b.Length, (o, v) => o with { Length = v });
        BodyValue("B", T("Ширина корпуса", "Body width"), b.Width, (o, v) => o with { Width = v });
        BodyValue("H", T("Высота корпуса", "Body height"), b.Height, (o, v) => o with { Height = v });
        BodyValue("h", T("Дорожный просвет", "Clearance"), b.Clearance, (o, v) => o with { Clearance = v }, "≥ 0");
        BodyValue("Ba", T("Расстояние между креплениями", "Mount spacing"), b.Mounts, (o, v) => o with { Mounts = v });
        Row(1, "G", "G", T("Колея", "Gauge"), Unit.Millimetre, original.Belt.Gauge, v => model = model with { Belt = model.Belt with { Gauge = v } }, "> 0");
        Row(1, "b", "b", T("Ширина ленты", "Belt width"), Unit.Millimetre, original.Belt.Width, v => model = model with { Belt = model.Belt with { Width = v } }, "> 0");
        Row(1, "t", "t", T("Шаг ленты", "Belt pitch"), Unit.Millimetre, original.Belt.Pitch, v => model = model with { Belt = model.Belt with { Pitch = v } }, "> 0");
        Row(1, "z", "z", T("Число зубьев", "Sprocket teeth"), Unit.Ratio, original.Belt.Teeth, v => model = model with { Belt = model.Belt with { Teeth = checked((int)v) } }, "ℕ ≥ 3", valid: v => v >= 3 && v == Math.Truncate(v));
    }
    void Operation()
    {
        void Field(string id, string label, Unit unit, double value, Func<Requirements, double, Requirements> set, string range = "≥ 0", int section = 2) =>
            Row(section, id, id, label, unit, value, v => model = model with { Requirements = set(model.Requirements, v) }, range);
        var r = original.Requirements;
        Field("vmax", T("Максимальная скорость", "Maximum speed"), Unit.Kmh, r.Speed, (o, v) => o with { Speed = v }, "≥ v2");
        Field("v1", T("Рабочая скорость, минимум", "Min working speed"), Unit.Kmh, r.WorkMin, (o, v) => o with { WorkMin = v }, "0 … v2");
        Field("v2", T("Рабочая скорость, максимум", "Max working speed"), Unit.Kmh, r.WorkMax, (o, v) => o with { WorkMax = v }, "v1 … vmax");
        Field("a", T("Ускорение", "Acceleration"), Unit.Acceleration, r.Acceleration, (o, v) => o with { Acceleration = v });
        Field("α", T("Подъём вперёд", "Forward grade"), Unit.Degree, r.Up, (o, v) => o with { Up = v }, "[0, 90)");
        Field("β", T("Спуск", "Descent"), Unit.Degree, r.Down, (o, v) => o with { Down = v }, "[0, 90)");
        Field("γ", T("Косогор", "Side slope"), Unit.Degree, r.Side, (o, v) => o with { Side = v }, "[0, 90)");
        Field("hw", T("Высота стенки", "Step height"), Unit.Millimetre, r.Wall, (o, v) => o with { Wall = v });
        Field("wg", T("Ширина рва", "Gap width"), Unit.Millimetre, r.Gap, (o, v) => o with { Gap = v });
        Field("Kx", T("Запас продольной устойчивости", "Longitudinal stability margin"), Unit.Ratio, r.Safety, (o, v) => o with { Safety = v }, "> 0", 3);
    }
    void AdditionalInputs()
    {
        void Add(Input key, int group, string symbol, string ru, string en, Unit unit = Unit.Ratio, string range = "≥ 0")
        {
            Row(group, key.ToString(), symbol, T(ru, en), unit, original.Brief.Values.TryGetValue(key, out var v) ? v : null,
                x => model.Brief.Values[key] = x, range, true, () => model.Brief.Values.Remove(key), x => Specification.Accepts(key, x));
        }
        Add(Input.FrontOverhang, 1, "Lf", "Передний свес", "Front overhang", Unit.Millimetre);
        Add(Input.RearOverhang, 1, "Lr", "Задний свес", "Rear overhang", Unit.Millimetre);
        Add(Input.MaxTrackLength, 1, "Llim", "Предел длины движителя", "Track length limit", Unit.Millimetre, "> 0");
        Add(Input.MaxTrackWidth, 1, "Blim", "Предел ширины движителя", "Track width limit", Unit.Millimetre, "> 0");
        Add(Input.MaxTrackHeight, 1, "Hlim", "Предел высоты движителя", "Track height limit", Unit.Millimetre, "> 0");
        Add(Input.ObstacleSpeed, 2, "vo", "Скорость на препятствии", "Obstacle speed", Unit.Kmh);
        Add(Input.Deceleration, 2, "ab", "Замедление по модулю", "Deceleration magnitude", Unit.Acceleration);
        Add(Input.ReverseGrade, 2, "αr", "Подъём задним ходом", "Reverse grade", Unit.Degree, "[0, 90)");
        Add(Input.LogDiameter, 2, "Dlog", "Диаметр бревна", "Log diameter", Unit.Millimetre);
        Add(Input.Approach, 2, "α1", "Угол въезда", "Approach angle", Unit.Degree, "[0, 90)");
        Add(Input.Departure, 2, "α2", "Угол съезда", "Departure angle", Unit.Degree, "[0, 90)");
        Add(Input.Ramp, 2, "α3", "Угол перелома", "Breakover angle", Unit.Degree, "[0, 180)");
        Add(Input.TurnRadius, 2, "Rmin", "Минимальный радиус поворота", "Min turn radius", Unit.Millimetre);
        Add(Input.PivotTurn, 2, "R0", "Разворот на месте", "Pivot turn", Unit.Ratio, T("0 нет / 1 да", "0 no / 1 yes"));
        Add(Input.MaxPressure, 2, "pmax", "Давление на грунт, предел", "Ground pressure limit", Unit.KPa, "> 0");
        Add(Input.LateralSafety, 3, "Kz", "Запас поперечной устойчивости", "Lateral stability margin", Unit.Ratio, "> 0");
        Add(Input.DynamicFactor, 3, "Kd", "Коэффициент динамичности", "Dynamic factor", Unit.Ratio, "> 0");
        Add(Input.MaxOverload, 3, "βmax", "Допустимая перегрузка катков", "Roller overload limit", Unit.Ratio, "≥ 1");
        Add(Input.MinReaction, 3, "Pmin", "Минимальная реакция катка", "Minimum roller reaction", Unit.Newton);
        Add(Input.StrengthSafety, 3, "Ks", "Запас прочности", "Strength factor", Unit.Ratio, "> 0");
        Add(Input.SuspensionReserve, 3, "Kf", "Запас хода подвески", "Travel reserve", Unit.Ratio, "> 0");
        Add(Input.TensionerReserve, 3, "Kt", "Запас хода натяжителя", "Tensioner reserve", Unit.Ratio, "> 0");
        Add(Input.Adhesion, 3, "μ", "Сцепление", "Adhesion");
        Add(Input.Resistance, 3, "f", "Сопротивление движению", "Rolling resistance");
        Add(Input.Slip, 3, "s", "Буксование", "Slip", Unit.Ratio, "[0, 1]");
        Add(Input.Efficiency, 3, "η", "КПД трансмиссии", "Transmission efficiency", Unit.Ratio, "(0, 1]");
    }
}
