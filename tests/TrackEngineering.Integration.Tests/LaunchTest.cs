using Xunit;
using System.Text.Json;
namespace TrackEngineering;

public class LaunchTest
{
    [Fact]
    public void SharedProfilesLaunchExpectedLayouts()
    {
        using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "launchSettings.json")));
        var profiles = settings.RootElement.GetProperty("profiles");
        Assert.Equal(2, profiles.EnumerateObject().Count());
        foreach (var name in new[] { "Editor", "Demo" })
        {
            var profile = profiles.GetProperty("TrackEngineering." + name);
            Assert.Equal("Project", profile.GetProperty("commandName").GetString());
            var args = profile.GetProperty("commandLineArgs").GetString()!.Split(' ');
            Assert.Equal(name == "Demo", Editor.Start(args).IsDemo);
        }
    }

    [Fact]
    public void LegacyProjectOpensWithoutRewriting()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Demo.trackproj");
        var before = File.ReadAllText(path);
        var model = Projects.Read(path);
        Assert.Equal(3, model.Version);
        Assert.Null(model.RightWheels);
        Assert.Equal(800, MassProperties.Centre(model.Masses).Kg);
        Assert.Equal(before, File.ReadAllText(path));
    }
}
