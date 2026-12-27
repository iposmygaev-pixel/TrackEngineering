using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Input;
namespace TrackEngineering;

public partial class Workspace : Window
{
    public Editor VM
    {
        get;
    }
    public Viewport View
    {
        get;
    }
    readonly TextBlock status = new(), info = new();
    readonly StackPanel fields = new(), output = new();
    readonly TreeView tree = new();
    Grid main = null!;
    string T(string ru, string en) => VM.Lang.T(ru, en);
    public Workspace(Editor? editor = null, SessionStore? store = null)
    {
        VM = editor ?? new Editor();
        sessions = store;
        Width = 1360;
        Height = 840;
        MinWidth = 960;
        MinHeight = 640;
        if (OperatingSystem.IsWindows())
            FontFamily = new FontFamily("Segoe UI");
        else if (OperatingSystem.IsLinux())
            FontFamily = new FontFamily("DejaVu Sans");
        DataContext = VM;
        View = new(VM, s => coordinates.Text = s)
        {
            PivotSelected = w => Navigate(Section.Arm, w.Id, VM.Right),
            ClipToBounds = true,
            Focusable = true
        };
        KeyDown += Shortcuts;
        VM.PropertyChanged += (_, _) => Refresh();
        LayoutUI();
        AttachSession();
        Closing += (_, e) => { if (VM.Dirty && !discard) { e.Cancel = true; Confirm(() => { discard = true; Close(); }); } };
    }
    bool discard;
    async void Confirm(Action action)
    {
        if (!VM.Dirty)
        {
            action();
            return;
        }
        var dialog = new Window { Width = 390, Height = 115, Title = T("Несохранённые изменения", "Unsaved edits"), WindowStartupLocation = WindowStartupLocation.CenterOwner };
        dialog.Content = new StackPanel { Margin = new Thickness(16), Children = { Label(T("Отбросить изменения?", "Discard changes?")), Bar(B(T("Отбросить", "Discard"), () => dialog.Close(true)), B(T("Отмена", "Cancel"), () => dialog.Close(false))) } };
        if (await dialog.ShowDialog<bool>(this))
            action();
    }
    async void FileAction(bool save, bool rename = false)
    {
        try
        {
            var type = new FilePickerFileType("TrackEngineering") { Patterns = ["*.trackproj"] };
            if (save)
            {
                var path = rename ? null : VM.Path;
                path ??= (await StorageProvider.SaveFilePickerAsync(new()
                {
                    DefaultExtension = "trackproj",
                    SuggestedFileName = "Design.trackproj",
                    FileTypeChoices = [type]
                }))?.TryGetLocalPath();
                if (path != null)
                {
                    VM.Save(path);
                    sessions?.Remember(path);
                }
            }
            else
            {
                var file = (await StorageProvider.OpenFilePickerAsync(new()
                {
                    FileTypeFilter = [type]
                })).FirstOrDefault()?.TryGetLocalPath();
                if (file != null)
                {
                    OpenPath(file, false);
                }
            }
        }
        catch (Exception e) { status.Text = e.Message; }
    }
    static TextBlock Label(string text) => new() { Text = text, Margin = new Thickness(7, 5), VerticalAlignment = VerticalAlignment.Center };
    Button B(string text, Action act)
    {
        var b = new Button { Content = text, CornerRadius = new(0), Padding = new(10, 5), Margin = new(1), FontSize = 13 };
        b.Click += (_, _) => { try { act(); } catch (Exception e) { status.Text = e.Message; } };
        return b;
    }
    static StackPanel Bar(params Control[] cs)
    {
        var b = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var c in cs)
            b.Children.Add(c);
        return b;
    }
    static void Put(Grid parent, Control c, int x, int y)
    {
        Grid.SetColumn(c, x);
        Grid.SetRow(c, y);
        parent.Children.Add(c);
    }
    void LayoutUI()
    {
        RequestedThemeVariant = View.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var root = new DockPanel { Background = Surface };
        var menu = new Menu();
        MenuItem Item(string title, Action fn)
        {
            var i = new MenuItem { Header = title };
            i.Click += (_, _) => Execute(fn);
            return i;
        }
        void Group(string title, params MenuItem[] items) => menu.Items.Add(new MenuItem { Header = title, ItemsSource = items });
        Group(T("Файл", "File"), Item(T("Новый проект", "New project"), () => NewProject(false)), Item(T("Демопроект", "Demo project"), () => NewProject(true)), Item(T("Открыть…", "Open…"), () => Confirm(() => FileAction(false))), Item(T("Сохранить", "Save"), () => FileAction(true)), Item(T("Сохранить как…", "Save as…"), () => FileAction(true, true)));
        if (sessions != null)
            Group(T("Сеанс", "Session"), Item(T("Недавние проекты…", "Recent projects…"), () => ShowFiles(false)), Item(T("Восстановление…", "Recovery…"), () => ShowFiles(true)));
        Group(T("Правка", "Edit"), Item(T("Отменить", "Undo"), () => VM.Undo()), Item(T("Повторить", "Redo"), () => VM.Undo(true)), Item(T("Выделить всё", "Select all"), SelectAll), Item(T("Копировать", "Copy"), VM.Copy), Item(T("Вставить +50 мм", "Paste +50 mm"), () => VM.Paste()), Item(T("Зеркальная копия", "Mirror copy"), () => VM.Paste(true)), Item(T("Удалить", "Delete"), VM.Delete));
        Group(T("Вид", "View"), Item(T("Сбоку", "Side"), () => View.SetPlane(Plane.Side)), Item(T("Сверху", "Top"), () => View.SetPlane(Plane.Top)), Item(T("Спереди", "Front"), () => View.SetPlane(Plane.Front)), Item(T("Дерево", "Tree"), () => Toggle(0)), Item(T("Свойства", "Properties"), () => Toggle(4)), Item(T("Результаты", "Results"), () => Toggle(-1)), Item(T("Сброс панелей", "Reset layout"), ResetPanels), Item(T("Тема", "Theme"), SwitchTheme));
        Group(T("Слои", "Layers"), Item(T("Корпус", "Body"), () => { View.BodyVisible = !View.BodyVisible; View.InvalidateVisual(); }),
            Item(T("Массы", "Masses"), () => { View.ShowMasses = !View.ShowMasses; View.InvalidateVisual(); }),
            Item(T("Размеры", "Dimensions"), () => { View.ShowDimensions = !View.ShowDimensions; View.InvalidateVisual(); }),
            Item(T("Обвод", "Track"), () => { View.ShowTrack = !View.ShowTrack; View.InvalidateVisual(); }));
        Group("RU / EN", Item("Русский", () => Language(false)), Item("English", () => Language(true)));
        BuildHeader(root, menu);
        BuildRibbon(root);
        BuildPanels(root);
        root.Children.Add(main);
        Content = root;
        Refresh();
    }
    partial void MoreTabs(Action<string, Control> tab);
    public void Language(bool en)
    {
        var tab = ribbon.SelectedIndex;
        var widths = main.ColumnDefinitions.Select(d => d.Width).ToArray();
        var heights = main.RowDefinitions.Select(d => d.Height).ToArray();
        VM.Lang.English = en;
        foreach (var p in main.Children.OfType<DockPanel>())
        {
            foreach (var scroller in p.Children.OfType<ScrollViewer>())
                scroller.Content = null;
            p.Children.Clear();
        }
        main.Children.Clear();
        ((DockPanel)status.Parent!).Children.Clear();
        ((DockPanel)fileTitle.Parent!).Children.Clear();
        Content = null;
        LayoutUI();
        for (int i = 0; i < widths.Length; i++)
            main.ColumnDefinitions[i].Width = widths[i];
        for (int i = 0; i < heights.Length; i++)
            main.RowDefinitions[i].Height = heights[i];
        ribbon.SelectedIndex = tab;
    }
    void Toggle(int i)
    {
        if (i < 0)
        {
            var r = main.RowDefinitions[2];
            r.Height = new(r.Height.Value == 0 ? 136 : 0);
        }
        else
        {
            var d = main.ColumnDefinitions[i];
            d.Width = new(d.Width.Value == 0 ? (i == 0 ? 260 : 302) : 0);
        }
    }
    void ResetPanels()
    {
        main.ColumnDefinitions = new("260,4,*,4,302");
        main.RowDefinitions = new("*,4,136");
    }
    void Add(Kind kind)
    {
        View.SetPlane(Plane.Side);
        VM.CancelTool();
        VM.Adding = kind;
        Refresh();
    }
    void ArmToggle()
    {
        if (VM.Current is not { } w)
        {
            status.Text = T("Выберите каток", "Select a wheel");
            return;
        }
        if (w.HasGuide)
        {
            status.Text = T("Сначала снимите направляющую", "Remove the linear guide first");
            return;
        }
        if (w.Pivot == null)
        {
            View.SetPlane(Plane.Side);
            VM.CancelTool();
            VM.PlacingPivot = true;
            Refresh();
        }
        else if (w.Spring != null)
            status.Text = T("Сначала снимите пружину", "Remove the spring first");
        else
            VM.Change(w with
            {
                Pivot = null
            });
    }
    void Refresh()
    {
        var d = VM.Data;

        Title = "TrackEngineering   /   " + (VM.Path == null ? (VM.IsDemo ? "Demo" : T("Без имени", "Untitled")) : System.IO.Path.GetFileName(VM.Path)) + (VM.Dirty ? " *" : "");
        var sideName = d.RightWheels == null ? T("Оба борта", "Both sides") : VM.Right ? T("Правый", "Right") : T("Левый", "Left");
        info.Text = sideName + "   |   " + Mm + (VM.Snap ? "   •   10 " + Mm : "") + (VM.ObjectSnap ? T("   •   точки", "   •   snap") : "");
        status.Text = VM.Adding == null ? T("Выбор   ·   Колесо — масштаб   ·   Alt + ЛКМ — панорама", "Select   ·   Wheel to zoom   ·   Alt + drag to pan") : T("Укажите центр на чертеже • ПКМ для отмены", "Click centre • right click to cancel");
        if (VM.PlacingPivot)
            status.Text = T("Укажите неподвижную ось балансира • Esc для отмены", "Click the arm pivot • Esc to cancel");
        if (VM.Tool != DraftTool.None)
            status.Text = ToolHint();
        fileTitle.Text = (VM.Path == null ? (VM.IsDemo ? T("Демопроект", "Demo project") : T("Без имени", "Untitled")) : System.IO.Path.GetFileName(VM.Path)) + (VM.Dirty ? "  •" : "");
        ResolveSection();
        View.ShowArmPath = onArm;
        if (!onArm || VM.Selected.Count != 1)
            View.ArmDrag = ArmMode.Free;
        BuildTree();
        RenderOutput();
        Properties();
        foreach (var update in updateTools)
            update();
        View.InvalidateVisual();
    }

}
