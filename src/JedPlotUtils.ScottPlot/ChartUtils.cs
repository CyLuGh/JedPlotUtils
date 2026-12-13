using JedPlotUtils.Models;
using ScottPlot;

namespace JedPlotUtils.ScottPlot;

internal readonly record struct DrawingInfo(
    float Thickness,
    Color Stroke,
    LinePattern LinePattern,
    Color? Fill,
    float GeometrySize,
    Color? GeometryStroke,
    Color? GeometryFill
)
{
    public void Deconstruct(
        out float thickness,
        out Color stroke,
        out LinePattern linePattern,
        out Color? fill,
        out float geometrySize,
        out Color? geometryStroke,
        out Color? geometryFill
    )
    {
        thickness = Thickness;
        stroke = Stroke;
        linePattern = LinePattern;
        fill = Fill;
        geometrySize = GeometrySize;
        geometryStroke = GeometryStroke;
        geometryFill = GeometryFill;
    }
}

internal static class ChartUtils
{
    internal static DrawingInfo GetInfos(
        TimeSeriesInfo tsi,
        LanguageExt.HashSet<Identifier> selection,
        JedPlotUtils.Palette.IPalette palette
    )
    {
        var thickness = GetThickness(tsi, selection);
        var stroke = GetStroke(tsi, selection, palette);
        var linePattern = GetLinePattern(tsi, selection);
        var fill = GetFill(tsi, selection, palette);
        var geometrySize = GetGeometrySize(tsi);
        var geometryStroke = GetGeometryStroke(tsi, selection, palette);
        var geometryFill = GetGeometryFill(tsi, selection, palette);
        return new DrawingInfo(
            thickness,
            stroke,
            linePattern,
            fill,
            geometrySize,
            geometryStroke,
            geometryFill
        );
    }

    private static float GetThickness(TimeSeriesInfo tsi, LanguageExt.HashSet<Identifier> selection)
    {
        return selection.IsEmpty ? 2
            : selection.Contains(tsi.Identifier) ? 3
            : 1;
    }

    private static Color GetStroke(
        TimeSeriesInfo tsi,
        LanguageExt.HashSet<Identifier> selection,
        JedPlotUtils.Palette.IPalette palette
    ) => palette.GetColor(tsi).Convert();

    private static LinePattern GetLinePattern(
        TimeSeriesInfo tsi,
        LanguageExt.HashSet<Identifier> selection
    ) =>
        selection.IsEmpty || selection.Contains(tsi.Identifier)
            ? LinePattern.Solid
            : LinePattern.Dotted;

    // {
    //     return selection.IsEmpty || selection.Contains(tsi.Identifier)
    //         ? new SolidColorPaint(palette.GetColor(tsi).Convert(), thickness)
    //         : new SolidColorPaint(palette.GetColor(tsi).Convert(), thickness)
    //         {
    //             PathEffect = new DashEffect([3, 2]),
    //         };
    // }

    private static Color GetGeometryStroke(
        TimeSeriesInfo tsi,
        LanguageExt.HashSet<Identifier> selection,
        JedPlotUtils.Palette.IPalette palette
    ) => palette.GetColor(tsi).Convert();

    // {
    //     return selection.IsEmpty || selection.Contains(tsi.Identifier)
    //         ? new SolidColorPaint(palette.GetColor(tsi).Convert(), thickness)
    //         : new SolidColorPaint(SKColors.Transparent, thickness);
    // }

    private static Color GetGeometryFill(
        TimeSeriesInfo tsi,
        LanguageExt.HashSet<Identifier> selection,
        JedPlotUtils.Palette.IPalette palette
    ) => palette.GetColor(tsi).Convert();

    private static Color? GetFill(
        TimeSeriesInfo tsi,
        LanguageExt.HashSet<Identifier> selection,
        JedPlotUtils.Palette.IPalette palette
    )
    {
        return tsi.ChartType switch
        {
            SeriesChartType.Area => (
                palette.GetColor(tsi) with
                {
                    A =
                        selection.IsEmpty || selection.Contains(tsi.Identifier)
                            ? (byte)60
                            : (byte)20,
                }
            ).Convert(),
            SeriesChartType.Column => (
                palette.GetColor(tsi) with
                {
                    A =
                        selection.IsEmpty || selection.Contains(tsi.Identifier)
                            ? (byte)60
                            : (byte)20,
                }
            ).Convert(),
            SeriesChartType.Range => (
                palette.GetColor(tsi) with
                {
                    A =
                        selection.IsEmpty || selection.Contains(tsi.Identifier)
                            ? (byte)40
                            : (byte)20,
                }
            ).Convert(),
            SeriesChartType.Scatter => GetGeometryFill(tsi, selection, palette),
            _ => null,
        };
    }

    private static float GetGeometrySize(TimeSeriesInfo tsi) =>
        2f
        * tsi.Level switch
        {
            Level.Primary => tsi.ChartType == SeriesChartType.Area ? 1f : 4f,
            Level.Secondary => 2f,
            Level.Tertiary => 10f,
            Level.Quaternary => 0f,
            _ => 12f,
        };
}
