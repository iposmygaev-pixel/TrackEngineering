namespace TrackEngineering;

public enum ArmMode
{
    Free, Rotate, Resize, Translate, Pivot
}

public static class ArmMotion
{
    // Target is the wheel centre except when dragging the fixed pivot itself.
    public static Wheel Move(Wheel wheel, ArmMode mode, double x, double y)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y))
            throw new ArgumentOutOfRangeException(nameof(x));
        var lever = Lever.From(wheel);
        var p = lever.Axis;
        if (mode == ArmMode.Pivot)
            return x == wheel.X && y == wheel.Y ? wheel : wheel with
            {
                Pivot = p with
                {
                    X = x,
                    Y = y
                }
            };
        var moved = wheel.Move(x, y);
        if (mode == ArmMode.Translate)
        {
            double dx = moved.X - wheel.X, dy = moved.Y - wheel.Y;
            return moved with
            {
                Pivot = p with
                {
                    X = p.X + dx,
                    Y = p.Y + dy
                },
                Spring = wheel.Spring is { } s ? s with
                {
                    X = s.X + dx,
                    Y = s.Y + dy
                } : null
            };
        }
        if (mode == ArmMode.Free)
            return moved.X == p.X && moved.Y == p.Y ? wheel : moved;
        if (wheel.LockX || wheel.LockY || x == p.X && y == p.Y)
            return wheel;
        if (mode == ArmMode.Resize)
        {
            double projected = (x - p.X) * Math.Cos(lever.Angle) + (y - p.Y) * Math.Sin(lever.Angle);
            return projected > 0 ? Resize(wheel, projected) : wheel;
        }
        if (mode != ArmMode.Rotate)
            throw new ArgumentOutOfRangeException(nameof(mode));
        var angle = Math.Atan2(y - p.Y, x - p.X);
        var mid = (p.Min + p.Max) / 2;
        angle = mid + Math.IEEERemainder(angle - mid, Math.Tau);
        var point = lever.At(Math.Clamp(angle, p.Min, p.Max));
        return wheel.Move(point.X, point.Y);
    }

    public static Wheel Resize(Wheel wheel, double length)
    {
        if (!double.IsFinite(length) || length <= 0)
            throw new ArgumentOutOfRangeException(nameof(length));
        if (wheel.LockX || wheel.LockY)
            throw new InvalidOperationException("Locked coordinate");
        var lever = Lever.From(wheel);
        var point = (lever with
        {
            Length = length
        }).At(lever.Angle);
        return wheel.Move(point.X, point.Y);
    }
}
