using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using JDPlus.WS.Models;
using JedPlotUtils.Avalonia.Components;
using JedPlotUtils.Models;
using JedPlotUtils.Palette;
using JedPlotUtils.ScottPlot.ViewModels;
using LanguageExt;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Extensions;
using ReactiveUI.Primitives.ObservableEvents;
using ScottPlot;
using ScottPlot.Panels;
using ScottPlot.Plottables;
using AV = Avalonia;
using Color = JedPlotUtils.Palette.Color;
using Colors = JedPlotUtils.Palette.Colors;
using SelectionMode = JedPlotUtils.Models.SelectionMode;
using Signal = ReactiveUI.Primitives.Signals.Signal;

namespace JedPlotUtils.ScottPlot.Avalonia.Components;

public partial class TimeSeriesViewer : ATimeSeriesViewer<TimeSeriesViewerViewModel>
{
    private Marker? _highlightMarker;
    private Text? _highlightText;

    public static readonly AV.StyledProperty<double> RowHeaderWidthProperty =
        AV.AvaloniaProperty.Register<TimeSeriesViewer, double>(
            nameof(RowHeaderWidth),
            defaultValue: 100
        );

    public override double RowHeaderWidth
    {
        get => GetValue(RowHeaderWidthProperty);
        set => SetValue(RowHeaderWidthProperty, value);
    }

    public static readonly AV.StyledProperty<bool> ShowStatusBarProperty =
        AV.AvaloniaProperty.Register<TimeSeriesViewer, bool>(
            nameof(ShowStatusBar),
            defaultValue: true
        );

    public override bool ShowStatusBar
    {
        get => GetValue(ShowStatusBarProperty);
        set => SetValue(ShowStatusBarProperty, value);
    }

    public static readonly AV.StyledProperty<bool> EnableDemetraProperty =
        AV.AvaloniaProperty.Register<TimeSeriesViewer, bool>(
            nameof(EnableDemetra),
            defaultValue: true
        );

    public override bool EnableDemetra
    {
        get => GetValue(EnableDemetraProperty);
        set => SetValue(EnableDemetraProperty, value);
    }

    public static readonly AV.StyledProperty<bool> RestrictedProperty =
        AV.AvaloniaProperty.Register<TimeSeriesViewer, bool>(
            nameof(Restricted),
            defaultValue: false
        );

    public override bool Restricted
    {
        get => GetValue(RestrictedProperty);
        set => SetValue(RestrictedProperty, value);
    }

    public static readonly AV.StyledProperty<DisplayMode> DisplayModeProperty =
        AV.AvaloniaProperty.Register<TimeSeriesViewer, DisplayMode>(
            nameof(DisplayMode),
            defaultValue: DisplayMode.BothHorizontal
        );

    public override DisplayMode DisplayMode
    {
        get => GetValue(DisplayModeProperty);
        set => SetValue(DisplayModeProperty, value);
    }

    public static readonly AV.StyledProperty<bool> HasThousandsSeparatorProperty =
        AV.AvaloniaProperty.Register<TimeSeriesViewer, bool>(
            nameof(HasThousandsSeparator),
            defaultValue: true
        );

    public override bool HasThousandsSeparator
    {
        get => GetValue(HasThousandsSeparatorProperty);
        set => SetValue(HasThousandsSeparatorProperty, value);
    }

    public static readonly AV.StyledProperty<byte> DecimalsProperty = AV.AvaloniaProperty.Register<
        TimeSeriesViewer,
        byte
    >(nameof(Decimals), defaultValue: 0);

    public override byte Decimals
    {
        get => GetValue(DecimalsProperty);
        set => SetValue(DecimalsProperty, value);
    }

    public static readonly AV.StyledProperty<LegendDisplay> LegendDisplayProperty =
        AV.AvaloniaProperty.Register<TimeSeriesViewer, LegendDisplay>(
            nameof(LegendDisplay),
            defaultValue: LegendDisplay.Hidden
        );

