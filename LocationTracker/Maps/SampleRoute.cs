namespace LocationTracker;

internal static class SampleRoute
{
    internal static IReadOnlyList<GeoPoint> Points { get; } = Create();

    private static List<GeoPoint> Create()
    {
        var points = new List<GeoPoint>();
        // A deterministic example around Golden Gate Park. Nothing here is recorded from a device.
        AddLeg(points, new(37.7759, -122.4731), new(37.7720, -122.4736), 18);
        AddLeg(points, new(37.7720, -122.4736), new(37.7707, -122.4706), 33);
        AddLeg(points, new(37.7707, -122.4706), new(37.7708, -122.4664), 55);
        AddLeg(points, new(37.7708, -122.4664), new(37.7697, -122.4634), 25);
        AddLeg(points, new(37.7697, -122.4634), new(37.7660, -122.4630), 16);
        AddLeg(points, new(37.7708, -122.4674), new(37.7692, -122.4681), 46);
        AddLeg(points, new(37.7692, -122.4681), new(37.7662, -122.4690), 21);
        AddLeg(points, new(37.7662, -122.4690), new(37.7647, -122.4722), 14);
        return points;
    }

    private static void AddLeg(List<GeoPoint> points, GeoPoint start, GeoPoint end, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var progress = i / (double)(count - 1);
            var curve = Math.Sin(Math.PI * progress) * 0.00015;
            points.Add(new GeoPoint(
                start.Latitude + progress * (end.Latitude - start.Latitude) + curve,
                start.Longitude + progress * (end.Longitude - start.Longitude) + curve / 2));
        }
    }
}
