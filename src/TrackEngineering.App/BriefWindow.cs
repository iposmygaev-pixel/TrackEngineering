using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
namespace TrackEngineering;

public partial class Workspace
{
    internal async void ShowBrief()
    {
        var dialog = new Window
        {
            Width = 1080,
            Height = 695,
            MinWidth = 860,
            MinHeight = 450,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Title = T("Техническое задание", "Design specification"),
            RequestedThemeVariant = RequestedThemeVariant
        };
        var tabs = new TabControl();
        var draft = new BriefDraft(VM.Data, VM.Lang);
        var warning = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new(8), Foreground = Brushes.IndianRed };
        var edits = new List<Action>();
        var headers = new[] { T("Массы", "Masses"), T("Габариты", "Dimensions"), T("Эксплуатация", "Operation"), T("Коэффициенты", "Factors"), T("Итоги до правки", "Before edits") };
        Grid TableRow(params Control[] cells)
        {
            var grid = new Grid { ColumnDefinitions = new("70,*,125,70,114,155,150"), MinHeight = 34 };
            for (var i = 0; i < cells.Length; i++)
                Put(grid, cells[i], i, 0);
            return grid;
        }
        for (var i = 0; i < headers.Length; i++)
        {
            var rows = new StackPanel();
            var pane = new DockPanel();
            var header = new Border
            {
                Background = new SolidColorBrush(Color.Parse("#307390ad")),
                Child = TableRow(Label(T("Обозн.", "Symbol")), Label(T("Описание", "Description")), Label(T("Значение", "Value")),
                    Label(T("Ед.", "Unit")), Label(T("Диапазон", "Range")), Label(T("Статус", "Status")), Label(T("Источник", "Source")))
            };
            DockPanel.SetDock(header, Dock.Top);
            pane.Children.Add(header);
            pane.Children.Add(new ScrollViewer { Content = rows });
            tabs.Items.Add(new TabItem { Header = headers[i], Content = pane, FontSize = 15 });
            foreach (var row in draft.Rows.Where(r => r.Section == i))
            {
                if (row.Write == null)
                {
                    rows.Children.Add(TableRow(Label(row.Symbol), Label(row.Label), Label(row.Initial == "" ? "—" : row.Initial), Label(row.UnitName),
                        Label(row.Range), Label(row.Initial == "" ? T("Нет данных", "No data") : T("Рассчитано", "Calculated")), Label(row.Source.Source)));
                    continue;
                }
                var number = new TextBox { Text = row.Initial, Watermark = "—", Margin = new(1) };
                var source = new TextBox { Text = row.Source.Source, Margin = new(1) };
                var statusBox = new ComboBox { ItemsSource = new[] { T("Задано", "Specified"), T("Допущение", "Assumed") }, SelectedIndex = row.Source.Assumed ? 1 : 0, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new(1) };
                var text = Label(row.Label);
                text.TextWrapping = TextWrapping.Wrap;
                rows.Children.Add(TableRow(Label(row.Symbol), text, number, Label(row.UnitName), Label(row.Range), statusBox, source));
                edits.Add(() =>
                {
                    try
                    {
                        row.Write(number.Text ?? "", new(source.Text?.Trim() ?? "", statusBox.SelectedIndex == 1));
                    }
                    catch { tabs.SelectedIndex = row.Section; number.Focus(); throw; }
                });
            }
        }
        var body = new DockPanel { Margin = new(12) };
        var note = Label(T("Координаты от базового начала. Прочерк означает отсутствие данных. Применение сохраняет все вкладки одним действием.",
            "Coordinates use the base origin. A dash means no data. Apply commits all tabs as one edit."));
        DockPanel.SetDock(note, Dock.Top);
        body.Children.Add(note);
        var actions = Bar(B(T("Применить", "Apply"), () =>
        {
            try
            {
                foreach (var edit in edits)
                    edit();
                VM.Apply(draft.Build());
                dialog.Close();
            }
            catch (Exception e) { warning.Text = e.Message; }
        }), B(T("Отмена", "Cancel"), dialog.Close));
        actions.HorizontalAlignment = HorizontalAlignment.Right;
        DockPanel.SetDock(actions, Dock.Bottom);
        body.Children.Add(actions);
        DockPanel.SetDock(warning, Dock.Bottom);
        body.Children.Add(warning);
        body.Children.Add(tabs);
        dialog.Content = body;
        await dialog.ShowDialog(this);
    }

    void LoadingFields()
    {
        fields.Children.Add(Label(T("Варианты загрузки", "Load configurations")));
        var name = new TextBox { Watermark = T("Название загрузки", "Load name"), Margin = new(6, 1) };
        fields.Children.Add(name);
        fields.Children.Add(B(T("Запомнить загрузку", "Store current load"), () => VM.StoreLoading(name.Text ?? "")));
        foreach (var load in VM.Data.Brief.Loadings)
        {
            fields.Children.Add(Label($"{load.Name}   {load.Parts.Sum(m => m.Kg):G6} kg"));
            fields.Children.Add(Bar(B(T("Применить", "Apply"), () => VM.UseLoading(load)), B(T("Удалить", "Remove"), () => VM.DeleteLoading(load))));
        }
    }
}
