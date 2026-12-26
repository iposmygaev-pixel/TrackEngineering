using Xunit;
namespace TrackEngineering;

public class SpringTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VirtualWork(bool tension)
    {
        var lever = Lever.From(Model.Demo().Wheels[0]);
        var coil = new Coil(.02, .4, .11, tension ? .2 : .35, 125000, .08, tension);
        var t = lever.Angle;
        var a = Spring.At(lever, coil, t);
        double h = 1e-6;
        var b = Spring.At(lever, coil, t + h);
        var c = Spring.At(lever, coil, t - h);
        var dy = lever.At(t + h).Y - lever.At(t - h).Y;
        Assert.InRange(Math.Abs(a.Load - (b.Energy - c.Energy) / dy), 0, 1e-5);
        Assert.InRange(Math.Abs(a.Rate - (b.Load - c.Load) / dy), 0, 1e-3);
        Assert.Equal(a.Ratio, (b.Length - c.Length) / dy, 7);
        Assert.True(Math.Abs(a.Rate - coil.Rate * a.Ratio * a.Ratio) > 10);
    }
    [Fact]
    public void Slack()
    {
        var lever = new Lever(new(0, 0), .2, 0);
        var coil = new Coil(.1, .45, .1, .3, 10000, .05);
        Assert.Equal(0, Spring.At(lever, coil, 0).Load);
        Assert.Throws<InvalidOperationException>(() => Spring.At(lever, coil with { Y = .01 }, 0));
    }
}
