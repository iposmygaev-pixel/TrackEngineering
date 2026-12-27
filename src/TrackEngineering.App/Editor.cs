using CommunityToolkit.Mvvm.ComponentModel;
namespace TrackEngineering;

public partial class Editor : ObservableObject
{
    readonly Stack<Snapshot> undo = new(), redo = new();
    readonly record struct Snapshot(Model Model, bool Right, Guid[] Selected);
    readonly List<Guid> selection = [];
    Wheel[] clipboard = [];
    public Model Data
    {
        get; private set;
    }
    Model? saved;
    public string? Path
    {
        get; private set;
    }
    public bool IsDemo
    {
        get; private set;
    }
    public bool Right
    {
        get; private set;
    }
    public Wheel[] Wheels => Right ? Data.RightWheels! : Data.Wheels;
    public IReadOnlyList<Guid> Selected => selection;
    public Guid? Selection
    {
        get => selection.Count == 0 ? null : selection[^1];
        set
        {
            selection.Clear();
            if (value.HasValue)
                selection.Add(value.Value);
        }
    }
    public Wheel? Current => Wheels.FirstOrDefault(w => w.Id == Selection);
    public bool Snap, Grid = true, ObjectSnap;
    public Kind? Adding;
    public bool PlacingPivot;
    public Language Lang = new();
    public bool Dirty => saved != Data;
    public Editor(bool demo = true)
    {
        IsDemo = demo;
        saved = Data = demo ? Model.Demo() : Model.NewLayout();
        Selection = Wheels.FirstOrDefault()?.Id;
    }
    public static Editor Start(string[] args) => new(demo: !args.Contains("--new"));
    public void Refresh() => OnPropertyChanged(nameof(Data));
    Snapshot Capture() => new(Data, Right, selection.ToArray());
    void Restore(Snapshot state)
    {
        Data = state.Model;
        Right = state.Right;
        selection.Clear();
        selection.AddRange(state.Selected);
        CancelTool();
        Refresh();
    }
    public void CancelTool()
    {
        Adding = null;
        Tool = DraftTool.None;
        Pending.Clear();
        PlacingPivot = false;
    }
    public void Select(IEnumerable<Guid> ids, bool toggle = false)
    {
        var next = ids.ToArray();
        if (!toggle)
            selection.Clear();
        foreach (var id in next)
            if (!selection.Remove(id))
                selection.Add(id);
        CancelTool();
        Refresh();
    }
    public void SwitchSide(bool right, Guid? id = null)
    {
        Right = right && Data.RightWheels != null;
        Selection = id;
        CancelTool();
        Refresh();
    }
    public void SplitSides()
    {
        if (Data.RightWheels != null)
            return;
        Apply(Data with
        {
            RightWheels = Data.Wheels.Select(w => w with { Id = Guid.NewGuid() }).ToArray()
        });
    }
    public void MakeSymmetric()
    {
        if (Data.RightWheels == null)
            return;
        Commit(new(Data with
        {
            Wheels = Wheels,
            RightWheels = null
        }, false, selection.ToArray()));
    }
    public void Apply(Model next) => Commit(new(next, Right, selection.ToArray()));
    void Commit(Snapshot next)
    {
        next = next with
        {
            Model = UpdateDrawing(next.Model)
        };
        next.Model.Validate();
        next = next with
        {
            Model = MarkDirectInputs(next.Model)
        };
        undo.Push(Capture());
        redo.Clear();
        Restore(next);
    }
    void Replace(Wheel[] next, params Guid[] selected)
    {
        var model = Right ? Data with
        {
            RightWheels = next
        } : Data with
        {
            Wheels = next
        };
        Commit(new(model, Right, selected));
    }
    public void Change(Wheel wheel) => ChangeMany([wheel]);
    public void ChangeMany(Wheel[] changes)
    {
        foreach (var wheel in changes)
        {
            var old = Wheels.Single(x => x.Id == wheel.Id);
            if ((old.LockX && old.X != wheel.X) || (old.LockY && old.Y != wheel.Y))
                throw new InvalidOperationException(Lang.T("Координата закреплена", "Coordinate locked"));
        }
        var result = Wheels.Select(w => changes.FirstOrDefault(c => c.Id == w.Id) ?? w).ToArray();
        if (!Wheels.SequenceEqual(result))
            Replace(result, selection.ToArray());
    }
    public void Add(Kind kind, double x, double y)
    {
        var w = new Wheel(Guid.NewGuid(), kind, x, y, .1);
        Replace([.. Wheels, w], w.Id);
    }
    public void Delete()
    {
        if (selection.Count == 0)
            return;
        if (Wheels.Any(w => selection.Contains(w.Id) && (w.LockX || w.LockY)))
            throw new InvalidOperationException(Lang.T("Снимите фиксацию перед удалением", "Unlock before deleting"));
        Replace(Wheels.Where(w => !selection.Contains(w.Id)).ToArray());
    }
    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;
    public bool CanPaste => clipboard.Length > 0;
    public void Copy()
    {
        clipboard = Wheels.Where(w => selection.Contains(w.Id)).ToArray();
        Refresh();
    }
    public void Paste(bool mirror = false)
    {
        var original = mirror ? Wheels.Where(w => selection.Contains(w.Id)).ToArray() : clipboard;
        if (original.Length == 0)
            return;
        double X(double x) => mirror ? 2 * Data.Body.X + Data.Body.Length - x : x + .05;
        var added = original.Select(w => w with
        {
            Id = Guid.NewGuid(),
            X = X(w.X),
            Rotary = mirror && w.Rotary is { } rotary ? rotary with
            {
                Min = Math.PI - rotary.Max,
                Max = Math.PI - rotary.Min,
                Angle = Math.PI - rotary.Angle
            } : w.Rotary,
            Guide = mirror && w.Guide is { } guide ? guide with
            {
                Direction = Math.PI - guide.Direction
            } : w.Guide,
            Pivot = w.Pivot is { } a ? a with
            {
                X = X(a.X),
                Min = mirror ? Math.PI - a.Max : a.Min,
                Max = mirror ? Math.PI - a.Min : a.Max
            } : null,
            Spring = w.Spring is { } s ? s with
            {
                X = X(s.X)
            } : null
        }).ToArray();
        Replace([.. Wheels, .. added], added.Select(w => w.Id).ToArray());
    }
    public void Undo(bool forward = false)
    {
        var src = forward ? redo : undo;
        if (!src.TryPop(out var previous))
            return;
        (forward ? undo : redo).Push(Capture());
        Restore(previous);
    }
    public void New() => Load(Model.NewLayout(), null, false);
    public void Open(string? path) => Load(path == null ? Model.Demo() : Projects.Read(path), path, path == null);
    public void Recover(string path) => Load(Projects.Read(path), null, false, true);
    void Load(Model model, string? path, bool demo, bool recovered = false)
    {
        Path = path;
        IsDemo = demo;
        saved = recovered ? null : model;
        undo.Clear();
        redo.Clear();
        Restore(new(model, false, model.Wheels.Take(1).Select(w => w.Id).ToArray()));
    }
    public void Save(string path)
    {
        Projects.Save(path, Data);
        saved = Data;
        Path = path;
        Refresh();
    }
}
