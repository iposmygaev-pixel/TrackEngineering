using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
namespace TrackEngineering;

public partial class Workspace
{
    void Execute(Action fn)
    {
        try
        {
            fn();
        }
        catch (Exception ex) { status.Text = ex.Message; }
    }

    void ResetNavigation()
    {
        check = design = trace = false;
        ribbon.SelectedIndex = 0;
        section = Section.Body;
        inspected = null;
        folded.Clear();
        inspector.Offset = default;
        report = Report.Overview;
        dimensionCount = VM.Data.Dimensions.Length;
        View.SetPlane(Plane.Side);
        VM.Refresh();
        View.Fit();
    }
    void NewProject(bool demo) => Confirm(() =>
    {
        if (demo)
            VM.Open(null);
        else
            VM.New();
        ResetNavigation();
    });

    async void ConfirmSymmetry()
    {
        if (VM.Data.RightWheels == null)
            return;
        var dialog = new Window { Width = 480, Height = 115, Title = T("Симметрия", "Symmetry"), WindowStartupLocation = WindowStartupLocation.CenterOwner };
        dialog.Content = new StackPanel
        {
            Margin = new Thickness(12),
            Children = {
            Label(VM.Right ? T("Заменить левый борт правым?","Replace the left side with the right?") : T("Заменить правый борт левым?","Replace the right side with the left?")),
            Bar(B(T("Заменить","Replace"),()=>dialog.Close(true)),B(T("Отмена","Cancel"),()=>dialog.Close(false))) }
        };
        if (await dialog.ShowDialog<bool>(this))
            VM.MakeSymmetric();
    }

    void SelectAll() => VM.Select(VM.Wheels.Select(w => w.Id));
    void Shortcuts(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            View.Cancel();
            VM.CancelTool();
            VM.Refresh();
            e.Handled = true;
            return;
        }
        if (e.Source is Visual v && (v is TextBox || v.FindAncestorOfType<TextBox>() != null))
            return;
        var control = (e.KeyModifiers & (KeyModifiers.Meta | KeyModifiers.Control)) != 0;
        var shift = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        Action? command = (control, e.Key) switch
        {
            (true, Key.N) => () => NewProject(false),
            (true, Key.O) => () => Confirm(() => FileAction(false)),
            (true, Key.S) => () => FileAction(true, shift),
            (true, Key.Z) => () => VM.Undo(shift),
            (true, Key.Y) => () => VM.Undo(true),
            (true, Key.C) => VM.Copy,
            (true, Key.V) => () => VM.Paste(),
            (true, Key.A) => SelectAll,
            (false, Key.Delete or Key.Back) => VM.Delete,
            (false, Key.F) => View.Fit,
            _ => null
        };
        if (command == null)
            return;
        Execute(command);
        e.Handled = true;
    }
}
