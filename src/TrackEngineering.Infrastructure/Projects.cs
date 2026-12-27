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
        var version = root.GetProperty("Version").GetInt32();
        if (version is not (1 or 2 or 3))
            throw new InvalidDataException($"Version {version}");
        if (version == 3)
            Require(root, "Brief", "Outline", "Dimensions", "Datum");
        if (version >= 2)
            Require(root, "RightWheels");
        IEnumerable<JsonElement> wheels = root.GetProperty("Wheels").EnumerateArray();
        if (root.TryGetProperty("RightWheels", out var right) && right.ValueKind != JsonValueKind.Null)
        {
            if (version == 1)
                throw new InvalidDataException("RightWheels");
            wheels = wheels.Concat(right.EnumerateArray());
        }
        foreach (var wheel in wheels)
        {
            Require(wheel, "Id", "Kind", "X", "Y", "Radius", "K", "Width", "LockX", "LockY");
            if (wheel.TryGetProperty("Pivot", out var pivot) && pivot.ValueKind != JsonValueKind.Null)
                Require(pivot, "X", "Y", "Min", "Max");
            if (wheel.TryGetProperty("Rotary", out var rotary) && rotary.ValueKind != JsonValueKind.Null)
                Require(rotary, "Min", "Max", "Radius", "Angle");
            if (wheel.TryGetProperty("Guide", out var guide) && guide.ValueKind != JsonValueKind.Null)
                Require(guide, "Min", "Max", "Direction", "Position");
            if (wheel.TryGetProperty("Spring", out var coil) && coil.ValueKind != JsonValueKind.Null)
                Require(coil, "X", "Y", "Distance", "Free", "Rate", "Minimum", "Tension");
        }
        var m = root.Deserialize<Model>() ?? throw new InvalidDataException();
        if (m.Version < 3)
            m = m with
            {
                Version = 3
            };
        m.Validate();
        return m;
    }
    public static void Save(string path, Model m, bool backup = true)
    {
        m.Validate();
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(m, new JsonSerializerOptions { WriteIndented = true }));
            if (backup && File.Exists(path))
                File.Copy(path, path + ".bak", true);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
