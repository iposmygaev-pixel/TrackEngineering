namespace TrackEngineering;

public partial class Editor
{
    public void StoreLoading(string name)
    {
        var spec = Data.Brief;
        var sources = spec.Sources.Where(p => p.Key.StartsWith("mass.", StringComparison.Ordinal)).ToDictionary();
        var loading = new Loading(name.Trim(), Data.Masses.ToArray(), spec.UnsprungKg, sources);
        Apply(Data with
        {
            Brief = spec with
            {
                Loadings = [.. spec.Loadings, loading]
            }
        });
    }

    public void UseLoading(Loading loading)
    {
        var spec = Data.Brief;
        var sources = spec.Sources.Where(p => !p.Key.StartsWith("mass.", StringComparison.Ordinal)).Concat(loading.Sources).ToDictionary();
        Apply(Data with
        {
            Masses = loading.Parts.ToArray(),
            Brief = spec with
            {
                UnsprungKg = loading.UnsprungKg,
                Sources = sources
            }
        });
    }
    public void DeleteLoading(Loading loading) => Apply(Data with { Brief = Data.Brief with { Loadings = Data.Brief.Loadings.Where(l => l != loading).ToArray() } });
}

public partial class Editor
{
    // Direct edits in the property grid must not retain an obsolete source from a prior specification.
    Model MarkDirectInputs(Model next)
    {
        if (!ReferenceEquals(next.Brief, Data.Brief) ||
           (next.Masses == Data.Masses && next.Body == Data.Body && next.Belt == Data.Belt && next.Requirements == Data.Requirements))
            return next;
        var before = new BriefDraft(Data, Lang).Rows.ToDictionary(r => r.Key);
        var after = new BriefDraft(next, Lang).Rows;
        var sources = new Dictionary<string, Provenance>(Data.Brief.Sources);
        foreach (var row in after.Where(r => r.Write != null))
            if (!before.TryGetValue(row.Key, out var old) || old.Initial != row.Initial)
                sources[row.Key] = new(Lang.T("Редактор", "Editor"), false);
        if (next.Masses.Length != Data.Masses.Length)
        {
            var active = after.Select(r => r.Key).ToHashSet();
            foreach (var key in sources.Keys.Where(k => k.StartsWith("mass.", StringComparison.Ordinal) && !active.Contains(k)).ToArray())
                sources.Remove(key);
        }
        return next with
        {
            Brief = next.Brief with
            {
                Sources = sources
            }
        };
    }
}
