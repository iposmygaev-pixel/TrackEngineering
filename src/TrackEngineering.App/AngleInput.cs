using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System.Globalization;

namespace TrackEngineering;

// The slider represents degrees, just like the adjacent editor. Only pointer
// and keyboard steps on the slider use ticks. Typed angles retain their precision.
internal sealed class AngleInput : Grid
{
    readonly Slider slider;
    readonly TextBox input;
    bool synchronizing;
    public double? Degrees { get; private set; }
    public event Action? Changed;

    public AngleInput(string id, string label, double min, double max, double? degrees, double? tick = null)
    {
        Degrees = degrees;
        ColumnDefinitions = new("*,86,Auto");
        VerticalAlignment = VerticalAlignment.Center;
        slider = new Slider
        {
            Name = id + "Slider", Minimum = min, Maximum = max, Value = degrees ?? Math.Clamp(0, min, max),
            TickFrequency = tick ?? 1, IsSnapToTickEnabled = tick.HasValue,
            SmallChange = tick ?? .1, Margin = new(0, 0, 8, 0)
        };
        input = new TextBox
        {
            Name = id + "Degrees", Text = degrees?.ToString("G15"), CornerRadius = new(0),
            HorizontalContentAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Padding = new(5, 4), MinHeight = 30, FontSize = 14
        };
        var unit = new TextBlock { Text = "°", Margin = new(3, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        SetColumn(input, 1);
        SetColumn(unit, 2);
        Children.Add(slider);
        Children.Add(input);
        Children.Add(unit);
        AutomationProperties.SetName(input, label + ", °");
        AutomationProperties.SetName(slider, label + ", °");
        ToolTip.SetTip(input, $"{label}   [{min:G12} … {max:G12}] °");
        input.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty || synchronizing)
                return;
            var text = input.Text?.Trim().Replace(',', '.').Replace('−', '-');
            var valid = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                && value >= min && value <= max;
            if (valid)
                input.ClearValue(TextBox.ForegroundProperty);
            else
                input.Foreground = Brushes.IndianRed;
            Degrees = valid ? value : null;
            if (valid)
            {
                synchronizing = true;
                try { slider.Value = value; }
                finally { synchronizing = false; }
            }
            Changed?.Invoke();
        };
        slider.ValueChanged += (_, _) =>
        {
            if (synchronizing)
                return;
            Degrees = slider.Value;
            synchronizing = true;
            try
            {
                input.ClearValue(TextBox.ForegroundProperty);
                input.Text = slider.Value.ToString("G15");
            }
            finally { synchronizing = false; }
            Changed?.Invoke();
        };
    }
}
