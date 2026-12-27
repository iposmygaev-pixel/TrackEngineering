using Xunit;
namespace TrackEngineering;

public class BriefTest
{
    [Fact]
    public void SpecificationHasAllFieldsAndNoMissingDefaults()
    {
        var editor = new Editor();
        var d = new BriefDraft(editor.Data, editor.Lang);
        var values = new Dictionary<string, string> { { "MaxPressure", "45,5" }, { "α", "30" }, { "vmax", "18" }, { "Efficiency", "0.86" }, { "mass.unsprung", "100" } };
        foreach (var input in Enum.GetValues<Input>())
            Assert.Equal("", d.Rows.Single(r => r.Key == input.ToString()).Initial);
        foreach (var row in d.Rows)
            row.Write?.Invoke(values.GetValueOrDefault(row.Key, row.Initial), new("test", false));
        var result = d.Build();
        Assert.Equal(45500, result.Brief.Values[Input.MaxPressure]);
        Assert.Equal(Math.PI / 6, result.Requirements.Up, 12);
        Assert.Equal(5, result.Requirements.Speed, 12);
        Assert.Equal(2, result.Brief.Values.Count);
        Assert.Equal("test", result.Brief.Sources["Efficiency"].Source);
        Assert.Empty(editor.Data.Brief.Values);
        editor.Apply(result);
        var review = new BriefDraft(editor.Data, editor.Lang);
        Assert.Equal("700", review.Rows.Single(r => r.Key == "ms").Initial);
        editor.Undo();
        Assert.False(editor.Dirty);
    }
    [Theory]
    [InlineData("Efficiency", "1.1")]
    [InlineData("PivotTurn", "0.5")]
    [InlineData("Slip", "-1")]
    [InlineData("z", "8.7")]
    [InlineData("vmax", "NaN")]
    public void InvalidInput(string key, string input)
    {
        var e = new Editor();
        var d = new BriefDraft(e.Data, e.Lang);
        Assert.Throws<InvalidDataException>(() => d.Rows.Single(r => r.Key == key).Write!(input, new("test", false)));
        Assert.False(e.Dirty);
    }
    [Fact]
    public void LoadVariantsRestoreMassesWithoutChangingOtherInputs()
    {
        var e = new Editor();
        e.StoreLoading("Cargo");
        e.Apply(e.Data with
        {
            Masses = [new(500, .45, .35)],
            Body = e.Data.Body with
            {
                Length = 2
            }
        });
        e.StoreLoading("Empty");
        e.UseLoading(e.Data.Brief.Loadings[0]);
        Assert.Equal(800, MassProperties.Centre(e.Data.Masses).Kg);
        Assert.Equal(2, e.Data.Body.Length);
        e.Undo();
        Assert.Single(e.Data.Masses);
        Assert.Throws<InvalidDataException>(() => e.StoreLoading("empty"));
    }
}
