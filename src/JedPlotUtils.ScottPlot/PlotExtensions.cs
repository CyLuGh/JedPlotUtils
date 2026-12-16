using JedPlotUtils.Models;
using LanguageExt;
using ScottPlot;
using ScottPlot.Plottables;

namespace JedPlotUtils.ScottPlot;

public union ChartSeries(Scatter, FillY, BarPlot);

public static class PlotExtensions
{
    private static Coordinates[] ToCoordinates(this TimeSeriesInfo tsi) => tsi.Data.ToCoordinates();

    private static Coordinates[] ToCoordinates(this HashMap<DateOnly, double> data) =>
        [.. data.Map(x => new Coordinates(x.Key.ToOADate(), x.Value)).OrderBy(x => x.X)];

    private static (double x, double low, double high)[] ToRanged(this TimeSeriesInfo tsi) =>
        [
            .. tsi
                .Data.Map(t =>
                    tsi.AuxiliaryData.Find(t.Key)
                        .Bind<(double, double, double)>(a => (t.Key.ToOADate(), a, t.Value))
                )
                .Somes()
                .OrderBy(t => t.Item1),
        ];

    public static Seq<(Identifier, ChartSeries)> DrawSeries(
        this Plot plot,
        HashMap<Identifier, TimeSeriesInfo> series,
        JedPlotUtils.Palette.IPalette palette,
        LanguageExt.HashSet<Identifier> selection
    )
    {
        plot.Clear();
        plot.HideLegend();

        var lines = plot.DrawLineSeries(
            series.Values.Where(x => x.ChartType == SeriesChartType.Line).ToSeq(),
            palette,
            selection
        );

        var stepLines = plot.DrawLineSeries(
            series.Values.Where(x => x.ChartType == SeriesChartType.StepLine).ToSeq(),
            palette,
            selection,
            stepLine: true
        );

        var areas = plot.DrawLineSeries(
            series.Values.Where(x => x.ChartType == SeriesChartType.Area).ToSeq(),
            palette,
            selection,
            fillY: true
        );

        var points = plot.DrawPointSeries(
            series.Values.Where(x => x.ChartType == SeriesChartType.Scatter).ToSeq(),
            palette,
            selection
        );

        var ranges = plot.DrawRangeSeries(
            series.Values.Where(x => x.ChartType == SeriesChartType.Range).ToSeq(),
            palette,
            selection
        );

        var columns = plot.DrawBarSeries(
            series.Values.Where(x => x.ChartType == SeriesChartType.Column).ToSeq(),
            palette,
            selection
        );

        var chartSeries = lines
            .Concat(stepLines)
            .Concat(areas)
            .Concat(points)
            .Concat(ranges)
            .Concat(columns)
            .Strict();
        plot.Axes.AutoScale();

        return chartSeries;
    }

    private static Seq<(Identifier, ChartSeries)> DrawLineSeries(
        this Plot plot,
        Seq<TimeSeriesInfo> series,
        JedPlotUtils.Palette.IPalette palette,
        LanguageExt.HashSet<Identifier> selection,
        bool stepLine = false,
        bool fillY = false
    )
    {
        var chartSeries = series
            .Map(tsi =>
            {
                var di = ChartUtils.GetInfos(tsi, selection, palette);
                var cs = plot.Add.ScatterLine(tsi.Data.ToCoordinates());
                cs.ApplyStyle(di);

                if (stepLine)
                    cs.ConnectStyle = ConnectStyle.StepHorizontal;

                if (fillY)
                {
                    cs.FillY = true;
                    cs.FillYColor = di.Fill ?? Colors.Transparent;
                }

                cs.LegendText = tsi.Label;
                return (tsi.Identifier, new ChartSeries(cs));
            })
            .Strict();
        return chartSeries;
    }

    private static Seq<(Identifier, ChartSeries)> DrawPointSeries(
        this Plot plot,
        Seq<TimeSeriesInfo> series,
        JedPlotUtils.Palette.IPalette palette,
        LanguageExt.HashSet<Identifier> selection
    )
    {
        var chartSeries = series
            .Map(tsi =>
            {
                var di = ChartUtils.GetInfos(tsi, selection, palette);
                var cs = plot.Add.ScatterPoints(tsi.Data.ToCoordinates());
                cs.Color = di.Stroke;
                cs.MarkerShape = MarkerShape.FilledCircle;
                cs.MarkerStyle.Size = di.GeometrySize;
                cs.LegendText = tsi.Label;

                return (tsi.Identifier, new ChartSeries(cs));
            })
            .Strict();
        return chartSeries;
    }

    private static Seq<(Identifier, ChartSeries)> DrawRangeSeries(
        this Plot plot,
        Seq<TimeSeriesInfo> series,
        JedPlotUtils.Palette.IPalette palette,
        LanguageExt.HashSet<Identifier> selection
    )
    {
        var chartSeries = series
            .Map(tsi =>
            {
                var di = ChartUtils.GetInfos(tsi, selection, palette);

                var top = plot.Add.Scatter(tsi.Data.ToCoordinates());
                top.ApplyStyle(di);
                var bottom = plot.Add.Scatter(tsi.AuxiliaryData.ToCoordinates());
                bottom.ApplyStyle(di);

                var cs = plot.Add.FillY(bottom, top);
                cs.FillColor = di.Fill ?? Colors.Transparent;
                cs.LineWidth = 0;
                cs.LegendText = tsi.Label;

                return (tsi.Identifier, new ChartSeries(cs));
            })
            .Strict();
        return chartSeries;
    }

