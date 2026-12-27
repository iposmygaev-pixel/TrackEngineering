using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
namespace TrackEngineering;

public partial class Workspace
{
    enum Section
    {
        Body, Masses, Loads, Belt, Wheel, Arm, Spring, Guide
    }
    Section section;
    Guid? inspected;
    bool onArm => section == Section.Arm;
    readonly ScrollViewer inspector = new();
    readonly HashSet<string> folded = [];
    void ResolveSection()
    {
        if (inspected != VM.Selection)
        {
            inspected = VM.Selection;
            section = VM.Current == null ? Section.Body : Section.Wheel;
            inspector.Offset = default;
        }
        if (VM.Current == null && section is Section.Wheel or Section.Arm or Section.Spring or Section.Guide)
            section = Section.Body;
        if (section == Section.Guide && VM.Current?.Kind != Kind.Idler)
            section = Section.Wheel;
        if (VM.Current is { Pivot: null } && section is Section.Arm or Section.Spring)
            section = Section.Wheel;
    }
    void Navigate(Section target, Guid? id = null, bool right = false)
    {
        if (main.ColumnDefinitions[4].Width.Value == 0)
            Toggle(4);
        inspector.Offset = default;
        inspected = id;
        section = target;
        VM.SwitchSide(id.HasValue ? right : VM.Right, id);
    }
    static string WheelIcon(Wheel w) => w.Kind switch { Kind.Idler => "idler", Kind.Return => "return", Kind.Drive => "drive", _ => "wheel" };
    string WheelTitle(Wheel w) => $"{VM.Lang.WheelName((int)w.Kind)}  {Array.IndexOf(VM.Wheels, w) + 1:00}";
    void BuildTree()
    {
        tree.Items.Clear();
        TreeViewItem Row(string key, string icon, string text, Action? action = null, bool selected = false)
        {
            var label = Caption(text, selected ? Blue : Ink, 13, selected || action == null);
            var contents = Bar(new Symbol(icon, SymbolColor(icon), 17), label);
            contents.Spacing = 8;
            var header = new Border { Child = contents, Padding = new(4, 2), Background = selected ? SelectColor : Brushes.Transparent };
            var item = new TreeViewItem { Header = header, MinHeight = 25, IsExpanded = !folded.Contains(key), Padding = new(0), Margin = new(0) };
            item.PropertyChanged += (_, e) => { if (e.Property == TreeViewItem.IsExpandedProperty) { if (item.IsExpanded) folded.Remove(key); else folded.Add(key); } };
            ToolTip.SetTip(header, text);
            header.Tapped += (_, e) =>
            {
                e.Handled = true;
                if (action == null)
                    item.IsExpanded = !item.IsExpanded;
                else
                    Execute(action);
            };
            return item;
        }
        var general = Row("general", "model", T("Проект", "Project"));
        tree.Items.Add(general);
        general.Items.Add(Row("brief", "list", T("Техническое задание", "Specification"), ShowBrief));
        general.Items.Add(Row("body", "body", T("Корпус", "Body"), () => Navigate(Section.Body), section == Section.Body));
        general.Items.Add(Row("mass", "mass", T("Массы и центр масс", "Masses and CG"), () => Navigate(Section.Masses), section == Section.Masses));
        general.Items.Add(Row("load", "copy", T("Варианты загрузки", "Load configurations"), () => Navigate(Section.Loads), section == Section.Loads));
        void AddSide(string title, Wheel[] wheels, bool right)
        {
            var branch = Row("side" + right, "track", title);
            tree.Items.Add(branch);
            foreach (var (w, i) in wheels.Select((w, i) => (w, i)))
            {
                var label = $"{i + 1:00}   {VM.Lang.WheelName((int)w.Kind)}";
                branch.Items.Add(Row(w.Id.ToString(), WheelIcon(w), label, () => Navigate(Section.Wheel, w.Id, right),
                   VM.Selected.Contains(w.Id) && section is Section.Wheel or Section.Guide));
            }
            branch.Items.Add(Row("belt", "settings", T("Параметры ленты", "Belt parameters"), () =>
            {
                if (VM.Right != right)
                    VM.SwitchSide(right);
                Navigate(Section.Belt);
            }, section == Section.Belt && VM.Right == right));
        }
        var d = VM.Data;
        AddSide(d.RightWheels == null ? T("Оба борта", "Both sides") : T("Левый борт", "Left side"), d.Wheels, false);
        if (d.RightWheels != null)
            AddSide(T("Правый борт", "Right side"), d.RightWheels, true);
        var arms = Row("suspension", "arm", T("Подвеска", "Suspension") + (d.RightWheels == null ? "" : VM.Right ? T(" · П", " · R") : T(" · Л", " · L")));
        var active = VM.Right;
        foreach (var (w, i) in VM.Wheels.Select((w, i) => (w, i)).Where(x => x.w.Pivot != null))
            arms.Items.Add(Row("arm" + w.Id, "arm", T("Балансир", "Arm") + $"  {i + 1:00}", () => Navigate(Section.Arm, w.Id, active), VM.Selection == w.Id && section is Section.Arm or Section.Spring));
        if (arms.Items.Count != 0)
            tree.Items.Add(arms);
    }
    void BuildPanels(DockPanel root)
    {
        var footer = new DockPanel { Background = new SolidColorBrush(Color.Parse("#152D44")), Height = 28 };
        foreach (var t in new[] { coordinates, info, status })
        {
            t.Foreground = Brushes.White;
            t.FontSize = 12;
            t.VerticalAlignment = VerticalAlignment.Center;
            t.Margin = new(10, 0);
            t.TextTrimming = TextTrimming.CharacterEllipsis;
            footer.Children.Add(t);
        }
        DockPanel.SetDock(coordinates, Dock.Right);
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        main = new Grid { ColumnDefinitions = new("260,4,*,4,302"), RowDefinitions = new("*,4,136"), Background = Surface };
        void Pane(int x, int y, string icon, string title, Control content)
        {
            var p = new DockPanel { ClipToBounds = true };
            var line = new DockPanel { Height = 33, Background = Band };
            var hide = Small("close", T("Скрыть панель • вернуть в меню «Вид»", "Hide pane • restore via View"), () => Toggle(x));
            DockPanel.SetDock(hide, Dock.Right);
            line.Children.Add(hide);
            var name = Bar(new Symbol(icon, Muted, 16), Caption(title, Ink, 12, true));
            name.Margin = new(10, 0);
            name.Spacing = 8;
            line.Children.Add(name);
            DockPanel.SetDock(line, Dock.Top);
            p.Children.Add(line);
            p.Children.Add(content);
            Put(main, p, x, y);
        }
        tree.Background = Surface;
        tree.BorderThickness = new(0);
        inspector.Content = fields;
        Pane(0, 0, "model", T("МОДЕЛЬ", "MODEL"), tree);
        Pane(4, 0, "settings", T("СВОЙСТВА", "PROPERTIES"), inspector);
        Put(main, View, 2, 0);
        foreach (var i in new[] { 1, 3 })
            Put(main, new GridSplitter { ResizeDirection = GridResizeDirection.Columns, Background = Rule }, i, 0);
        var split = new GridSplitter { ResizeDirection = GridResizeDirection.Rows, Background = Rule };
        Put(main, split, 0, 1);
        Grid.SetColumnSpan(split, 5);
        var bottom = new DockPanel { ClipToBounds = true };
        DockPanel.SetDock(reportTabs, Dock.Top);
        bottom.Children.Add(reportTabs);
        bottom.Children.Add(new ScrollViewer { Content = output, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto });
        Put(main, bottom, 0, 2);
        Grid.SetColumnSpan(bottom, 5);
    }
}
