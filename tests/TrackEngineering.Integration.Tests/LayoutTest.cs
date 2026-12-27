using Xunit;

namespace TrackEngineering;

public class LayoutTest
{
    [Theory]
    [InlineData("--new", 0)]
    [InlineData("--demo", 7)]
    public void StartMode(string argument, int count)
    {
        var vm = Editor.Start([argument]);
        Assert.Equal(count, vm.Wheels.Length);
        Assert.False(vm.Dirty);
        Assert.Null(vm.Path);
        vm.Data.Validate();
    }

    [Fact]
    public void EmptyLayoutCanBeDesignedUndoneAndRedone()
    {
        var vm = Editor.Start(["--new"]);
        vm.Add(Kind.Road, .25, .116);
        var original = vm.Current!;
        vm.Change(original with
        {
            Pivot = new(.10, .116)
        });
        vm.Change(vm.Current!.Move(.32, .116));
        Assert.Equal(.22, Lever.From(vm.Current!).Length, 10);
        vm.Undo();
        Assert.Equal(.25, vm.Current!.X);
        vm.Undo();
        Assert.Null(vm.Current!.Pivot);
        vm.Undo();
        Assert.Empty(vm.Wheels);
        Assert.False(vm.Dirty);
        vm.Undo(true);
        Assert.Equal(original, vm.Current);
    }

    [Fact]
    public void SidesRoundTripAndSymmetricCheckIsGuarded()
    {
        var vm = new Editor();
        vm.SplitSides();
        vm.SwitchSide(true);
        var initial = vm.Wheels[0];
        vm.Change(initial.Move(.012, .136));
        Assert.Equal(0, vm.Data.Wheels[0].X);
        Assert.Throws<ArgumentException>(() => Study.Check(vm.Data, new(0)));
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".trackproj");
        try
        {
            vm.Save(path);
            vm.New();
            vm.Open(path);
            Assert.Equal(.012, vm.Data.RightWheels![0].X);
            Assert.NotEqual(vm.Data.Wheels[0].Id, vm.Data.RightWheels![0].Id);
            vm.SwitchSide(true);
            vm.MakeSymmetric();
            Assert.Null(vm.Data.RightWheels);
            Assert.Equal(.012, vm.Data.Wheels[0].X);
            vm.Undo();
            Assert.True(vm.Right);
            Assert.False(vm.Dirty);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void GroupOperationsAreAtomic()
    {
        var vm = new Editor();
        var wheels = vm.Wheels;
        vm.Select(wheels.Take(2).Select(w => w.Id));
        vm.Copy();
        vm.Paste();
        Assert.Equal(9, vm.Wheels.Length);
        Assert.Equal(2, vm.Selected.Count);
        Assert.Equal(wheels[0].Pivot!.X + .05, vm.Wheels[7].Pivot!.X, 10);
        vm.Undo();
        vm.Paste(true);
        Assert.Equal(1, vm.Wheels[7].X, 10);
        Assert.Equal(Math.PI - Lever.From(wheels[0]).Angle, Lever.From(vm.Wheels[7]).Angle, 10);
        vm.Undo();
        vm.Change(wheels[0] with
        {
            LockX = true
        });
        Assert.Throws<InvalidOperationException>(vm.Delete);
        Assert.Equal(7, vm.Wheels.Length);
    }
}
