using Xunit;
namespace TrackEngineering;

public class IdlerTest
{
    static Wheel Fixed => new(Guid.NewGuid(), Kind.Road, 0, 0, .1);
    static Wheel Idler(double x, double y, double direction = 0) =>
        new(Guid.NewGuid(), Kind.Idler, x, y, .1, Guide: new(-.2, .2, direction));

    [Fact]
    public void EqualDiscsGiveLinearLengthAndCorrectEndpoint()
    {
        var w = Idler(1, 0);
        var guide = new IdlerTravel([Fixed, w], w.Id, .008);
        double L(double s) => 2 * (1 + s) + Math.Tau * .108;
        foreach (var s in new[] { -.2, -.08831, 0, .028, .2 })
        {
            Assert.Equal(L(s), guide.Length(s), 12);
            var fit = guide.Solve(L(s));
            Assert.Equal(FitState.Solved, fit.State);
            var solution = Assert.Single(fit.Solutions);
            Assert.InRange(Math.Abs(s - solution.Position), 0, 1e-9);
            Assert.InRange(Math.Abs(solution.Residual), 0, 1e-9);
        }
        Assert.Equal(FitState.Unreachable, guide.Solve(L(.21)).State);
        Assert.Equal(FitState.Unreachable, guide.Solve(L(-.21)).State);
        Assert.Throws<ArgumentOutOfRangeException>(() => guide.At(.3));
    }

    [Fact]
    public void TwoSolutionsAroundInteriorMinimum()
    {
        var w = Idler(0, .4);
        var guide = new IdlerTravel([Fixed, w], w.Id, 0);
        var roots = guide.Solve(.82 + Math.Tau * .1).Solutions;
        Assert.Equal(2, roots.Length);
        Assert.Equal(-.09, roots[0].Position, 8);
        Assert.Equal(.09, roots[1].Position, 8);
        var tangent = Assert.Single(guide.Solve(.8 + Math.Tau * .1).Solutions);
        Assert.InRange(Math.Abs(tangent.Position), 0, 1e-7);
    }

    [Fact]
    public void InactiveIdlerDoesNotGiveSpuriousPosition()
    {
        var w = Idler(.5, 0) with
        {
            Radius = .06
        };
        var travel = new IdlerTravel([Fixed, Fixed with { X = 1 }, w], w.Id, 0);
        Assert.Equal(FitState.NoWrap, travel.Solve(2 + Math.Tau * .1).State);
        Assert.Empty(travel.Solve(2 + Math.Tau * .1).Solutions);
    }

    [Fact]
    public void IncrementalLengthMatchesFullEnvelopeDuringContactChanges()
    {
        var d = Model.Demo();
        var w = d.Wheels.Single(x => x.Kind == Kind.Idler) with
        {
            Guide = new(-1.6, .35, .29)
        };
        var ws = d.Wheels.Select(x => x.Id == w.Id ? w : x).ToArray();
        var travel = new IdlerTravel(ws, w.Id, d.Belt.Cord);
        for (int i = 0; i <= 96; i++)
        {
            double s = -1.6 + i * .02;
            var moved = travel.At(s);
            var path = Envelope.Wrap(ws.Select(x => x.Id == w.Id ? moved : x).ToArray(), d.Belt.Cord);
            Assert.Equal(path.Sum(x => x.Length), travel.Length(s), 10);
        }
    }

    [Fact]
    public void ClearEndpointsCanHideCollisionOnLinearGuide()
    {
        var w = Idler(-.3, .05) with
        {
            Guide = new(0, .6, 0)
        };
        var other = Fixed;
        var guide = new IdlerTravel([other, w], w.Id, 0);
        Assert.Equal(ContactState.Clear, Clearance.At(w, other, 0, 0).State);
        Assert.Equal(ContactState.Clear, Clearance.At(guide.At(.6), other, 0, 0).State);
        Assert.Equal(ContactState.Interference, guide.Along(.6, other, 0, 0).State);
        Assert.Equal(ContactState.Clear, guide.Along(.6, other, 0, .2).State);
    }

    [Fact]
    public void OnlyLockInDirectionOfTravelPreventsMotion()
    {
        var w = Idler(1, 0, Math.PI / 2) with
        {
            LockX = true
        };
        var vertical = new IdlerTravel([Fixed, w], w.Id, 0);
        Assert.Equal(w.X, vertical.At(.1).X);
        Assert.Equal(.1, vertical.At(.1).Y, 12);
        var locked = new IdlerTravel([Fixed, w with { LockY = true }], w.Id, 0);
        Assert.Throws<InvalidOperationException>(() => locked.At(.1));
        Assert.Throws<InvalidOperationException>(() => locked.Solve(2.6));
    }
}
