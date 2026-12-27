using Xunit;
namespace TrackEngineering;

public class RotaryGuideTest
{
    static Wheel Disc(double x, double y) => new(Guid.NewGuid(), Kind.Road, x, y, .1);
    static Wheel Idler(double axis, double radius, double start, double end, double angle = 0) =>
        new(Guid.NewGuid(), Kind.Idler, axis + radius * Math.Cos(angle), radius * Math.Sin(angle), .1,
            Rotary: new(radius, start, end, angle));

    [Fact]
    public void TwoRootsAndGrazingMaximum()
    {
        const double r = .2;
        var idler = Idler(1, r, -1.53, 1.19);
        var travel = new IdlerTravel([Disc(0, 0), idler], idler.Id, .008);
        double Length(double theta) => Math.Tau * .108 + 2 * Math.Sqrt(1 + r * r + 2 * r * Math.Cos(theta));
        var fit = travel.Solve(Length(.721));
        Assert.Equal(FitState.Solved, fit.State);
        Assert.Equal(2, fit.Solutions.Length);
        Assert.Equal(-.721, fit.Solutions[0].Position / r, 8);
        Assert.Equal(.721, fit.Solutions[1].Position / r, 8);
        Assert.Equal(Length(0), fit.MaxLength, 9);
        Assert.Equal(Length(-1.53), fit.MinLength, 9);
        var tangent = Assert.Single(travel.Solve(Length(0)).Solutions);
        Assert.InRange(Math.Abs(tangent.Position), 0, .00001);
        Assert.Equal(FitState.Unreachable, travel.Solve(Length(0) + .001).State);
        Assert.Equal(-1.53, Assert.Single(travel.Solve(Length(-1.53)).Solutions).Position / r, 8);
    }

    [Fact]
    public void FourRootsOnFullRevolution()
    {
        var idler = Idler(0, .35, -Math.PI, Math.PI);
        var wheels = new[] { Disc(-.65, 0), Disc(.65, 0), idler };
        var travel = new IdlerTravel(wheels, idler.Id, .008);
        var target = travel.Length(.35 * .53);
        var fit = travel.Solve(target);
        Assert.Equal(FitState.Solved, fit.State);
        Assert.Equal(4, fit.Solutions.Length);
        foreach (var solution in fit.Solutions)
        {
            var moved = travel.At(solution.Position);
            var path = Envelope.Wrap([wheels[0], wheels[1], moved], .008);
            Assert.Equal(target, path.Sum(p => p.Length), 8);
        }
    }

    [Fact]
    public void InactiveIdlerOnEntireOffCentreOrbit()
    {
        var w = Idler(.05, .08, -Math.PI, Math.PI);
        var left = Disc(-1, 0) with
        {
            Radius = .4
        };
        var right = Disc(1, 0) with
        {
            Radius = .4
        };
        var t = new IdlerTravel([left, right, w], w.Id, 0);
        var fit = t.Solve(4 + Math.Tau * .4);
        Assert.Equal(FitState.NoWrap, fit.State);
        Assert.Empty(fit.Solutions);
        Assert.True(fit.Evaluations < 50);
        Assert.Equal(FitState.Unreachable, t.Solve(6).State);
    }

    [Fact]
    public void ConstantPerimeterAndLockedCoordinate()
    {
        var w = Idler(0, 1, -2, 1);
        var t = new IdlerTravel([Disc(0, 0), w], w.Id, 0);
        Assert.Equal(FitState.NonUnique, t.Solve(2 + .1 * Math.Tau).State);
        var locked = new IdlerTravel([Disc(0, 0), w with { LockX = true }], w.Id, 0);
        Assert.True(locked.Blocked);
        Assert.Throws<InvalidOperationException>(() => locked.At(.3));
    }

    [Fact]
    public void ArcHitsStationaryWheelAlthoughChordIsClear()
    {
        var w = Idler(0, 1, -1, 1, -1);
        var other = Disc(1, 0);
        var t = new IdlerTravel([w, other], w.Id, 0);
        Assert.Equal(ContactState.Interference, t.Along(1, other, 0, 0).State);
        Assert.Equal(ContactState.Clear, t.Along(1, other, .15, 0).State);
        Assert.Equal(ContactState.Clear, t.Along(-.3, other, 0, 0).State);
        var moved = t.At(.6);
        Assert.Equal(0, moved.Rotary!.Axis(moved).X, 12);
        Assert.Equal(0, moved.Rotary.Axis(moved).Y, 12);
    }
}
