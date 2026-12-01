using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;
using IMap = Microsoft.Maui.Maps.IMap;
using MauiMap = Microsoft.Maui.Controls.Maps.Map;

namespace LocationTracker;

internal sealed class HeatMap : MauiMap, IMap
{
    private readonly IDispatcherTimer _renderTimer;
    private IReadOnlyList<GeoPoint> _points = [];
    private IList<IMapElement> _overlays = [];

    internal HeatMap() : base(ToMapSpan(GeoViewport.Default))
    {
        _renderTimer = Dispatcher.CreateTimer();
        _renderTimer.Interval = TimeSpan.FromMilliseconds(180);
        _renderTimer.IsRepeating = false;
        _renderTimer.Tick += (_, _) => Render();
    }

    IList<IMapElement> IMap.Elements => _overlays;

    internal void Show(IReadOnlyList<GeoPoint> points, bool fit)
    {
        _points = points;
        if (fit)
        {
            MoveToRegion(ToMapSpan(GeoViewport.Fit(points)));
        }

        QueueRender();
    }

    protected override void OnPropertyChanged(string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(VisibleRegion))
        {
            QueueRender();
        }
    }

    private void QueueRender()
    {
        _renderTimer.Stop();
        _renderTimer.Start();
    }

    private void Render()
    {
        var region = VisibleRegion;
        var viewport = region is null
            ? GeoViewport.Fit(_points)
            : GeoViewport.FromBounds(region.Center.Latitude - region.LatitudeDegrees / 2,
                region.Center.Longitude - region.LongitudeDegrees / 2,
                region.Center.Latitude + region.LatitudeDegrees / 2,
                region.Center.Longitude + region.LongitudeDegrees / 2);

        var grid = DensityGrid.Build(_points, viewport);
        var elements = new List<IMapElement>(grid.Strips.Count);
        foreach (var strip in grid.Strips)
        {
            var west = GeoPoint.Wrap(strip.Left / (double)grid.Resolution);
            var east = west + (strip.Right - strip.Left) / (double)grid.Resolution;
            var north = GeoPoint.ToLatitude(strip.Row / (double)grid.Resolution);
            var south = GeoPoint.ToLatitude((strip.Row + 1) / (double)grid.Resolution);
            var polygon = new Polygon
            {
                FillColor = DensityGrid.Colors[strip.Band],
                StrokeColor = Colors.Transparent,
                StrokeWidth = 0
            };
            polygon.Add(new Location(north, GeoPoint.ToLongitude(west)));
            polygon.Add(new Location(north, GeoPoint.ToLongitude(east)));
            polygon.Add(new Location(south, GeoPoint.ToLongitude(east)));
            polygon.Add(new Location(south, GeoPoint.ToLongitude(west)));
            elements.Add(polygon);
        }

        // Publish one collection update so the platform does not redraw after every added cell.
        _overlays = elements;
        Handler?.UpdateValue(nameof(IMap.Elements));
    }

    private static MapSpan ToMapSpan(GeoViewport viewport)
    {
        var north = GeoPoint.ToLatitude(viewport.Top);
        var south = GeoPoint.ToLatitude(viewport.Bottom);
        var longitude = GeoPoint.ToLongitude(GeoPoint.Wrap(viewport.CenterX));
        return new MapSpan(new Location((north + south) / 2, longitude), north - south, viewport.Width * 360);
    }
}