    public override LegendDisplay LegendDisplay
    {
        get => GetValue(LegendDisplayProperty);
        set => SetValue(LegendDisplayProperty, value);
    }

    public static readonly AV.StyledProperty<string> DateFormatProperty =
        AV.AvaloniaProperty.Register<TimeSeriesViewer, string>(
            nameof(DateFormat),
            defaultValue: "yyyy-MM"
        );

    public override string DateFormat
    {
        get => GetValue(DateFormatProperty);
        set => SetValue(DateFormatProperty, value);
    }

    public static readonly AV.StyledProperty<string?> PaletteProperty =
        AV.AvaloniaProperty.Register<TimeSeriesViewer, string?>(
            nameof(Palette),
            defaultValue: "Tango"
        );

    public override string? Palette
    {
        get => GetValue(PaletteProperty);
        set => SetValue(PaletteProperty, value);
    }

    protected override ContentControl GetDialog() => DialogContent;

    protected override ContentControl GetInfo() => InfoContent;

    protected override Border GetBorder() => DialogBorder;

    public TimeSeriesViewer()
    {
        InitializeComponent();

        // Chart.UserInputProcessor.IsEnabled = false;
        Chart.UserInputProcessor.UserActionResponses.Clear();
        Chart.Plot.Axes.DateTimeTicksBottom();

        this.WhenActivated(disposables =>
        {
            this.WhenAnyValue(x => x.ViewModel)
                .Where(vm => vm is not null)
                .Select(vm => vm!)
                .Do(vm => PopulateFromViewModel(this, vm, disposables))
                .Subscribe()
                .DisposeWith(disposables);
        });
    }

    private Option<PointerPressedEventArgs> _dragPointerPressedEventArgs;
    private bool _dragStarted;
    private LegendPanel? _legendPanel;

