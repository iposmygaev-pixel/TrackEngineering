using Xunit;
namespace TrackEngineering;

public class MassTest
{
    [Fact] public void DemoCentre() => Assert.Equal(new Mass(800, .45, .48125), MassProperties.Centre(Model.Demo().Masses));
}
