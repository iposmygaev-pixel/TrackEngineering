using System.Text.Json;
namespace TrackEngineering;

public static class Projects
{
    public static Model Read(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        foreach (var key in new[] { "Version", "Body", "Masses", "Wheels", "Requirements", "Belt" })
            if (!root.TryGetProperty(key, out _))
                throw new InvalidDataException(key);
        void Require(JsonElement node, params string[] keys)
        {
            foreach (var key in keys)
                if (!node.TryGetProperty(key, out _))
                    throw new InvalidDataException(key);
        }
        Require(root.GetProperty("Body"), "X", "Length", "Width", "Height", "Clearance", "Mounts");
        Require(root.GetProperty("Belt"), "Gauge", "Width", "Pitch", "Teeth", "Cord", "Thickness");
        Require(root.GetProperty("Requirements"), "Up", "Down", "Safety", "Side", "Speed", "Acceleration", "Wall", "Gap", "WorkMin", "WorkMax");
        foreach (var part in root.GetProperty("Masses").EnumerateArray())
            Require(part, "X", "Y", "Z", "Kg");
        foreach (var wheel in root.GetProperty("Wheels").EnumerateArray())
        {
            Require(wheel, "Id", "Kind", "X", "Y", "Radius", "K", "Width", "LockX", "LockY");
            if (wheel.TryGetProperty("Pivot", out var pivot) && pivot.ValueKind != JsonValueKind.Null)
                Require(pivot, "X", "Y", "Min", "Max");
            if (wheel.TryGetProperty("Spring", out var coil) && coil.ValueKind != JsonValueKind.Null)
                Require(coil, "X", "Y", "Distance", "Free", "Rate", "Minimum", "Tension");
        }
        var m = root.Deserialize<Model>() ?? throw new InvalidDataException();
        m.Validate();
        return m;
    }
    public static void Save(string path, Model m)
    {
        m.Validate();
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(m, new JsonSerializerOptions { WriteIndented = true }));
            if (File.Exists(path))
                File.Copy(path, path + ".bak", true);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