    private void PopulateFromViewModel(
        TimeSeriesViewer view,
        TimeSeriesViewerViewModel viewModel,
        MultipleDisposable disposables
    )
    {
        view.HierarchyGrid.ViewModel = viewModel.HierarchyGridViewModel;

        ApplyStyledProperties(view, viewModel);
        RegisterInteractions(viewModel, disposables);

        viewModel
            .AdaptLegendInteraction.RegisterHandler(ctx =>
            {
                var ld = ctx.Input;
                if (_legendPanel is not null)
                    view.Chart.Plot.Axes.Remove(_legendPanel);

                switch (ld)
                {
                    case LegendDisplay.Bottom:
                        _legendPanel = view.Chart.Plot.ShowLegend(Edge.Bottom);
                        break;

                    case LegendDisplay.Right:
                        _legendPanel = view.Chart.Plot.ShowLegend(Edge.Right);
                        break;

                    case LegendDisplay.Left:
                        _legendPanel = view.Chart.Plot.ShowLegend(Edge.Left);
                        break;

                    case LegendDisplay.Top:
                        _legendPanel = view.Chart.Plot.ShowLegend(Edge.Top);
                        break;
                }

                ctx.SetOutput(RxVoid.Default);
            })
            .DisposeWith(disposables);
        viewModel
            .RefreshChartInteraction.RegisterHandler(ctx =>
            {
                view.Chart.Refresh();
                ctx.SetOutput(RxVoid.Default);
            })
            .DisposeWith(disposables);

        Signal
            .FromEvent<EventHandler<RenderPack>, RenderPack>(
                handler => (_, pack) => handler(pack),
                h => view.Chart.Plot.RenderManager.RenderStarting += h,
                h => view.Chart.Plot.RenderManager.RenderStarting -= h
            )
            .SubscribePrimitives(evt =>
            {
                Tick[] ticks = view.Chart.Plot.Axes.Bottom.TickGenerator.Ticks;
                for (int i = 0; i < ticks.Length; i++)
                {
                    DateOnly period = ticks[i].Position.ToDateOnly();
                    string label = viewModel.DateFormatter.Match(
                        f => f,
                        () => d => d.ToString("yyyy-MM", CultureInfo.InvariantCulture)
                    )(period);
                    ticks[i] = new Tick(ticks[i].Position, label);
                }
            })
            .DisposeWith(disposables);

        viewModel
            .DrawChartInteraction.RegisterHandler(ctx =>
            {
                var (series, palette, selection) = ctx.Input;
#if DEBUG
                Console.WriteLine(
                    "DrawChartInteraction >>TimeSeriesViewer<< with {0} - {1} - {2}",
                    series,
                    palette,
                    selection
                );
#endif
                var chartSeries = view.Chart.Plot.DrawSeries(series, palette, selection);
                view._highlightText = null;
                view._highlightMarker = null;
                view.Chart.Refresh();
                ctx.SetOutput(chartSeries);
            })
            .DisposeWith(disposables);

        this.Events()
            .KeyDown.SubscribePrimitives(args =>
            {
                if (args.Key is not (Key.LeftAlt or Key.RightAlt))
                    return;

                viewModel.TempShowStatusBar = true;
                args.Handled = true;
            })
            .DisposeWith(disposables);

        this.Events()
            .KeyUp.SubscribePrimitives(args =>
            {
                viewModel.TempShowStatusBar = false;
            })
            .DisposeWith(disposables);

        /* Display Mode */
        viewModel
            .AdaptLayoutInteraction.RegisterHandler(ctx =>
            {
                var (mode, switchPositions) = ctx.Input;
#if DEBUG
                Console.WriteLine(
                    $"Calling >>AdaptDisplayModeInteraction SCOTTPLOT<< with {ctx.Input}"
                );
#endif
                SetHierarchyGridConstraints(
                    view.HierarchyGrid,
                    mode,
                    viewModel.HierarchyGridViewModel,
                    switchPositions
                );
                SetChartConstraints(view.Chart, mode, switchPositions);
                SetGridSplitterConstraints(view.Splitter, mode);
                SetGridDefinitions(view.GridMainDisplay, mode);
                viewModel.HasFirstRender = true;
                ctx.SetOutput(RxVoid.Default);
            })
            .DisposeWith(disposables);

        HandleDragDrop(view, viewModel, disposables);

        /* Mouse click */
        Signal
            .FromEventPattern<EventHandler<PointerPressedEventArgs>, PointerPressedEventArgs>(
                h => view.Chart.PointerPressed += h,
                h => view.Chart.PointerPressed -= h
            )
            .SubscribePrimitives(ep =>
            {
                var args = ep.EventArgs;

                if (args.Pointer.Type != PointerType.Mouse)
                    return;

                var properties = args.GetCurrentPoint(view).Properties;
                if (properties.IsRightButtonPressed)
                {
                    view.Chart.ContextMenu?.Open();

                    if (
                        viewModel.SeriesSelectionMode == SelectionMode.None
                        || !viewModel.SelectedSeries.IsEmpty
                    )
                    {
                        return;
                    }
                }

                if (viewModel.SeriesSelectionMode == SelectionMode.None)
                    return;

                var position = args.GetPosition(view.Chart);
                Pixel mousePixel = new(position.X, position.Y);
                Coordinates mouseLocation = view.Chart.Plot.GetCoordinates(mousePixel);

                var nearestSeries = view.Chart.Plot.FindNearestSeries(
                    mouseLocation,
                    viewModel.Series
                );

                nearestSeries.IfNone(() =>
                {
                    viewModel.Selection = LanguageExt.HashSet<Identifier>.Empty;
                });

                nearestSeries.IfSome(ns =>
                {
                    viewModel.Selection = viewModel.SeriesSelectionMode switch
                    {
                        SelectionMode.Single => viewModel.Selection.Clear().Add(ns),
                        SelectionMode.Multiple => viewModel.Selection.TryAdd(ns),
                        _ => viewModel.Selection,
                    };

                    if (!viewModel.Selection.IsEmpty)
                    {
                        _dragPointerPressedEventArgs = args;
                        _dragStarted = false;
                    }
                });
            })
            .DisposeWith(disposables);

        RegisterHoverEvents(view, viewModel, disposables);

        viewModel.IsInitialized = true;
    }

