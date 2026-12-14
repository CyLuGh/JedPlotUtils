using JedPlotUtils.Models;
using JedPlotUtils.Palette;
using JedPlotUtils.ViewModels;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;
using ReactiveUI.SourceGenerators;
using RxCommand = ReactiveUI.ReactiveCommand<
    ReactiveUI.Primitives.RxVoid,
    ReactiveUI.Primitives.RxVoid
>;
using RxInteraction = ReactiveUI.Binding.Interaction<
    ReactiveUI.Primitives.RxVoid,
    ReactiveUI.Primitives.RxVoid
>;

namespace LC_AvaloniaApplication;

public partial class DemoViewModel : BaseViewModel
{
    [Reactive]
    public partial IPalette? Palette { get; set; }

    [Reactive]
    public partial SelectionMode SelectionMode { get; set; }

    [Reactive]
    public partial DisplayMode DisplayMode { get; set; }

    [Reactive]
    public partial string Renderer { get; set; } = Renderers[0];

    public JedPlotUtils.LiveCharts.ViewModels.TimeSeriesViewerViewModel LiveChartsTimeSeriesViewModel { get; }
    public JedPlotUtils.ScottPlot.ViewModels.TimeSeriesViewerViewModel ScottPlotTimeSeriesViewModel { get; }
    private readonly Random _random;

    public RxCommand AddSeries { get; }
    public RxCommand AddSeriesWithAuxiliaryData { get; }
    public RxCommand ClearSeries { get; }

    public RxCommand AddChartWindow { get; }
    public RxInteraction AddChartWindowInteraction { get; } = new(RxSchedulers.MainThreadScheduler);

    public static string[] Renderers { get; } = ["LiveCharts", "ScottPlot"];

    public DemoViewModel()
    {
        LiveChartsTimeSeriesViewModel = new();
        ScottPlotTimeSeriesViewModel = new();
        _random = new Random(0);

        AddSeries = ReactiveCommand.Create(() =>
        {
            var tsi = GenerateTimeSeriesInfo("A", new DateOnly(2000, 1, 1), 24, d =>
                d.AddMonths(LiveChartsTimeSeriesViewModel.SeriesCache.Count % 2 == 0 ? 1 : 3)
            ) with
            {
                ChartType = SeriesChartType.Column,
            };

            LiveChartsTimeSeriesViewModel.Add(tsi);
            ScottPlotTimeSeriesViewModel.Add(tsi);
        });

        AddSeriesWithAuxiliaryData = ReactiveCommand.Create(() =>
        {
            var tsi = GenerateTimeSeriesInfoWithAuxiliaryData(
                "A",
                new DateOnly(2000, 1, 1),
                24,
                d => d.AddMonths(1)
            );

            LiveChartsTimeSeriesViewModel.Add(tsi);
            ScottPlotTimeSeriesViewModel.Add(tsi);
        });

        ClearSeries = ReactiveCommand.Create(() =>
        {
            Signal
                .Return(RxVoid.Default)
                .InvokeCommand(LiveChartsTimeSeriesViewModel, x => x.ClearSeriesCommand);
        });

        AddChartWindowInteraction.RegisterHandler(ctx => ctx.SetOutput(RxVoid.Default));
        AddChartWindow = ReactiveCommand.CreateFromTask(() =>
            AddChartWindowInteraction.Handle(RxVoid.Default)
        );
    }

    private TimeSeriesInfo GenerateTimeSeriesInfo(
        string label,
        DateOnly start,
        int count,
        Func<DateOnly, DateOnly> increment
    )
    {
        var current = start;
        var dates = new List<DateOnly>();
        var values = new List<double>();

        while (dates.Count < count)
        {
            dates.Add(current);
            values.Add(_random.NextDouble() * 1_000_000);
            current = increment(current);
        }

        return new(label, [.. dates], [.. values]);
    }

    private TimeSeriesInfo GenerateTimeSeriesInfoWithAuxiliaryData(
        string label,
        DateOnly start,
        int count,
        Func<DateOnly, DateOnly> increment
    )
    {
        var current = start;
        var dates = new List<DateOnly>();
        var values = new List<double>();
        var auxiliaries = new List<double>();

        while (dates.Count < count)
        {
            dates.Add(current);
            var a = _random.NextDouble() * 1_000_000;
            var b = _random.NextDouble() * 1_000_000;
            values.Add(Math.Max(a, b));
            auxiliaries.Add(Math.Min(a, b));
            current = increment(current);
        }

        return new(label, [.. dates], [.. values], [.. auxiliaries]);
    }
}
