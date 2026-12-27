using Xunit;
namespace TrackEngineering;

public class ArmMotionTest
{
    static Wheel ArmWheel() => Model.Demo().Wheels[0] with { Spring = new(.04, .4, .08, .3, 5000, .1) };

    [Fact]
    public void RotationPreservesLengthAndStopsAtLimitsOnBothOrientations()
    {
        var w = ArmWheel();
        var p = w.Pivot!;
        var up = ArmMotion.Move(w, ArmMode.Rotate, 1, 1);
        Assert.Equal(p.Max, Lever.From(up).Angle, 12);
        Assert.Equal(.15, Lever.From(up).Length, 12);
        var down = ArmMotion.Move(w, ArmMode.Rotate, .01, -1);
        Assert.Equal(p.Min, Lever.From(down).Angle, 12);
        var mirrored = w with
        {
            X = 2 * p.X - w.X,
            Pivot = p with
            {
                Min = Math.PI,
                Max = Math.PI - p.Min
            }
        };
        var rotated = ArmMotion.Move(mirrored, ArmMode.Rotate, p.X - 1, p.Y - .1);
        Assert.Equal(Math.PI + Math.Atan(.1), Lever.From(rotated).Angle, 12);
        Assert.Equal(.15, Lever.From(rotated).Length, 12);
    }

    [Fact]
    public void ResizeProjectsAlongArmAndPreservesPivot()
    {
        var w = ArmWheel();
        var p = w.Pivot!;
        double t = Lever.From(w).Angle;
        var moved = ArmMotion.Move(w, ArmMode.Resize, p.X + .2 * Math.Cos(t) - .05 * Math.Sin(t), p.Y + .2 * Math.Sin(t) + .05 * Math.Cos(t));
        Assert.Equal(.2, Lever.From(moved).Length, 12);
        Assert.Equal(t, Lever.From(moved).Angle, 12);
        Assert.Equal(w.Pivot, moved.Pivot);
        Assert.Equal(w, ArmMotion.Move(w, ArmMode.Resize, p.X - .1, p.Y));
        Assert.Throws<ArgumentOutOfRangeException>(() => ArmMotion.Resize(w, 0));
    }

    [Fact]
    public void TranslationMovesSpringAndLockedCoordinatesRemainFixed()
    {
        var w = ArmWheel() with
        {
            LockX = true
        };
        var moved = ArmMotion.Move(w, ArmMode.Translate, .1, w.Y + .04);
        Assert.Equal(w.X, moved.X);
        Assert.Equal(w.Pivot!.X, moved.Pivot!.X);
        Assert.Equal(w.Pivot.Y + .04, moved.Pivot.Y, 12);
        Assert.Equal(w.Spring!.Y + .04, moved.Spring!.Y, 12);
        Assert.Equal(w, ArmMotion.Move(w, ArmMode.Rotate, .1, .2));
        Assert.Equal(w, ArmMotion.Move(w, ArmMode.Resize, .1, .2));
        var pivot = ArmMotion.Move(w, ArmMode.Pivot, .1, .2);
        Assert.Equal(w with
        {
            Pivot = w.Pivot with
            {
                X = .1,
                Y = .2
            }
        }, pivot);
        Assert.Equal(w, ArmMotion.Move(w, ArmMode.Pivot, w.X, w.Y));
    }
}
