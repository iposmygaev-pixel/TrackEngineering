using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
namespace TrackEngineering;

public partial class Workspace
{
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(20) };
    readonly SessionStore? sessions;
    void AttachSession()
    {
        if (sessions == null)
            return;
        Opened += (_, _) =>
        {
            timer.Start();
            Execute(() =>
            {
                if (sessions.Recoveries().Length != 0)
                    Dispatcher.UIThread.Post(() => ShowFiles(true));
            });
        };
        timer.Tick += (_, _) => Execute(() =>
        {
            if (VM.Dirty)
                sessions.Checkpoint(VM.Data);
            else
                sessions.Clear();
        });
        Closed += (_, _) =>
        {
            timer.Stop();
            Execute(sessions.Clear);
        };
        VM.PropertyChanged += (_, _) => { if (!VM.Dirty) Execute(sessions.Clear); };
    }
    void OpenPath(string path, bool recovery)
    {
        if (recovery)
            VM.Recover(path);
        else
            VM.Open(path);
        check = design = trace = false;
        View.SetPlane(Plane.Side);
        VM.Refresh();
        View.Fit();
        if (!recovery)
            sessions?.Remember(path);
    }
    async void ShowFiles(bool recovery)
    {
        if (sessions == null)
            return;
        try
        {
            var paths = recovery ? sessions.Recoveries() : sessions.Recent();
            var dialog = new Window
            {
                Title = recovery ? T("Восстановление", "Recovery") : T("Недавние проекты", "Recent projects"),
                Width = 710,
                Height = 380,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                RequestedThemeVariant = RequestedThemeVariant
            };
            var list = new StackPanel { Margin = new Thickness(10) };
            if (recovery)
                list.Children.Add(Label(T("Откроется несохранённая копия. Снимок останется доступен до удаления.", "Recovery opens an unsaved copy. Snapshots remain until deleted.")));
            if (paths.Length == 0)
                list.Children.Add(Label(T("Список пуст", "No files")));
            foreach (var path in paths)
            {
                var title = recovery ? $"{File.GetLastWriteTime(path):g}   {Path.GetFileName(path)}" : path;
                var row = Bar(B(title, () => dialog.Close(path)));
                if (recovery)
                {
                    var remove = B(T("Удалить", "Delete"), () => { });
                    var armed = false;
                    remove.Click += (_, _) => Execute(() =>
                    {
                        if (!armed)
                        {
                            remove.Content = T("Точно?", "Confirm?");
                            armed = true;
                            return;
                        }
                        sessions.RemoveRecovery(path);
                        list.Children.Remove(row);
                    });
                    row.Children.Add(remove);
                }
                list.Children.Add(row);
            }
            list.Children.Add(B(T("Закрыть", "Close"), () => dialog.Close(null)));
            dialog.Content = new ScrollViewer { Content = list, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto };
            if (await dialog.ShowDialog<string?>(this) is { } selected)
                Confirm(() => Execute(() => OpenPath(selected, recovery)));
        }
        catch (Exception e) { status.Text = e.Message; }
    }
}
