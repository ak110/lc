namespace Launcher.Core;

public static class DpiScaler
{
    public const int BaseDpi = 96;

    public static int ToDevice(int logical, int dpi)
    {
        int effectiveDpi = dpi > 0 ? dpi : BaseDpi;
        return (int)Math.Round(logical * (effectiveDpi / (double)BaseDpi), MidpointRounding.AwayFromZero);
    }

    public static int ToLogical(int device, int dpi)
    {
        int effectiveDpi = dpi > 0 ? dpi : BaseDpi;
        return (int)Math.Round(device * (BaseDpi / (double)effectiveDpi), MidpointRounding.AwayFromZero);
    }

    public static Size ToDevice(Size logical, int dpi) =>
        new(ToDevice(logical.Width, dpi), ToDevice(logical.Height, dpi));

    public static Size ToLogical(Size device, int dpi) =>
        new(ToLogical(device.Width, dpi), ToLogical(device.Height, dpi));

    public static Point ToDevice(Point logical, int dpi) =>
        new(ToDevice(logical.X, dpi), ToDevice(logical.Y, dpi));

    public static Point ToLogical(Point device, int dpi) =>
        new(ToLogical(device.X, dpi), ToLogical(device.Y, dpi));
}
