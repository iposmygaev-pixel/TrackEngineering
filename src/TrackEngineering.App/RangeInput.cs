using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System.Globalization;

namespace TrackEngineering;

// Values and bounds use the displayed unit. Only slider interaction snaps to ticks.
internal sealed class RangeInput : Grid
{
    readonly Slider slider;
    readonly TextBox input;
    bool synchronizing;
    public double? Number
    {
        get; private set;
    }
    public event Action? Changed;
    public void SetNumber(double value) => input.Text = value.ToString("R");

    public RangeInput(string id, string label, double min, double max, double? initial, double? tick = null, string suffix = "°")
    {
        Number = initial;
        ColumnDefinitions = new("*,86,Auto");
        VerticalAlignment = VerticalAlignment.Center;
        slider = new Slider
        {
            Name = id + "Slider",
            Minimum = min,
            Maximum = max,
            Value = initial ?? Math.Clamp(0, min, max),
            TickFrequency = tick ?? 1,
            IsSnapToTickEnabled = tick.HasValue,
            SmallChange = tick ?? .1,
            Margin = new(0, 0, 8, 0)
        };
        input = new TextBox
        {
            Name = id + (suffix == "°" ? "Degrees" : "Millimetres"),
            Text = initial?.ToString("G15"),
            CornerRadius = new(0),
            HorizontalContentAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new(5, 4),
            MinHeight = 30,
            FontSize = 14
        };
        var unit = new TextBlock { Text = suffix, Margin = new(3, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        SetColumn(input, 1);
        SetColumn(unit, 2);
        Children.Add(slider);
        Children.Add(input);
        Children.Add(unit);
        AutomationProperties.SetName(input, label + ", " + suffix);
        AutomationProperties.SetName(slider, label + ", " + suffix);
        ToolTip.SetTip(input, $"{label}   [{min:G12} … {max:G12}] {suffix}");
        input.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty || synchronizing)
                return;
            var text = input.Text?.Trim().Replace(',', '.').Replace('−', '-');
            var valid = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                && double.IsFinite(value)
                // A round trip through radians can shift an exact endpoint by a few ULPs.
                && value >= Math.BitDecrement(Math.BitDecrement(min))
                && value <= Math.BitIncrement(Math.BitIncrement(max));
            if (valid)
                value = Math.Clamp(value, min, max);
            if (valid)
                input.ClearValue(TextBox.ForegroundProperty);
            else
                input.Foreground = Brushes.IndianRed;
            Number = valid ? value : null;
            if (valid)
            {
                synchronizing = true;
                try
                {
                    slider.Value = value;
                }
                finally { synchronizing = false; }
            }
            Changed?.Invoke();
        };
        slider.ValueChanged += (_, _) =>
        {
            if (synchronizing)
                return;
            Number = slider.Value;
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
