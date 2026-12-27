using Xunit;
namespace TrackEngineering;

public class DrawingTest
{
    static Anchor Point(double x, double y) => new(AnchorKind.Free, Position: new(x, y));
    static Vertex V(double x, double y) => new(Guid.NewGuid(), x, y);
    [Fact]
    public void OutlineUpdatesEnvelopeAndHistory()
    {
        var e = new Editor();
        e.StartTool(DraftTool.Outline);
        foreach (var p in new[] { Point(-.1, .2), Point(.8, .2), Point(1, .4), Point(.7, .6), Point(0, .5) })
            e.Pick(p);
        e.CloseOutline();
        var body = e.Data.Body;
        Assert.Equal(1.1, body.Length, 12);
        Assert.Equal(.2, body.Clearance);
        Assert.Equal(.4, body.Height, 12);
        e.Apply(e.Data with
        {
            Body = body with
            {
                Length = 2.2
            }
        });
        Assert.Equal(2.1, e.Data.Outline![2].X, 10);
        e.ChangeVertex(2, new(2.5, .4));
        Assert.Equal(2.6, e.Data.Body.Length, 10);
        e.InsertVertex(1);
        Assert.Equal(6, e.Data.Outline!.Length);
        e.RemoveVertex(2);
        Assert.Equal(5, e.Data.Outline!.Length);
        for (int i = 0; i < 5; i++)
            e.Undo();
        Assert.Null(e.Data.Outline);
        Assert.False(e.Dirty);
    }
    [Fact]
    public void InvalidContoursDoNotCommit()
    {
        var e = new Editor();
        Assert.Throws<InvalidDataException>(() => e.SetOutline([V(0, 0), V(1, 1), V(0, 1), V(1, 0)]));
        Assert.Throws<InvalidDataException>(() => e.SetOutline([V(0, 0), V(1, 0), V(.5, 0), V(0, 1)]));
        Assert.Throws<InvalidDataException>(() => e.SetOutline([V(0, 0), V(1, 0), V(.5, -1)]));
        Assert.False(e.Dirty);
    }
    [Fact]
    public void AngleUsesVertexSecondAndDistanceFollowsWheel()
    {
        var e = new Editor();
        e.StartTool(DraftTool.Angle);
        e.Pick(Point(2, 0));
        e.Pick(Point(1, 0));
        e.Pick(Point(1, 2));
        Assert.Equal(Math.PI / 2, Measurements.Value(e.Data, e.Data.Dimensions[0])!.Value, 12);
        var w = e.Wheels[0];
        e.StartTool(DraftTool.Distance);
        e.Pick(new(AnchorKind.Wheel, w.Id));
        e.Pick(Point(1, w.Y));
        e.Change(w.Move(.25, w.Y));
        Assert.Equal(.75, Measurements.Value(e.Data, e.Data.Dimensions[1]));
        e.Select([w.Id]);
        e.Delete();
        Assert.Single(e.Data.Dimensions);
        e.Undo();
        Assert.Equal(2, e.Data.Dimensions.Length);
    }
}
public class EditingHistoryTest
{
    [Fact]
    public void CornerAnchorsSurviveConvertingRectangleToVertices()
    {
        var vm = new Editor();
        vm.StartTool(DraftTool.Distance);
        vm.Pick(new(AnchorKind.Corner, Corner: 0));
        vm.Pick(new(AnchorKind.Corner, Corner: 1));
        vm.EditOutline();
        vm.ChangeVertex(1, new(1.7, .19));
        Assert.Equal(2, Measurements.Value(vm.Data, vm.Data.Dimensions.Single())!.Value, 10);
        Assert.False(vm.Data.Brief.Sources["L"].Assumed);
    }
}
