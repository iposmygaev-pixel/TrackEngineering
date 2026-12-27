using Xunit;
namespace TrackEngineering;

public class DemoTest
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TrailingArmsHaveUpperPivotsAndCorrectTravel(bool file)
    {
        var model = file ? Projects.Read(Path.Combine(AppContext.BaseDirectory, "Demo.trackproj")) : Model.Demo();
        var road = model.Wheels.Where(w => w.Kind == Kind.Road).ToArray();
        Assert.Equal(4, road.Length);
        foreach (var w in road)
        {
            var lever = Lever.From(w);
            var axis = lever.Axis;
            Assert.True(axis.X < w.X && axis.Y > w.Y);
            Assert.Equal(.18730302149885, axis.Y, 12);
            Assert.Equal(.15, lever.Length, 12);
            Assert.Equal(-20, lever.Angle.In(Unit.Degree), 10);
            Assert.Equal(-40, axis.Min.In(Unit.Degree), 10);
            Assert.Equal(0, axis.Max);
            Assert.Equal(.05130302150, lever.At(axis.Max).Y - w.Y, 10);
            Assert.Equal(.04511512, w.Y - lever.At(axis.Min).Y, 7);
            Assert.Equal(.09641814, lever.At(axis.Max).Y - lever.At(axis.Min).Y, 7);
        }
    }
}
