using Xunit;
namespace TrackEngineering;

public class ClearanceTest
{
    static Wheel Disc(double x, double y) => new(Guid.NewGuid(), Kind.Road, x, y, .1);
    static Wheel Arc(double x, double lo, double hi) => Disc(x + Math.Cos(lo), Math.Sin(lo)) with { Pivot = new(x, 0, lo, hi) };

    [Fact]
    public void ClosestApproachInsideArcIsNotEndpoint()
    {
        var a = Arc(0, -.55, .4);
        var b = Disc(1.1, 0);
        var pair = Clearance.Pair(a, b, 0, 0);
        Assert.Equal(ContactState.Clear, pair.Current.State);
        Assert.Equal(ContactState.Interference, pair.Minimum.State);
        Assert.Equal(-.1, pair.Minimum.Radial, 12);
        Assert.Equal(0, pair.FirstPose.Angle!.Value, 12);
        Assert.Equal(pair.Minimum, Clearance.Pair(b, a, 0, 0).Minimum);
    }

    [Fact]
    public void TwoInteriorStationaryAnglesAndCrossingArcs()
    {
        var a = Arc(0, -.7, .8);
        var b = Arc(2.4, 2.45, 3.9);
        var pair = Clearance.Pair(a, b, 0, 0);
        Assert.Equal(.2, pair.Minimum.Gap, 12);
        Assert.Equal(Math.PI, pair.SecondPose.Angle!.Value, 12);
        var cross = Clearance.Pair(Arc(0, .4, 1.25), Arc(1, 2, 2.8), 0, 0);
        Assert.Equal(-.2, cross.Minimum.Radial, 12);
        Assert.Equal(Math.PI / 3, cross.FirstPose.Angle!.Value, 12);
    }

    [Fact]
    public void ConcentricAndUnwrappedArcs()
    {
        var pair = Clearance.Pair(Arc(0, 5.9, 6.7), Arc(0, -.1, .2), 0, 0);
        Assert.Equal(-.2, pair.Minimum.Radial, 12);
        Assert.InRange(pair.FirstPose.Angle!.Value, 5.9, 6.7);
    }

    [Fact]
    public void AxialOffsetSeparatesOverlappingProjections()
    {
        var a = Disc(0, 0);
        var b = Disc(.1, 0) with
        {
            OffsetZ = .12
        };
        var d = Model.NewLayout() with
        {
            Wheels = [a, b]
        };
        var s = Clearance.Check(d, false).Single().Minimum;
        Assert.Equal(.04, s.Gap, 12);
        Assert.Equal(ContactState.Clear, s.State);
        Assert.Equal(ContactState.Touching, Clearance.Pair(a, b, 0, .08).Minimum.State);
        var boxes = Projection.Wheels(d, Plane.Top).ToArray();
        Assert.Equal(.04, boxes[0].Bottom - boxes[1].Top, 12);
        Assert.Equal(-boxes[1].Bottom, boxes[3].Top, 12);
        var opposite = d with
        {
            Wheels = [a with { OffsetZ = -.44 }]
        };
        Assert.True(Clearance.Check(opposite, false).Single().Across);
    }

    [Fact]
    public void ContinuousMinimumBoundsEverySample()
    {
        for (int i = 0; i < 10; ++i)
        {
            var a = Arc(.03, 1.4 - i * .38, 2.1 - i * .25);
            var b = Arc(.14 + i * .28, 2 + i * .2, 3.3 + i * .3);
            var pair = Clearance.Pair(a, b, .1, .12);
            var x = Lever.From(a);
            var y = Lever.From(b);
            for (int k = 0; k <= 32; k++)
                for (int j = 0; j <= 32; j++)
                {
                    var p = x.At(x.Axis.Min + k * (x.Axis.Max - x.Axis.Min) / 32);
                    var q = y.At(y.Axis.Min + j * (y.Axis.Max - y.Axis.Min) / 32);
                    Assert.True(pair.Minimum.Radial <= double.Hypot(p.X - q.X, p.Y - q.Y) - .2 + 1e-10);
                }
        }
    }
}
