namespace LocationTracker;

internal sealed class OfflineHeatLayer : IDrawable
{
    internal IReadOnlyList<GeoPoint> Points { get; set; } = [];
    internal bool ShowStreetMap { get; set; }
    internal bool FillStreetMap { get; set; }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (dirtyRect.Width <= 0 || dirtyRect.Height <= 0)
        {
            return;
        }

        if (!ShowStreetMap)
        {
            DrawGrid(canvas, dirtyRect);
        }

        var bounds = ShowStreetMap ? GeoViewport.Sample : GeoViewport.Fit(Points);
        var viewport = bounds.ResizeToAspect(dirtyRect.Width / dirtyRect.Height, crop: FillStreetMap);
        var grid = DensityGrid.Build(Points, viewport);
        var cellWidth = (float)(dirtyRect.Width / (viewport.Width * grid.Resolution));
        var cellHeight = (float)(dirtyRect.Height / (viewport.Height * grid.Resolution));
        foreach (var strip in grid.Strips)
        {
            canvas.FillColor = DensityGrid.Colors[strip.Band];
            var x = (float)(strip.Left - viewport.Left * grid.Resolution) * cellWidth;
            var y = (float)(strip.Row - viewport.Top * grid.Resolution) * cellHeight;
            canvas.FillRectangle(x, y, (strip.Right - strip.Left) * cellWidth, cellHeight);
        }
    }

    private static void DrawGrid(ICanvas canvas, RectF rect)
    {
        canvas.FillColor = Color.FromArgb("#E6ECEE");
        canvas.FillRectangle(rect);
        canvas.StrokeColor = Color.FromArgb("#CBD9DE");
        canvas.StrokeSize = 1;
        for (var x = rect.Left; x < rect.Right; x += 28)
        {
            canvas.DrawLine(x, rect.Top, x, rect.Bottom);
        }

        for (var y = rect.Top; y < rect.Bottom; y += 28)
        {
            canvas.DrawLine(rect.Left, y, rect.Right, y);
        }
    }
}