    private static void RegisterHoverEvents(
        TimeSeriesViewer view,
        TimeSeriesViewerViewModel viewModel,
        MultipleDisposable disposables
    )
    {
        /* Mouse over chart */
        Signal
            .FromEventPattern<EventHandler<PointerEventArgs>, PointerEventArgs>(
                h => view.Chart.PointerMoved += h,
                h => view.Chart.PointerMoved -= h
            )
            .Subscribe(pe =>
            {
                var args = pe.EventArgs;

                var position = args.GetPosition(view.Chart);
                Pixel mousePixel = new(position.X, position.Y);
                Coordinates mouseLocation = view.Chart.Plot.GetCoordinates(mousePixel);

                var id = view.Chart.Plot.FindNearestSeries(mouseLocation, viewModel.Series);

                var period = id.Bind(ns => viewModel.Series.Find(t => t.Item1.Equals(ns)))
                    .Bind(t => view.Chart.Plot.GetNearest(mouseLocation, t.Item2))
                    .Bind(dp => !double.IsNaN(dp.Y) ? dp.X.ToDateOnly() : Option<DateOnly>.None);

                viewModel.HoveredPoint =
                    from i in id
                    from p in period
                    select (
                        i,
                        p.FindClosestDate(viewModel.SeriesCache.Find(i).Bind(tsi => tsi.Frequency))
                    );
            })
            .DisposeWith(disposables);

        viewModel
            .HighlightChartPointInteraction.RegisterHandler(ctx =>
            {
                ctx.Input.IfSome(t =>
                {
                    var (identifier, period) = t;

                    var seriesInfo = viewModel.SeriesCache.Find(identifier);

                    view._highlightMarker ??= view.Chart.Plot.Add.Marker(0, 0);
                    view._highlightText ??= view.Chart.Plot.Add.Text("", 0, 0);

                    var palette = viewModel
                        .Configuration.Match(s => s, () => TimeSeriesViewerSettings.Default)
                        .Palette.ToPalette();
                    var background = seriesInfo.Match(palette.GetColor, () => Colors.White);
                    var foreground = Color.GetPreferredTextColor(background);

                    var x = period.ToOADate();
                    var y = seriesInfo
                        .Bind(tsi => tsi.Data.Find(period))
                        .Match(v => v, () => double.NaN);
                    var mid = view.Chart.Plot.FindPlotCenter();

                    view._highlightText.LabelText = string.Join(
                        Environment.NewLine,
                        $" {viewModel.DateFormatter.Match(f => f(period), () => period.ToShortDateString())} ",
                        $" {seriesInfo.Match(tsi => tsi.Label, () => "?")}: {y.ToString(viewModel.NumberFormat, CultureInfo.CurrentCulture)} "
                    );
                    view._highlightText.AlignHighlightText(new Coordinates(x, y), mid.X, mid.Y, 7f);
                    view._highlightText.IsVisible = true;
                    view._highlightText.LabelFontSize = 16f;
                    view._highlightText.LabelBold = true;
                    view._highlightText.Location = new(x, y);
                    view._highlightText.LabelBackgroundColor = background.Convert();
                    view._highlightText.LabelFontColor = foreground.Convert();

                    view._highlightMarker.Position = new(x, y);
                    view._highlightMarker.Size = 15f;
                    view._highlightMarker.Color = background.Convert();
                    view._highlightMarker.IsVisible = true;
                });

                ctx.Input.IfNone(() =>
                {
                    view._highlightMarker?.IsVisible = false;
                    view._highlightText?.IsVisible = false;
                });

                view.Chart.Refresh();
                ctx.SetOutput(RxVoid.Default);
            })
            .DisposeWith(disposables);
    }

