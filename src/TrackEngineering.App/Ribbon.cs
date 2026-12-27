using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
namespace TrackEngineering;

public partial class Workspace
{
    IBrush Paint(string day, string night) => new SolidColorBrush(Color.Parse(View.Dark ? night : day));
    IBrush Ink => Paint("#213B53", "#DEEBF5");
    IBrush Muted => Paint("#52697D", "#A8BECE");
    IBrush Surface => Paint("#FFFFFF", "#202A34");
    IBrush Band => Paint("#EDF2F7", "#2B3947");
    IBrush Rule => Paint("#CCD6E0", "#41566A");
    IBrush SelectColor => Paint("#E1F0FF", "#173F62");
    IBrush Blue => Paint("#0668B5", "#6FBFFF");
    IBrush Green => Paint("#00796F", "#50D5BE");
    IBrush Copper => Paint("#B85A12", "#FFAC65");
    readonly List<Action> updateTools = [];
    readonly TextBlock fileTitle = new() { FontSize = 13, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    readonly TextBlock coordinates = new() { FontSize = 12, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, Margin = new(12, 0) };
    TabControl ribbon = null!;
    IBrush SymbolColor(string key) => key switch
    {
        "arm" or "spring" or "angle" or "warn" => Copper,
        "track" or "check" or "drive" or "return" or "idler" or "calc" => Green,
        "delete" => Paint("#BE3F3F", "#FF8585"),
        _ => Blue
    };
    static TextBlock Caption(string text, IBrush brush, double size = 13, bool strong = false) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = brush,
        FontWeight = strong ? FontWeight.SemiBold : FontWeight.Normal,
        VerticalAlignment = VerticalAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis
    };
    Button Small(string icon, string title, Action action, IBrush? color = null)
    {
        var b = B(title, action);
        b.Width = 30;
        b.Height = 28;
        b.Padding = new(4);
        b.Background = Brushes.Transparent;
        b.BorderThickness = new(0);
        b.ContentTemplate = new FuncDataTemplate<string>((_, _) => new Symbol(icon, color ?? Muted, 16));
        ToolTip.SetTip(b, title);
        AutomationProperties.SetName(b, title);
        return b;
    }
    Button Tool(string icon, string title, Action action, string? tip = null, Func<bool>? active = null, Func<bool>? enabled = null)
    {
        var b = B(title, action);
        b.Padding = new(8, 3);
        b.Margin = new(1, 2);
        b.MinWidth = 61;
        b.Height = 55;
        b.VerticalContentAlignment = VerticalAlignment.Center;
        b.HorizontalContentAlignment = HorizontalAlignment.Center;
        b.ContentTemplate = new FuncDataTemplate<string>((text, _) => new StackPanel
        {
            Spacing = 3,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children ={
              new Symbol(icon,SymbolColor(icon),23){HorizontalAlignment=HorizontalAlignment.Center},Caption(text!,Ink,12)}
        });
        ToolTip.SetTip(b, tip ?? title);
        AutomationProperties.SetName(b, title);
        void Update()
        {
            b.IsEnabled = enabled?.Invoke() ?? true;
            var selected = active?.Invoke() ?? false;
            b.Background = selected ? SelectColor : Brushes.Transparent;
            b.BorderThickness = new(0, 0, 0, 2);
            b.BorderBrush = selected ? Blue : Brushes.Transparent;
            b.Opacity = b.IsEnabled ? 1 : .45;
        }
        updateTools.Add(Update);
        Update();
        return b;
    }
    Border Divide() => new() { Width = 1, Height = 41, Background = Rule, Margin = new(6, 0), VerticalAlignment = VerticalAlignment.Center };
    void BuildHeader(DockPanel root, Menu menu)
    {
        var bar = new DockPanel { Height = 38, Background = new SolidColorBrush(Color.Parse("#152D44")), LastChildFill = true };
        var brand = Bar(new Symbol("track", new SolidColorBrush(Color.Parse("#62D5C9")), 28), Caption("TrackEngineering", Brushes.White, 15, true));
        brand.Spacing = 8;
        brand.Margin = new(13, 0, 21, 0);
        menu.Background = Brushes.Transparent;
        menu.VerticalAlignment = VerticalAlignment.Center;
        var theme = Small("moon", T("Сменить тему", "Switch theme"), SwitchTheme, Brushes.White);
        var right = Bar(theme, Small("fit", T("Вернуть панели", "Restore panels"), ResetPanels, Brushes.White));
        right.Margin = new(10, 0);
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(right);
        bar.Children.Add(brand);
        bar.Children.Add(new ThemeVariantScope { RequestedThemeVariant = ThemeVariant.Dark, Child = menu });
        fileTitle.HorizontalAlignment = HorizontalAlignment.Right;
        bar.Children.Add(fileTitle);
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(bar);
    }
    void SwitchTheme()
    {
        View.Dark = !View.Dark;
        Language(VM.Lang.English);
    }
    void BuildRibbon(DockPanel root)
    {
        updateTools.Clear();
        ribbon = new TabControl { Height = 96, Background = Band };
        void Tab(string title, Control panel)
        {
            var scroller = new ScrollViewer { Content = panel, Background = Surface, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
            panel.Margin = new(7, 0);
            ribbon.Items.Add(new TabItem { Header = title, FontSize = 14, Content = scroller, Padding = new(14, 5), MinHeight = 32, Foreground = Ink });
        }
        Tab(T("Главная", "Home"), Bar(
            Tool("new", T("Новый", "New"), () => NewProject(false), T("Новый проект • Ctrl/⌘ N", "New project • Ctrl/⌘ N")),
            Tool("open", T("Открыть", "Open"), () => Confirm(() => FileAction(false)), T("Открыть .trackproj • Ctrl/⌘ O", "Open .trackproj • Ctrl/⌘ O")),
            Tool("save", T("Сохранить", "Save"), () => FileAction(true), T("Сохранить • Ctrl/⌘ S", "Save • Ctrl/⌘ S")), Divide(),
            Tool("undo", T("Отменить", "Undo"), () => VM.Undo(), "Ctrl/⌘ Z", enabled: () => VM.CanUndo),
            Tool("redo", T("Повторить", "Redo"), () => VM.Undo(true), "Ctrl/⌘ Shift Z", enabled: () => VM.CanRedo), Divide(),
            Tool("cursor", T("Выбор", "Select"), CancelCommand, T("Закончить команду • Esc", "End command • Esc"), () => !HasTool),
            Tool("addWheel", T("+ Каток", "+ Wheel"), () => Add(Kind.Road), T("Укажите центр катка на виде сбоку", "Pick a wheel centre in side view"), () => VM.Adding == Kind.Road),
            Tool("arm", T("Балансир", "Arm"), EditArm, T("Выберите каток, затем укажите ось или измените балансир", "Pick a wheel, then place or edit its arm"), () => VM.PlacingPivot || onArm, () => VM.Current is { HasGuide: false }),
            Tool("outline", T("Корпус", "Body"), () => Navigate(Section.Body)), Divide(),
            Tool("list", T("Задание", "Brief"), ShowBrief),
            Tool("calc", T("Поверка", "Check"), StartCheck), Divide(),
            Tool("fit", T("Вписать", "Fit"), View.Fit, T("Вписать в окно • F", "Fit to window • F"))));
        Tab(T("Компоновка", "Layout"), Bar(
            Tool("grid", T("Сетка", "Grid"), ToggleGrid, active: () => VM.Grid),
            Tool("snap", T("Шаг 10 мм", "Snap 10 mm"), () => { VM.Snap = !VM.Snap; Refresh(); }, active: () => VM.Snap),
            Tool("points", T("К точкам", "Object snap"), () => { VM.ObjectSnap = !VM.ObjectSnap; Refresh(); }, active: () => VM.ObjectSnap), Divide(),
            Tool("copy", T("Копировать", "Copy"), VM.Copy, "Ctrl/⌘ C", enabled: () => VM.Current != null),
            Tool("paste", T("Вставить", "Paste"), () => VM.Paste(), T("Вставка со смещением 50 мм • Ctrl/⌘ V", "Paste with 50 mm offset • Ctrl/⌘ V"), enabled: () => VM.CanPaste),
            Tool("mirror", T("Зеркальная копия", "Mirror copy"), () => VM.Paste(true), enabled: () => VM.Current != null),
            Tool("delete", T("Удалить", "Delete"), VM.Delete, "Delete", enabled: () => VM.Current != null)));
        MoreTabs(Tab);
        Tab(T("Борта и виды", "Sides and views"), Bar(
            Tool("split", T("Разделить", "Split"), VM.SplitSides, enabled: () => VM.Data.RightWheels == null),
            Tool("left", T("Левый", "Left"), () => VM.SwitchSide(false), active: () => VM.Data.RightWheels != null && !VM.Right, enabled: () => VM.Data.RightWheels != null),
            Tool("right", T("Правый", "Right"), () => VM.SwitchSide(true), active: () => VM.Right, enabled: () => VM.Data.RightWheels != null),
            Tool("mirror", T("Симметрия…", "Symmetry…"), ConfirmSymmetry, enabled: () => VM.Data.RightWheels != null), Divide(),
            Tool("side", T("Сбоку", "Side"), () => View.SetPlane(Plane.Side), active: () => View.CurrentPlane == Plane.Side),
            Tool("top", T("Сверху", "Top"), () => View.SetPlane(Plane.Top), active: () => View.CurrentPlane == Plane.Top),
            Tool("front", T("Спереди", "Front"), () => View.SetPlane(Plane.Front), active: () => View.CurrentPlane == Plane.Front)));
        DrawingTab(Tab);
        Tab(T("Данные", "Inputs"), Bar(Tool("list", T("Техническое задание…", "Design specification…"), ShowBrief),
            Tool("body", T("Корпус", "Body"), () => Navigate(Section.Body)), Tool("mass", T("Массы", "Masses"), () => Navigate(Section.Masses)),
            Tool("copy", T("Загрузки", "Loads"), () => Navigate(Section.Loads)), Tool("track", T("Лента", "Belt"), () => Navigate(Section.Belt))));
        DockPanel.SetDock(ribbon, Dock.Top);
        root.Children.Add(ribbon);
    }
    void ToggleGrid()
    {
        VM.Grid = !VM.Grid;
        Refresh();
    }
    bool HasTool => VM.Adding != null || VM.PlacingPivot || VM.Tool != DraftTool.None;
    void CancelCommand()
    {
        View.Cancel();
        VM.CancelTool();
        VM.Refresh();
    }
    void EditArm()
    {
        if (VM.Current?.Pivot != null)
            Navigate(Section.Arm, VM.Current.Id, VM.Right);
        else
            ArmToggle();
    }
}
