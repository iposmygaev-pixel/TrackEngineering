using Xunit;
namespace TrackEngineering;

public class UnitsTest
{
    [Fact]
    public void Scales()
    {
        Assert.Equal(80000, 80d.SI(Unit.NewtonPerMm));
        Assert.Equal(.45, 450d.SI(Unit.Millimetre));
        Assert.Equal(Math.PI, 180d.SI(Unit.Degree));
        foreach (var u in Enum.GetValues<Unit>())
            Assert.Equal(23, 23d.SI(u).In(u), 10);
    }
}
