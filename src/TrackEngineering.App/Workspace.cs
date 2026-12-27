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
        View = new(VM, s => status.Text = s)
        {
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
        var root = new DockPanel();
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
        Group(T("Вид", "View"), Item(T("Сбоку", "Side"), () => View.SetPlane(Plane.Side)), Item(T("Сверху", "Top"), () => View.SetPlane(Plane.Top)), Item(T("Спереди", "Front"), () => View.SetPlane(Plane.Front)), Item(T("Дерево", "Tree"), () => Toggle(0)), Item(T("Свойства", "Properties"), () => Toggle(4)), Item(T("Результаты", "Results"), () => Toggle(-1)), Item(T("Сброс панелей", "Reset layout"), ResetPanels), Item(T("Тема", "Theme"), () => { View.Dark = !View.Dark; RequestedThemeVariant = View.Dark ? ThemeVariant.Dark : ThemeVariant.Light; View.InvalidateVisual(); }));
        Group(T("Слои", "Layers"), Item(T("Корпус", "Body"), () => { View.BodyVisible = !View.BodyVisible; View.InvalidateVisual(); }),
            Item(T("Массы", "Masses"), () => { View.ShowMasses = !View.ShowMasses; View.InvalidateVisual(); }),
            Item(T("Размеры", "Dimensions"), () => { View.ShowDimensions = !View.ShowDimensions; View.InvalidateVisual(); }),
            Item(T("Обвод", "Track"), () => { View.ShowTrack = !View.ShowTrack; View.InvalidateVisual(); }));
        Group("RU / EN", Item("Русский", () => Language(false)), Item("English", () => Language(true)));
        DockPanel.SetDock(menu, Dock.Top);
        root.Children.Add(menu);
        var tabs = new TabControl { Height = 78 };
        void Tab(string title, Control panel) => tabs.Items.Add(new TabItem { Header = title, FontSize = 15, Content = panel, Padding = new(12, 5) });
        Tab(T("Главная", "Home"), Bar(B(T("Новый", "New"), () => NewProject(false)), B(T("Открыть", "Open"), () => Confirm(() => FileAction(false))), B(T("Сохранить", "Save"), () => FileAction(true)), B(T("↶  Отменить", "↶  Undo"), () => VM.Undo()), B(T("↷  Повторить", "↷  Redo"), () => VM.Undo(true)), B(T("Вписать", "Fit"), View.Fit), B(T("+ Каток", "+ Wheel"), () => Add(Kind.Road)), B(T("Балансир ±", "Arm ±"), ArmToggle)));
        Tab(T("Компоновка", "Layout"), Bar(B(T("Сетка", "Grid"), () => { VM.Grid = !VM.Grid; View.InvalidateVisual(); }), B(T("Привязка 10 мм", "Snap 10 mm"), () => { VM.Snap = !VM.Snap; Refresh(); }), B(T("К точкам", "Object snap"), () => { VM.ObjectSnap = !VM.ObjectSnap; Refresh(); }), B(T("Удалить", "Delete"), VM.Delete), B(T("Копировать", "Copy"), VM.Copy), B(T("Вставить", "Paste"), () => VM.Paste()), B(T("Зеркальная копия", "Mirror copy"), () => VM.Paste(true))));
        MoreTabs(Tab);
        Tab(T("Борта и виды", "Sides and views"), Bar(
            B(T("Разделить", "Split"), VM.SplitSides), B(T("Левый", "Left"), () => VM.SwitchSide(false)), B(T("Правый", "Right"), () => VM.SwitchSide(true)), B(T("Симметрия…", "Symmetry…"), ConfirmSymmetry),
            B(T("Сбоку", "Side"), () => View.SetPlane(Plane.Side)), B(T("Сверху", "Top"), () => View.SetPlane(Plane.Top)), B(T("Спереди", "Front"), () => View.SetPlane(Plane.Front))));
        DrawingTab(Tab);
        Tab(T("Данные", "Inputs"), Bar(B(T("Техническое задание…", "Design specification…"), ShowBrief), B(T("Загрузки", "Loads"), () => VM.Select([]))));
        DockPanel.SetDock(tabs, Dock.Top);
        root.Children.Add(tabs);
        var footer = new DockPanel { Background = new SolidColorBrush(Color.Parse("#144776")), Height = 28 };
        foreach (var t in new[] { info, status })
        {
            t.Foreground = Brushes.White;
            t.Margin = new(10, 4);
            footer.Children.Add(t);
        }
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        main = new Grid { ColumnDefinitions = new("238,4,*,4,290"), RowDefinitions = new("*,4,164") };
        void Pane(int x, int y, string title, Control content)
        {
            var p = new DockPanel { ClipToBounds = true };
            var h = new Border { Background = new SolidColorBrush(Color.Parse("#2283a9c5")), Child = Label(title) };
            DockPanel.SetDock(h, Dock.Top);
            p.Children.Add(h);
            p.Children.Add(content);
            Put(main, p, x, y);
        }
        Pane(0, 0, T("МОДЕЛЬ", "MODEL"), tree);
        Pane(4, 0, T("СВОЙСТВА   /   мм", "PROPERTIES   /   mm"), new ScrollViewer { Content = fields });
        Put(main, View, 2, 0);
        foreach (var i in new[] { 1, 3 })
            Put(main, new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Background = Brushes.SlateGray }, i, 0);
        var split = new GridSplitter { ResizeDirection = GridResizeDirection.Rows, Background = Brushes.SlateGray };
        Put(main, split, 0, 1);
        Grid.SetColumnSpan(split, 5);
        Pane(0, 2, T("РЕЗУЛЬТАТЫ    /    Диагностика", "RESULTS    /    Diagnostics"), new ScrollViewer { Content = output, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto });
        Grid.SetColumnSpan(main.Children.Last(), 5);
        root.Children.Add(main);
        Content = root;
        Refresh();
    }
    partial void MoreTabs(Action<string, Control> tab);
    public void Language(bool en)
    {
        VM.Lang.English = en;
        foreach (var p in main.Children.OfType<DockPanel>())
        {
            foreach (var s in p.Children.OfType<ScrollViewer>())
                s.Content = null;
            p.Children.Clear();
        }
        main.Children.Clear();
        ((DockPanel)status.Parent!).Children.Clear();
        LayoutUI();
    }
    void Toggle(int i)
    {
        if (i < 0)
        {
            var r = main.RowDefinitions[2];
            r.Height = new(r.Height.Value == 0 ? 164 : 0);
        }
        else
        {
            var d = main.ColumnDefinitions[i];
            d.Width = new(d.Width.Value == 0 ? (i == 0 ? 225 : 285) : 0);
        }
    }
    void ResetPanels()
    {
        main.ColumnDefinitions = new("238,4,*,4,290");
        main.RowDefinitions = new("*,4,164");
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
        var m = MassProperties.Centre(d.Masses);
        Title = "TrackEngineering   /   " + (VM.Path == null ? (VM.IsDemo ? "Demo" : T("Без имени", "Untitled")) : System.IO.Path.GetFileName(VM.Path)) + (VM.Dirty ? " *" : "");
        var sideName = d.RightWheels == null ? T("Оба борта", "Both sides") : VM.Right ? T("Правый", "Right") : T("Левый", "Left");
        info.Text = sideName + "   |   mm" + (VM.Snap ? "   •   10 mm" : "") + (VM.ObjectSnap ? T("   •   точки", "   •   snap") : "");
        status.Text = VM.Adding == null ? T("Готово", "Ready") : T("Укажите центр на чертеже • ПКМ для отмены", "Click centre • right click to cancel");
        if (VM.PlacingPivot)
            status.Text = T("Укажите неподвижную ось балансира • Esc для отмены", "Click the arm pivot • Esc to cancel");
        if (VM.Tool != DraftTool.None)
            status.Text = ToolHint();
        tree.Items.Clear();
        TreeViewItem Node(string text, Guid? id = null, bool? right = null)
        {
            var n = new TreeViewItem { Header = text, IsExpanded = true, FontSize = 13 };
            if (id.HasValue && VM.Selected.Contains(id.Value))
                n.FontWeight = FontWeight.Bold;
            n.Tapped += (_, e) => { e.Handled = true; VM.SwitchSide(right ?? VM.Right, id); };
            return n;
        }
        var root = Node(T("Проект", "Project"));
        tree.Items.Add(root);
        var briefNode = new TreeViewItem { Header = T("Техническое задание", "Specification"), FontSize = 13 };
        briefNode.Tapped += (_, e) => { e.Handled = true; ShowBrief(); };
        root.Items.Add(briefNode);
        root.Items.Add(Node(T("Корпус и массы", "Body and masses")));
        void AddSide(string name, Wheel[] wheels, bool right)
        {
            var side = Node(name, null, right);
            root.Items.Add(side);
            foreach (var (index, w) in wheels.Select((item, index) => (index, item)))
            {
                var n = Node($"{index + 1:00}   {VM.Lang.WheelName((int)w.Kind)}", w.Id, right);
                side.Items.Add(n);
                if (w.Pivot != null)
                    n.Items.Add(Node(T("Балансир", "Arm"), w.Id, right));
            }
        }
        AddSide(d.RightWheels == null ? T("Оба борта", "Both sides") : T("Левый борт", "Left side"), d.Wheels, false);
        if (d.RightWheels != null)
            AddSide(T("Правый борт", "Right side"), d.RightWheels, true);
        output.Children.Clear();
        output.Children.Add(Label($"Σ m   {m.Kg:F2} kg       |       Xc   {m.X * 1000:F3} mm       Yc   {m.Y * 1000:F3} mm       Zc   {m.Z * 1000:F3} mm"));
        if (d.Wheels.Length == 0 && d.RightWheels == null)
            output.Children.Add(Label(T("Добавьте каток на вкладке «Главная», затем задайте точные размеры в свойствах.", "Use + Wheel on Home, then enter exact dimensions in Properties.")));
        DimensionResults();
        Results();
        Properties();
        View.InvalidateVisual();
    }
    partial void Results();
}
