using Xunit;
namespace TrackEngineering;

public class ProjectionTest
{
    [Fact]
    public void WheelWidthAndGaugeDetermineSidePlanes()
    {
        var d = Model.Demo();
        var top = Projection.Wheels(d, Plane.Top).ToArray();
        Assert.Equal(14, top.Length);
        Assert.Equal(-.48, top[0].Bottom, 10);
        Assert.Equal(.48, top[7].Top, 10);
        var front = Projection.Wheels(d, Plane.Front).First();
        Assert.Equal(.016, front.Bottom, 10);
        Assert.Equal(.08, front.Right - front.Left, 10);
        Assert.Equal(1.15, Projection.Body(d, Plane.Front).Right * 2, 10);
    }
}
