using Xunit;
namespace TrackEngineering;

public class ContactWidthTest
{
    [Fact]
    public void ExcludesUnengagedRoadWheelFromSuccessfulCheck()
    {
        var model = Model.Demo();
        model.Wheels[1] = model.Wheels[1] with
        {
            OffsetZ = .25
        };
        Assert.Throws<ArgumentException>(() => Study.Check(model, new(0)));
    }
}