    private void HandleDragDrop(
        TimeSeriesViewer view,
        TimeSeriesViewerViewModel viewModel,
        MultipleDisposable disposables
    )
    {
        Signal
            .FromEventPattern<EventHandler<PointerEventArgs>, PointerEventArgs>(
                handler => view.Chart.PointerReleased += handler,
                handler => view.Chart.PointerReleased -= handler
            )
            .Subscribe(_ =>
            {
                _dragStarted = false;
                _dragPointerPressedEventArgs = Option<PointerPressedEventArgs>.None;
            })
            .DisposeWith(disposables);

        Signal
            .FromEventPattern<EventHandler<PointerEventArgs>, PointerEventArgs>(
                handler => view.Chart.PointerMoved += handler,
                handler => view.Chart.PointerMoved -= handler
            )
            .SubscribeAsync(async t =>
            {
                var args = t.EventArgs;
                if (
                    args.Properties.IsLeftButtonPressed
                    && !viewModel.Selection.IsEmpty
                    && !_dragStarted
                )
                {
                    await _dragPointerPressedEventArgs.IfSomeAsync(async evt =>
                    {
                        var delta = args.GetPosition(view) - evt.GetPosition(view);
                        if (delta is { X: < 5, Y: < 5 })
                            return;

                        _dragStarted = true;

                        var dragData = new DataTransfer();

                        string filePath;
                        var series = !viewModel.SelectedSeries.IsEmpty
                            ? viewModel.SelectedSeries
                            : viewModel.SeriesCache.Values.ToSeq();

                        if ((args.KeyModifiers & KeyModifiers.Control) != 0)
                        {
                            var csv = series.ToCsv(
                                separator: "\t",
                                formatProvider: CultureInfo.CurrentCulture
                            );
                            dragData.Add(DataTransferItem.CreateText(csv));

                            filePath = Path.Combine(
                                Path.GetTempPath(),
                                $"{Guid.CreateVersion7():N}.xlsx"
                            );
                            await File.WriteAllBytesAsync(filePath, series.ToExcelBytes());
                        }
                        else
                        {
                            var csv = series.ToCsv();
                            dragData.Add(DataTransferItem.CreateText(csv));

                            filePath = Path.Combine(
                                Path.GetTempPath(),
                                $"{Guid.CreateVersion7():N}.csv"
                            );
                            await File.WriteAllTextAsync(filePath, csv);
                        }

                        var storageFile = await (
                            TopLevel
                                .GetTopLevel(view)
                                ?.StorageProvider.TryGetFileFromPathAsync(new Uri(filePath))!
                        ).ConfigureAwait(false);
                        if (storageFile is not null)
                            dragData.Add(DataTransferItem.CreateFile(storageFile));

                        dragData.Add(
                            DataTransferItem.Create(
                                DataFormat.CreateBytesApplicationFormat("jedplot.timeseries"),
                                series.ToBytes()
                            )
                        );

                        await DragDrop.DoDragDropAsync(evt, dragData, DragDropEffects.Copy);

                        _dragStarted = false;
                        _dragPointerPressedEventArgs = Option<PointerPressedEventArgs>.None;
                    });
                }
            })
            .DisposeWith(disposables);

        Signal
            .FromEventPattern<EventHandler<DragEventArgs>, DragEventArgs>(
                handler => DragDrop.AddDragOverHandler(view.GridMainDisplay, handler),
                handler => DragDrop.AddDragOverHandler(view.GridMainDisplay, handler)
            )
            .Subscribe(t =>
            {
                var args = t.EventArgs;
                args.DragEffects =
                    args.DataTransfer.Formats.Contains(DataFormat.Text)
                    || args.DataTransfer.Formats.Contains(DataFormat.File)
                        ? DragDropEffects.Copy
                        : DragDropEffects.None;
            })
            .DisposeWith(disposables);

        Signal
            .FromEventPattern<EventHandler<DragEventArgs>, DragEventArgs>(
                handler => DragDrop.AddDropHandler(view.GridMainDisplay, handler),
                handler => DragDrop.RemoveDropHandler(view.GridMainDisplay, handler)
            )
            .SubscribeAsync(async t =>
            {
                await SeriesDrop(t.EventArgs, viewModel);
            })
            .DisposeWith(disposables);
    }
}