    private static Seq<(Identifier, ChartSeries)> DrawBarSeries(
        this Plot plot,
        Seq<TimeSeriesInfo> series,
        JedPlotUtils.Palette.IPalette palette,
        LanguageExt.HashSet<Identifier> selection
    )
    {
        if (series.IsEmpty)
            return Seq<(Identifier, ChartSeries)>.Empty;

        var dates = series.GetDatesSeq();
        var freq = dates.DetectFrequency();
        var daysPerPeriod = freq.GetDays();
        var gapRatio = 0.1;
        var slotWidth = Math.Max(daysPerPeriod / series.Length, 1);
        var barWidth = slotWidth * (1 - gapRatio);

        var chartSeries = series
            .OrderBy(tsi => tsi.Index)
            .Map(
                (idx, tsi) =>
                {
                    var offset = -daysPerPeriod / 2d + (idx + 0.5) * slotWidth;

                    var di = ChartUtils.GetInfos(tsi, selection, palette);
                    var bars = dates.Map(date => new Bar()
                    {
                        Position = date.ToOADate() + offset,
                        Value = tsi.Data.Find(date, v => v, () => double.NaN),
                        Size = barWidth,
                        LineColor = di.Stroke,
                        LineWidth = di.Thickness,
                        FillColor = di.Fill ?? Colors.Transparent,
                    });

                    var barPlot = plot.Add.Bars(bars.ToArray());
                    barPlot.LegendText = tsi.Label;

                    return (tsi.Identifier, new ChartSeries(barPlot));
                }
            )
            .ToSeq()
            .Strict();

        return chartSeries;
    }

    private static void ApplyStyle(this Scatter cs, DrawingInfo di)
    {
        cs.Color = di.Stroke;
        cs.LineWidth = di.Thickness;
        cs.LinePattern = di.LinePattern;
        cs.MarkerShape = MarkerShape.FilledCircle;
        cs.MarkerStyle.Size = di.GeometrySize;
    }

    public static Option<Identifier> FindNearestSeries(
        this Plot plot,
        Coordinates mouseLocation,
        Seq<(Identifier, ChartSeries)> series
    )
    {
        /* Get the nearest point of each scatter */
        var nearestPoints = series
            .Map(t =>
                plot.GetNearest(mouseLocation, t.Item2)
                    .Bind<(Identifier, DataPoint)>(dp => (t.Item1, dp))
            )
            .Somes();

        Option<Identifier> result = Option<Identifier>.None;
        /* Determine which scatter nearest point is nearest to the mouse */
        double smallestDistance = double.MaxValue;
        for (int i = 0; i < nearestPoints.Count; i++)
        {
            if (!nearestPoints[i].Item2.IsReal)
                continue;

            /* Compute distance of the point to the mouse */
            double distance = nearestPoints[i].Item2.Coordinates.Distance(mouseLocation);
            if (!(distance < smallestDistance))
                continue;

            result = nearestPoints[i].Item1;
            smallestDistance = distance;
        }

        return result;
    }

    public static Option<DataPoint> GetNearest(
        this Plot plot,
        Coordinates mouseLocation,
        ChartSeries cs
    )
    {
        switch (cs)
        {
            case Scatter s:
                DataPoint dp = s.Data.GetNearest(mouseLocation, plot.LastRender);
                return dp;

            case BarPlot bp:
                var index = bp.Bars.FindIndex(b => b.Rect.Contains(mouseLocation));
                return index >= 0
                    ? new DataPoint(bp.Bars[index].Position, bp.Bars[index].Value, index)
                    : Option<DataPoint>.None;

            default:
                return Option<DataPoint>.None;
        }
    }

    public static Option<DateOnly> GetNearestX(
        this Plot plot,
        Coordinates mouseLocation,
        ChartSeries cs
    )
    {
        switch (cs)
        {
            case Scatter s:
                DataPoint dp = s.Data.GetNearestX(mouseLocation, plot.LastRender);
                return !double.IsNaN(dp.Y) ? dp.X.ToDateOnly() : Option<DateOnly>.None;

            case BarPlot bp:
                return bp.Bars.Find(b => b.Rect.Contains(mouseLocation))?.Position.ToDateOnly()
                    ?? Option<DateOnly>.None;

            default:
                return Option<DateOnly>.None;
        }
    }

    public static (double X, double Y) FindPlotCenter(this Plot plot) =>
        (
            plot.Axes.Bottom.Min + ((plot.Axes.Bottom.Max - plot.Axes.Bottom.Min) / 2),
            plot.Axes.Left.Min + ((plot.Axes.Left.Max - plot.Axes.Left.Min) / 2)
        );

    public static void AlignHighlightText(
        this Text highlightText,
        Coordinates mouseLocation,
        double midX,
        double midY,
        float offset
    )
    {
        if (mouseLocation.Y <= midY)
        {
            highlightText.LabelAlignment = Alignment.LowerLeft;
            highlightText.OffsetY = -offset;

            if (mouseLocation.X <= midX)
            {
                highlightText.OffsetX = offset;
            }
            else
            {
                highlightText.OffsetX = -offset;
                highlightText.LabelAlignment = Alignment.LowerRight;
            }
        }
        else
        {
            highlightText.LabelAlignment = Alignment.UpperLeft;
            highlightText.OffsetX = offset;
            highlightText.OffsetY = offset;

            if (mouseLocation.X <= midX)
            {
                highlightText.OffsetX = offset;
            }
            else
            {
                highlightText.OffsetX = -offset;
                highlightText.LabelAlignment = Alignment.UpperRight;
            }
        }
    }
}
