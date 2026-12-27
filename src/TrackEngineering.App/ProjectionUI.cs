using Avalonia;
using Avalonia.Media;
using System.Globalization;
namespace TrackEngineering;

public partial class Viewport
{
    void DrawProjection(DrawingContext c, IBrush ink, IBrush accent)
    {
        Rect Box(Extent e) => new(Screen(e.Left, e.Top), Screen(e.Right, e.Bottom));
        var model = vm.Data;
        if (BodyVisible)
            c.DrawRectangle(ColorOf("#4075a3c4"), new Pen(ink, 1.5), Box(Projection.Body(model, plane)));
        foreach (var box in Projection.Wheels(model, plane))
            if (BodyVisible)
                c.DrawRectangle(ColorOf("#25659fa2"), new Pen(accent, 1.4), Box(box));
        var cg = MassProperties.Centre(model.Masses);
        var centre = plane == Plane.Top ? Screen(cg.X, cg.Z) : Screen(cg.Z, cg.Y);
        if (ShowMasses)
            c.DrawEllipse(Brushes.DarkOrange, null, centre, 6, 6);
        var name = plane == Plane.Top ? vm.Lang.T("ВИД СВЕРХУ   /   X–Z", "TOP VIEW   /   X–Z") : vm.Lang.T("ВИД СПЕРЕДИ   /   Z–Y", "FRONT VIEW   /   Z–Y");
        c.DrawText(new FormattedText(name + vm.Lang.T("   •   просмотр", "   •   read only"), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 12, ink), new(14, 12));
    }
}
