using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using System.Xml.Linq;
namespace TrackEngineering;

// Shared 24×24 stroke paths. Only the application's embedded sprite is loaded.
internal sealed class Symbol : Control
{
    static readonly Lazy<Dictionary<string, StreamGeometry>> shapes = new(Load);
    static Dictionary<string, StreamGeometry> Load()
    {
        using var stream = typeof(Symbol).Assembly.GetManifestResourceStream("TrackEngineering.Icons")!;
        return XDocument.Load(stream).Root!.Elements().ToDictionary(x => x.Attribute("id")!.Value,
            x => StreamGeometry.Parse(x.Attribute("d")!.Value));
    }
    readonly string name;
    readonly IPen stroke;
    public Symbol(string key, IBrush brush, double size = 18)
    {
        name = key;
        Width = Height = size;
        IsHitTestVisible = false;
        stroke = new Pen(brush, size < 18 ? 2 : 1.75, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    }
    public override void Render(DrawingContext c)
    {
        using (c.PushTransform(Matrix.CreateScale(Bounds.Width / 24, Bounds.Height / 24)))
            c.DrawGeometry(null, stroke, shapes.Value[name]);
    }
}
