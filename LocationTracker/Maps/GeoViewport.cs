namespace LocationTracker;

internal readonly record struct GeoPoint(double Latitude, double Longitude)
{
    internal static bool IsValid(double latitude, double longitude) =>
        double.IsFinite(latitude) && latitude is >= -90 and <= 90 &&
        double.IsFinite(longitude) && longitude is >= -180 and <= 180;

    internal double X => (Longitude + 180) / 360;

    // Web Mercator shares the street map's tile projection. Its poles are clipped.
    internal double Y
    {
        get
        {
            var radians = Math.Clamp(Latitude, -85.05112878, 85.05112878) * Math.PI / 180;
            return (1 - Math.Asinh(Math.Tan(radians)) / Math.PI) / 2;
        }
    }

    internal static double ToLatitude(double y) => Math.Atan(Math.Sinh(Math.PI * (1 - 2 * y))) * 180 / Math.PI;
    internal static double ToLongitude(double x) => x * 360 - 180;
    internal static double Wrap(double x) => x - Math.Floor(x);
}

internal readonly record struct GeoViewport(double Left, double Top, double Width, double Height)
{
    internal static GeoViewport Sample { get; } = FromBounds(37.7616, -122.4770, 37.7790, -122.4588);
    internal static GeoViewport Default { get; } = FromBounds(-45, -90, 65, 90);

    internal double Right => Left + Width;
    internal double Bottom => Top + Height;
    internal double CenterX => Left + Width / 2;

    internal bool Contains(GeoPoint point)
    {
        var x = UnwrapX(point.X);
        var y = point.Y;
        return x >= Left && x <= Right && y >= Top && y <= Bottom;
    }

    internal static GeoViewport FromBounds(double south, double west, double north, double east)
    {
        var topLeft = new GeoPoint(north, west);
        var bottomRight = new GeoPoint(south, east);
        return new GeoViewport(topLeft.X, topLeft.Y, (east - west) / 360, bottomRight.Y - topLeft.Y);
    }

    internal static GeoViewport Fit(IReadOnlyList<GeoPoint> points)
    {
        if (points.Count == 0)
        {
            return Default;
        }

        var longitudes = points.Select(point => GeoPoint.Wrap(point.X)).Order().ToArray();
        var west = longitudes[0];
        var largestGap = 1 + longitudes[0] - longitudes[^1];
        for (var i = 1; i < longitudes.Length; i++)
        {
            // Leave the largest empty longitude gap outside the view to fit routes across ±180°.
            var gap = longitudes[i] - longitudes[i - 1];
            if (gap > largestGap)
            {
                largestGap = gap;
                west = longitudes[i];
            }
        }

        var top = points.Min(point => point.Y);
        var bottom = points.Max(point => point.Y);
        const double minimumSpan = 0.003 / 360;
        var width = Math.Clamp((1 - largestGap) * 1.35, minimumSpan, 1);
        var height = Math.Clamp((bottom - top) * 1.35, minimumSpan, 1);
        return new GeoViewport(west + (1 - largestGap - width) / 2,
            Math.Clamp((top + bottom - height) / 2, 0, 1 - height), width, height);
    }

    internal GeoViewport ResizeToAspect(double aspect, bool crop)
    {
        var viewportIsWider = Width / Height > aspect;
        var resizeWidth = crop ? viewportIsWider : !viewportIsWider;
        return resizeWidth
            ? new GeoViewport(CenterX - Height * aspect / 2, Top, Height * aspect, Height)
            : new GeoViewport(Left, Top + (Height - Width / aspect) / 2, Width, Width / aspect);
    }

    internal double UnwrapX(double x) => x + Math.Round(CenterX - x);
}
