using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
namespace TrackEngineering;

public partial class Workspace
{
    enum Report
    {
        Overview, Wrap, Study, Dimensions, Warnings, Clearances, Contacts
    }
    Report report;
    readonly StackPanel reportTabs = new() { Orientation = Orientation.Horizontal };
    readonly StackPanel studyRows = new();
    int dimensionCount;
    bool expandedReport;
    void ShowOutput(Report next)
    {
        if (main.RowDefinitions[2].Height.Value == 0)
            Toggle(-1);
        var panel = main.RowDefinitions[2];
        if (next is Report.Clearances or Report.Wrap or Report.Contacts)
        {
            if (Bounds.Height >= 760 && panel.Height.Value == 136)
            {
                panel.Height = new(250);
                expandedReport = true;
            }
        }
        else
        {
            if (expandedReport && panel.Height.Value == 250)
                panel.Height = new(136);
            expandedReport = false;
        }
        report = next;
        Refresh();
    }
    void RenderOutput()
    {
        var d = VM.Data;
        var ws = VM.Wheels;
        var path = Envelope.Wrap(ws.Where(w => TrackContact.InWidth(w, d.Belt)).ToArray(), d.Belt.Cord);
        var contacts = ws.Select(w => TrackContact.Find(w, d.Belt, path)).ToArray();
        var length = path.Sum(s => s.Length);
        View.Highlight = null;
        View.ShowContacts = report == Report.Contacts;
        View.ShowSections = report == Report.Wrap;
        var pairs = Clearance.Check(d, VM.Right).ToArray();
        var warnings = new List<string>();
        for (int i = 0; i < ws.Length; i++)
        {
            if (contacts[i].Kind == TrackContactKind.OutsideWidth)
                warnings.Add(WheelTitle(ws[i]) + T(" вне ширины ленты", " outside belt width"));
            else if (contacts[i].Kind == TrackContactKind.Gap)
                warnings.Add(WheelTitle(ws[i]) + T(" без контакта с натянутой лентой", " clear of taut belt") + $"   {contacts[i].Gap * 1000:F3} {Mm}");
        }
        foreach (var pair in pairs)
        {
            if (pair.Current.State != ContactState.Clear)
                warnings.Add(PairName(pair) + "   " + Contact(pair.Current) + T(" сейчас", " now"));
            else if (pair.Minimum.State != ContactState.Clear)
                warnings.Add(PairName(pair) + "   " + Contact(pair.Minimum) + T(" за ход — см. «Зазоры»", " over travel — see Clearances"));
        }
        foreach (var w in ws.Where(w => w.Pivot != null))
        {
            var arm = Lever.From(w);
            if (arm.Angle < arm.Axis.Min || arm.Angle > arm.Axis.Max)
                warnings.Add(WheelTitle(w) + "   " + T("Угол за пределами хода", "Angle outside range"));
        }
        var dims = d.Dimensions.Count(x => x.Visible(ws));
        if (dims > dimensionCount)
            report = Report.Dimensions;
        dimensionCount = dims;
        output.Children.Clear();
        studyRows.Children.Clear();
        Solve();
        reportTabs.Children.Clear();
        reportTabs.Background = Band;
        void Tab(Report page, string icon, string text)
        {
            var active = report == page;
            var button = B(text, () => ShowOutput(page));
            button.Height = 32;
            button.Padding = new(12, 3);
            button.Background = active ? Surface : Brushes.Transparent;
            button.BorderThickness = new(0, 0, 0, 2);
            button.BorderBrush = active ? Blue : Brushes.Transparent;
            var line = Bar(new Symbol(icon, page == Report.Warnings && warnings.Count > 0 ? Copper : active ? Blue : Muted, 16), Caption(text, active ? Blue : Ink, 13, active));
            line.Spacing = 7;
            button.Content = line;
            reportTabs.Children.Add(button);
        }
        Tab(Report.Overview, "chart", T("Сводка", "Overview"));
        Tab(Report.Wrap, "track", T("Обвод", "Track path") + $"  ({path.Length})");
        Tab(Report.Contacts, "wheel", T("Контакты", "Contacts"));
        Tab(Report.Study, "calc", T("Расчёт", "Calculation"));
        Tab(Report.Dimensions, "distance", T("Размеры", "Dimensions") + $"  ({dims})");
        Tab(Report.Clearances, "distance", T("Зазоры", "Clearances"));
        Tab(Report.Warnings, "warn", T("Диагностика", "Diagnostics") + $"  ({warnings.Count})");
        if (report == Report.Study)
        {
            if (!check && !design)
                output.Children.Add(Bar(Label(T("Выберите расчёт", "Select study")), B(T("Поверка", "Check"), StartCheck), B(T("Проектирование", "Design"), () => ribbon.SelectedIndex = 3)));
            output.Children.Add(studyRows);
        }
        else if (report == Report.Contacts)
        {
            if (ws.Length == 0)
                output.Children.Add(Label(T("Добавьте колёса.", "Add wheels.")));
            else
            {
                void ContactRow(bool header, params string[] labels)
                {
                    var row = new Grid { ColumnDefinitions = new("225,210,120,125,124,125"), Background = header ? Band : Surface };
                    for (int i = 0; i < labels.Length; ++i)
                    {
                        var cell = Caption(labels[i], header ? Muted : Ink, 13, header);
                        cell.Margin = new(10, 5);
                        Put(row, cell, i, 0);
                    }
                    output.Children.Add(row);
                }
                ContactRow(true, T("Колесо", "Wheel"), T("Натянутая лента", "Taut belt"), T("Охват, °", "Wrap, °"),
                    T("Зазор, мм", "Gap, mm"), T("ΔZ, мм", "ΔZ, mm"), T("Ширина, мм", "Width, mm"));
                for (int i = 0; i < contacts.Length; i++)
                {
                    var contact = contacts[i];
                    var kind = contact.Kind switch
                    {
                        TrackContactKind.Wrapped => T("Дуга охвата", "Wrapped"),
                        TrackContactKind.Tangent => T("Касание", "Point contact"),
                        TrackContactKind.Gap => T("Нет контакта", "No contact"),
                        _ => T("Вне ширины", "Outside belt")
                    };
                    ContactRow(false, WheelTitle(ws[i]), kind, $"{contact.Sweep.In(Unit.Degree):F3}",
                        contact.Gap is double gap ? $"{gap * 1000:F4}" : "—", $"{ws[i].OffsetZ * 1000:F2}", $"{ws[i].Width * 1000:F2}");
                }
            }
        }
        else if (report == Report.Clearances)
            ShowClearances(pairs);
        else if (report == Report.Warnings)
        {
            if (warnings.Count == 0 && ws.Length == 0)
                output.Children.Add(Label(T("Нет колёс для проверки.", "No wheels to check.")));
            else if (warnings.Count == 0)
                output.Children.Add(Label(T("Замечаний по колесам и углам на выбранном борту нет. См. вкладку «Зазоры».", "No wheel or angle warnings on the selected side. See Clearances.")));
            foreach (var text in warnings)
                output.Children.Add(Label(text));
        }
        else if (report == Report.Dimensions)
        {
            if (dims == 0)
                output.Children.Add(Bar(Label(T("Размеров пока нет", "No measurements")), B(T("Измерить расстояние", "Measure distance"), () => { ribbon.SelectedIndex = 6; StartDrawing(DraftTool.Distance); })));
            DimensionResults();
        }
        else if (report == Report.Wrap)
        {
            if (path.Length == 0)
            {
                output.Children.Add(Label(T("Нет колёс в пределах ширины ленты.", "No wheels inside belt width.")));
                return;
            }
            void Row(bool heading, params string[] values)
            {
                var grid = new Grid { ColumnDefinitions = new("64,225,172,175,180,185"), Background = heading ? Band : Surface };
                foreach (var (v, i) in values.Select((v, i) => (v, i)))
                {
                    var cell = Caption(v, heading ? Muted : Ink, 13, heading);
                    cell.Margin = new(12, 5);
                    Put(grid, cell, i, 0);
                }
                output.Children.Add(grid);
            }
            Row(true, "№", T("Колесо", "Wheel"), T("Охват, °", "Wrap, °"), T("Дуга, мм", "Arc, mm"), T("Прямая, мм", "Straight, mm"), T("Сумма, мм", "Total, mm"));
            foreach (var (s, i) in path.Select((s, i) => (s, i)))
                Row(false, $"{i + 1:00}", WheelTitle(s.Arc.Wheel), $"{s.Arc.Sweep.In(Unit.Degree):F2}", $"{s.Arc.Sweep * s.Arc.Radius * 1000:F2}", $"{s.Straight * 1000:F2}", $"{s.Length * 1000:F2}");
        }
        else
        {
            var m = MassProperties.Centre(d.Masses);
            var mm = T("мм", "mm");
            var road = ws.Where(w => w.Kind == Kind.Road).ToArray();
            var grid = new Grid { ColumnDefinitions = new("*,*,*,*"), RowDefinitions = new("*,*"), Margin = new(12, 6) };
            void Pair(int column, int row, string title, string value)
            {
                var line = new Grid { ColumnDefinitions = new("*,Auto"), Margin = new(8, 5, 20, 5) };
                Put(line, Caption(title, Muted), 0, 0);
                Put(line, Caption(value, Ink, 14, true), 1, 0);
                Put(grid, line, column, row);
            }
            Pair(0, 0, T("Общая масса", "Total mass"), $"{m.Kg:G6} " + T("кг", "kg"));
            Pair(0, 1, T("Центр масс X", "CG X"), $"{m.X * 1000:F2} {mm}");
            Pair(1, 0, T("Центр масс Y", "CG Y"), $"{m.Y * 1000:F2} {mm}");
            Pair(1, 1, T("Центр масс Z", "CG Z"), $"{m.Z * 1000:F2} {mm}");
            Pair(2, 0, T("Опорная база", "Wheelbase"), road.Length < 2 ? "—" : $"{(road.Max(w => w.X) - road.Min(w => w.X)) * 1000:F1} {mm}");
            Pair(2, 1, T("Клиренс", "Clearance"), $"{d.Body.Clearance * 1000:F1} {mm}");
            Pair(3, 0, T("Длина по корду", "Cord length"), path.Length == 0 ? "—" : $"{length * 1000:F2} {mm}");
            Pair(3, 1, T("Отклонение ΔL", "Mismatch ΔL"), d.Belt.Nominal is double nominal && path.Length > 0 ? $"{(length - nominal) * 1000:F2} {mm}" : "—");
            output.Children.Add(grid);
            if (ws.Length == 0)
                output.Children.Add(Label(T("Главная → + Каток. Щёлкните в точке центра, затем уточните размеры в свойствах.", "Home → + Wheel. Click at the centre, then edit dimensions in Properties.")));
        }
    }
}
