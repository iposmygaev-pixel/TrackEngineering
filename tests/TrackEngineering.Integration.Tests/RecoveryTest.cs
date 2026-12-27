using Xunit;
namespace TrackEngineering;

public class RecoveryTest
{
    [Fact]
    public void JournalAndRecentFilesDoNotOverwriteProject()
    {
        var dir = Directory.CreateTempSubdirectory("track-recovery-");
        try
        {
            var path = Path.Combine(dir.FullName, "test.trackproj");
            var editor = new Editor();
            editor.Save(path);
            var prior = File.ReadAllText(path);
            var first = new SessionStore(dir.FullName);
            first.Remember(path);
            first.Remember(path);
            editor.EditOutline();
            editor.StartTool(DraftTool.Distance);
            editor.Pick(new(AnchorKind.Vertex, editor.Data.Outline![0].Id));
            editor.Pick(new(AnchorKind.Wheel, editor.Data.Wheels[0].Id));
            editor.StoreLoading("example");
            first.Checkpoint(editor.Data);
            editor.SplitSides();
            first.Checkpoint(editor.Data);
            Assert.Empty(first.Recoveries());
            var second = new SessionStore(dir.FullName);
            var recovery = Assert.Single(second.Recoveries());
            Assert.Equal(path, Assert.Single(second.Recent()));
            var restored = new Editor();
            restored.Recover(recovery);
            Assert.Null(restored.Path);
            Assert.True(restored.Dirty);
            Assert.NotNull(restored.Data.RightWheels);
            Assert.Equal(editor.Data.Dimensions, restored.Data.Dimensions);
            Assert.Equal("example", restored.Data.Brief.Loadings.Single().Name);
            Assert.Equal(prior, File.ReadAllText(path));
            first.Clear();
            Assert.Empty(second.Recoveries());
            restored.Save(path);
            Assert.Equal(prior, File.ReadAllText(path + ".bak"));
        }
        finally { dir.Delete(true); }
    }
}
