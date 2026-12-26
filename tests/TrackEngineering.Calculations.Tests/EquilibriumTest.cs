using Xunit;
namespace TrackEngineering;

public class EquilibriumTest
{
    [Theory]
    [InlineData(0, 1302, 886, 796, 940)]
    [InlineData(35, 67, 476, 902, 1770)]
    [InlineData(-30, 2039, 963, 396, 0)]
    public void Demo(double deg, params int[] expected)
    {
        var m = Model.Demo();
        var r = Study.Check(m, new(deg.SI(Unit.Degree)));
        Assert.Equal(43.08, r.FrontAngle.In(Unit.Degree), 2);
        Assert.Equal(48.81, r.RearAngle.In(Unit.Degree), 2);
        var p = r.State.Forces;
        for (int i = 0; i < 4; i++)
            Assert.Equal(expected[i], Math.Round(p[i]));
        Assert.Equal(r.Load, p.Sum(), 8);
        Assert.Equal(r.Load * r.EffectiveX, p.Select((f, i) => f * r.Wheels[i].X).Sum(), 8);
        if (deg < 0)
        {
            Assert.Null(r.State.Beta);
            Assert.Equal(0, p[3]);
        }
        Assert.True(Study.Check(m, new(0)).State.Forces.All(f => f > 0));
        Assert.Equal(p, Study.Check(m, new(deg.SI(Unit.Degree))).State.Forces);
    }
    [Theory]
    [InlineData(1)]
    [InlineData(.000001)]
    [InlineData(1e6)]
    public void Scale(double s)
    {
        var r = Statics.Balance([0, .3 * s, .6 * s, .9 * s], [1e5, 1e5, 1e5, 1e5], 3924, .45 * s);
        Assert.All(r.Forces, f => Assert.Equal(981, f, 8));
        Assert.Equal(0, r.Slope, 8);
    }
    [Fact]
    public void Invalid()
    {
        Assert.Throws<ArgumentException>(() => Statics.Balance([1, 1], [1, 1], 2, 1));
        Assert.Throws<InvalidOperationException>(() => Statics.Balance([0, 1], [1, 1], 2, 2));
    }
    [Fact]
    public void Sweep()
    {
        for (int i = 1; i < 100; i++)
        {
            var r = Statics.Balance([0, .1, .4, .7, 1], [30000, 20000, 40000, 5000, 20000], 6000, i * .01);
            Assert.All(r.Forces, f => Assert.True(double.IsFinite(f) && f >= 0));
            Assert.InRange(Math.Abs(r.MomentResidual), 0, 1e-6);
        }
    }
}
