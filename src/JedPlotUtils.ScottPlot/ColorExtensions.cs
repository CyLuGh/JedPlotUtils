using ScottPlot;

namespace JedPlotUtils.ScottPlot;

public static class ColorExtensions
{
    extension(JedPlotUtils.Palette.Color color)
    {
        public Color Convert() => new(color.R, color.G, color.B, color.A);
    }
}
