namespace LocationTracker;

internal readonly record struct HeatStrip(int Row, int Left, int Right, int Band);

internal sealed record DensityGrid(int Resolution, IReadOnlyList<HeatStrip> Strips)
{
    // Scores are fixed across datasets. Multiple nearby fixes add to the same field.
    private static readonly double[] BandMinimums = [0.055, 0.15, 0.28, 0.48, 0.73, 1.0, 1.45, 2.05, 2.9, 4.1, 5.8, 8.2];
    internal static readonly Color[] Colors =
    [
        Color.FromArgb("#1D518AFF"), Color.FromArgb("#35518AFF"), Color.FromArgb("#52547DFF"),
        Color.FromArgb("#715567F1"), Color.FromArgb("#8D674DE5"), Color.FromArgb("#A77B3FD3"),
        Color.FromArgb("#B79837C5"), Color.FromArgb("#C6B436AA"), Color.FromArgb("#D8D9438E"),
        Color.FromArgb("#E8EE5E68"), Color.FromArgb("#F4F98D46"), Color.FromArgb("#FDFAD567")
    ];

    internal static DensityGrid Build(IReadOnlyList<GeoPoint> points, GeoViewport viewport)
    {
        var exponent = (int)Math.Clamp(Math.Ceiling(Math.Log2(84 / viewport.Width)), 7, 24);
        var resolution = 1 << exponent;
        const int kernelRadius = 6;
        var left = (int)Math.Floor(viewport.Left * resolution) - 1;
        var right = (int)Math.Ceiling(viewport.Right * resolution) + 1;
        var top = Math.Max(0, (int)Math.Floor(viewport.Top * resolution) - 1);
        var bottom = Math.Min(resolution, (int)Math.Ceiling(viewport.Bottom * resolution) + 1);
        var cells = new Dictionary<(int Row, int Column), double>();

        foreach (var point in points)
        {
            var centerX = viewport.UnwrapX(point.X) * resolution;
            var centerY = point.Y * resolution;
            var firstX = Math.Max(left, (int)Math.Floor(centerX - kernelRadius));
            var lastX = Math.Min(right, (int)Math.Ceiling(centerX + kernelRadius));
            var firstY = Math.Max(top, (int)Math.Floor(centerY - kernelRadius));
            var lastY = Math.Min(bottom, (int)Math.Ceiling(centerY + kernelRadius));

            for (var row = firstY; row < lastY; row++)
            {
                var y = row + 0.5 - centerY;
                for (var column = firstX; column < lastX; column++)
                {
                    var x = column + 0.5 - centerX;
                    var weight = 1 - (x * x + y * y) / (kernelRadius * kernelRadius);
                    if (weight > 0)
                    {
                        // Close fixes add more color. The weight falls to zero at the edge.
                        var key = (row, column);
                        cells[key] = cells.GetValueOrDefault(key) + weight * weight;
                    }
                }
            }
        }

        var strips = new List<HeatStrip>();
        foreach (var (cell, score) in cells.OrderBy(pair => pair.Key.Row).ThenBy(pair => pair.Key.Column))
        {
            var band = BandMinimums.Length - 1;
            while (band >= 0 && score < BandMinimums[band])
            {
                band--;
            }

            if (band < 0)
            {
                continue;
            }

            // Join neighboring cells of the same color. Keep the map seam split at ±180°.
            if (strips.Count > 0)
            {
                var previous = strips[^1];
                if (previous.Row == cell.Row && previous.Right == cell.Column &&
                    previous.Band == band && cell.Column % resolution != 0)
                {
                    strips[^1] = previous with { Right = cell.Column + 1 };
                    continue;
                }
            }

            strips.Add(new HeatStrip(cell.Row, cell.Column, cell.Column + 1, band));
        }

        return new DensityGrid(resolution, strips);
    }
}
