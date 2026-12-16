global using RxCommand = ReactiveUI.ReactiveCommand<
    ReactiveUI.Primitives.RxVoid,
    ReactiveUI.Primitives.RxVoid
>;
global using RxInteraction = ReactiveUI.Binding.Interaction<
    ReactiveUI.Primitives.RxVoid,
    ReactiveUI.Primitives.RxVoid
>;
using JedPlotUtils.Models;
using JedPlotUtils.Palette;
using LanguageExt;
using ReactiveUI;
using ReactiveUI.Primitives;

namespace JedPlotUtils.ScottPlot.ViewModels;

public partial class TimeSeriesViewerViewModel
    : JedPlotUtils.ViewModels.TimeSeriesViewerViewModelBase
{
    public TimeSeriesViewerViewModel()
    {
        RefreshChartInteraction.RegisterHandler(ctx => ctx.SetOutput(RxVoid.Default));
        RefreshChartCommand = ReactiveCommand.CreateFromTask(() =>
            RefreshChartInteraction.Handle(RxVoid.Default)
        );
        DrawChartCommand = CreateCommandDrawChart();
        AdaptLegendCommand = CreateCommandAdaptLegend();

        this.WhenActivated(disposables =>
        {
            this.WhenAnyValue(x => x.SeriesCache)
                .CombineLatest(
                    this.WhenAnyValue(x => x.Palette).Where(x => x is not null),
                    this.WhenAnyValue(x => x.Selection),
                    this.WhenAnyValue(x => x.IsInitialized).Where(x => x),
                    (a, b, c, _) => (a, b, c)
                )
                .Throttle(TimeSpan.FromMilliseconds(50))
                .InvokeCommand(DrawChartCommand)
                .DisposeWith(disposables);

            this.WhenAnyValue(x => x.DateFormatter)
                .Map(_ => RxVoid.Default)
                .InvokeCommand(RefreshChartCommand)
                .DisposeWith(disposables);
        });
    }

    [ObservableAsProperty]
    public partial Seq<(Identifier, ChartSeries)> Series { get; }

    public ReactiveCommand<
        (HashMap<Identifier, TimeSeriesInfo>, IPalette, LanguageExt.HashSet<Identifier>),
        Seq<(Identifier, ChartSeries)>
    > DrawChartCommand { get; }

    public Interaction<
        (HashMap<Identifier, TimeSeriesInfo>, IPalette, LanguageExt.HashSet<Identifier>),
        Seq<(Identifier, ChartSeries)>
    > DrawChartInteraction { get; } = new(RxSchedulers.MainThreadScheduler);

    private ReactiveCommand<
        (HashMap<Identifier, TimeSeriesInfo>, IPalette, LanguageExt.HashSet<Identifier>),
        Seq<(Identifier, ChartSeries)>
    > CreateCommandDrawChart()
    {
        DrawChartInteraction.RegisterHandler(ctx =>
        {
#if DEBUG
            Console.WriteLine("DrawChartInteraction >>DEFAULT<<");
#endif
            ctx.SetOutput(Seq<(Identifier, ChartSeries)>.Empty);
        });

        var cmd = ReactiveCommand.CreateFromTask(
            ((HashMap<Identifier, TimeSeriesInfo>, IPalette, LanguageExt.HashSet<Identifier>) t) =>
                DrawChartInteraction.Handle(t)
        );

        _seriesHelper = cmd.ToProperty(this, x => x.Series);

        return cmd;
    }

    public RxCommand RefreshChartCommand { get; }
    public RxInteraction RefreshChartInteraction { get; } = new(RxSchedulers.MainThreadScheduler);

    public ReactiveCommand<LegendDisplay, RxVoid> AdaptLegendCommand { get; }
    public Interaction<LegendDisplay, RxVoid> AdaptLegendInteraction { get; } =
        new(RxSchedulers.MainThreadScheduler);

    private ReactiveCommand<LegendDisplay, RxVoid> CreateCommandAdaptLegend()
    {
        AdaptLegendInteraction.RegisterHandler(ctx => ctx.SetOutput(RxVoid.Default));

        var cmd = ReactiveCommand.CreateFromTask(
            (LegendDisplay ld) => AdaptLegendInteraction.Handle(ld)
        );

        this.WhenAnyValue(x => x.Legend).InvokeCommand(cmd);

        cmd.InvokeCommand(RefreshChartCommand);

        return cmd;
    }
}
