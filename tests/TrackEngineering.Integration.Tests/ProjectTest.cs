using Xunit;
namespace TrackEngineering;

public class ProjectTest
{
    [Fact]
    public void BadProjectKeepsOriginal()
    {
        var v = new Editor();
        var initial = v.Data;
        var path = Path.GetTempFileName();
        try
        {
            Projects.Save(path, initial);
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"Radius\"", "\"Other\""));
            Assert.Throws<InvalidDataException>(() => v.Open(path));
            Assert.Same(initial, v.Data);
        }
        finally { File.Delete(path); File.Delete(path + ".bak"); }
    }
}
