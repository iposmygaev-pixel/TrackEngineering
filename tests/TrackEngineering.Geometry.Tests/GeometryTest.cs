using Xunit;
namespace TrackEngineering;

public class GeometryTest
{
    Wheel W(double x, double r = .1) => new(Guid.NewGuid(), Kind.Road, x, 0, r);
    [Fact]
    public void CirclePair()
    {
        var s = Envelope.Wrap([W(0), W(1)]);
        Assert.Equal(2, s.Length);
        Assert.Equal(2 + Math.Tau * .1, s.Sum(a => a.Length), 12);
        Assert.Equal(s[0].Arc.Start, s[^1].Next);
        Assert.Equal(2.2 + Math.Tau * .1, Envelope.Wrap([W(0), W(1.1)]).Sum(a => a.Length), 12);
    }
    [Fact]
    public void Unequal()
    {
        var s = Envelope.Wrap([W(0, .3), W(.5, .05), W(1)], .01);
        Assert.Equal(2, s.Length);
        Assert.All(s, a => Assert.Equal(Math.Sqrt(.96), a.Straight, 12));
        Assert.Equal(Math.Tau, s.Sum(a => a.Arc.Sweep), 12);
        Assert.Single(Envelope.Wrap([W(0), W(0, .2)]));
    }
    [Theory]
    [InlineData(-1, 1, -20)]
    [InlineData(1, 1, 200)]
    [InlineData(-1, -1, 20)]
    [InlineData(1, -1, 160)]
    public void NewArmUsesPivotOrientation(int dx, int dy, double degrees)
    {
        var wheel = W(0);
        var pivot = Lever.Place(wheel, dx * .15 * Math.Cos(Math.PI / 9), dy * .15 * Math.Sin(Math.PI / 9));
        var lever = Lever.From(wheel with
        {
            Pivot = pivot
        });
        Assert.Equal(degrees, lever.Angle.In(Unit.Degree), 10);
        Assert.InRange(lever.Angle, pivot.Min, pivot.Max);
        Assert.Equal(0, lever.At(lever.Angle).X, 12);
        Assert.Equal(0, lever.At(lever.Angle).Y, 12);
    }
    [Fact]
    public void Arm()
    {
        var w = Model.Demo().Wheels[0];
        var a = Lever.From(w);
        Assert.Equal(.15, a.Length, 12);
        Assert.Equal(-Math.PI / 9, a.Angle, 12);
        Assert.Equal(w.Y, a.At(a.Angle).Y, 12);
    }
}

public class ContactTest
{
    [Fact]
    public void DemoSeparatesPointContactFromLossOfContact()
    {
        var m = Model.Demo();
        var path = Envelope.Wrap(m.Wheels, m.Belt.Cord);
        var road = TrackContact.Find(m.Wheels[1], m.Belt, path);
        Assert.Equal(TrackContactKind.Tangent, road.Kind);
        Assert.Equal(.016, road.Point!.Value.Y, 12);
        Assert.Equal(TrackContactKind.Gap, TrackContact.Find(m.Wheels[^1], m.Belt, path).Kind);
        var contacts = m.Wheels.Select(w => TrackContact.Find(w, m.Belt, path)).ToArray();
        Assert.Equal(Math.Tau, contacts.Sum(c => c.Sweep), 10);
        var raised = m.Wheels[1] with
        {
            Y = .1361
        };
        Assert.Equal(.0001, TrackContact.Find(raised, m.Belt, path).Gap!.Value, 12);
    }

    [Fact]
    public void InactiveNestedCircleAndOutsideWidth()
    {
        var outer = new Wheel(Guid.NewGuid(), Kind.Drive, 0, 0, .4);
        var inner = new Wheel(Guid.NewGuid(), Kind.Road, .03, .04, .1);
        var path = Envelope.Wrap([inner, outer], .008);
        Assert.Equal(.25, TrackContact.Find(inner, new(), path).Gap!.Value, 12);
        var shifted = inner with
        {
            OffsetZ = .3
        };
        var away = TrackContact.Find(shifted, new(), path);
        Assert.Equal(TrackContactKind.OutsideWidth, away.Kind);
        Assert.Null(away.Gap);
    }
}
