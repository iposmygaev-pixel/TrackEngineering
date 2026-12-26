using CommunityToolkit.Mvvm.ComponentModel;
namespace TrackEngineering;

public class Editor : ObservableObject
{
    readonly Stack<Model> undo = new(), redo = new();
    public Model Data { get; private set; } = Model.Demo();
    public Model? Saved
    {
        get; private set;
    }
    public string? Path
    {
        get; private set;
    }
    public Guid? Selection;
    public Wheel? Current => Data.Wheels.FirstOrDefault(w => w.Id == Selection);
    public bool Snap, Grid = true;
    public Kind? Adding;
    public Language Lang = new();
    public bool Dirty => Saved != Data;
    public Editor()
    {
        Saved = Data;
        Selection = Data.Wheels[0].Id;
    }
    public void Refresh() => OnPropertyChanged(nameof(Data));
    public void Apply(Model next)
    {
        next.Validate();
        undo.Push(Data);
        redo.Clear();
        Data = next;
        Refresh();
    }
    public void Change(Wheel w)
    {
        var old = Data.Wheels.Single(x => x.Id == w.Id);
        if ((old.LockX && old.X != w.X) || (old.LockY && old.Y != w.Y))
            throw new InvalidOperationException("🔒");
        if (old != w)
            Apply(Data with
            {
                Wheels = Data.Wheels.Select(x => x.Id == w.Id ? w : x).ToArray()
            });
    }
    public void Add(Kind kind, double x, double y)
    {
        var w = new Wheel(Guid.NewGuid(), kind, x, y, .1);
        Selection = w.Id;
        Adding = null;
        Apply(Data with
        {
            Wheels = [.. Data.Wheels, w]
        });
    }
    public void Delete()
    {
        if (Current is { LockX: false, LockY: false })
            Apply(Data with
            {
                Wheels = Data.Wheels.Where(w => w.Id != Selection).ToArray()
            });
    }
    public void Undo(bool forward = false)
    {
        var src = forward ? redo : undo;
        if (!src.TryPop(out var m))
            return;
        (forward ? undo : redo).Push(Data);
        Data = m;
        Refresh();
    }
    public void Open(string? path)
    {
        Data = path == null ? Model.Demo() : Projects.Read(path);
        Path = path;
        Saved = Data;
        Selection = Data.Wheels.FirstOrDefault()?.Id;
        Adding = null;
        undo.Clear();
        redo.Clear();
        Refresh();
    }
    public void Save(string path)
    {
        Projects.Save(path, Data);
        Saved = Data;
        Path = path;
        Refresh();
    }
}
