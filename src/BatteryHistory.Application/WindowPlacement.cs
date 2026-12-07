namespace BatteryHistory.Application;

public readonly record struct WindowBounds(int X, int Y, int Width, int Height)
{
    public WindowBounds Within(WindowBounds work)
    {
        if (work.Width <= 0 || work.Height <= 0)
            return this;
        var width = Math.Clamp(Width, 1, work.Width);
        var height = Math.Clamp(Height, 1, work.Height);
        return new(Math.Clamp(X, work.X, work.X + work.Width - width),
            Math.Clamp(Y, work.Y, work.Y + work.Height - height), width, height);
    }
}
