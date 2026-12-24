using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using JedPlotUtils.Avalonia.Components;
using JedPlotUtils.LiveCharts.ViewModels;
using JedPlotUtils.Models;
using LanguageExt;
using LiveChartsCore.Defaults;
using LiveChartsCore.Drawing;
using LiveChartsCore.Kernel;
using LiveChartsCore.Kernel.Events;
using LiveChartsCore.Kernel.Sketches;
using LiveChartsCore.SkiaSharpView.Avalonia;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;
using ReactiveUI.Primitives.Extensions;
using ReactiveUI.Primitives.ObservableEvents;
using ReactiveUI.Primitives.Signals;
using AV = Avalonia;
using SelectionMode = JedPlotUtils.Models.SelectionMode;

namespace JedPlotUtils.LiveCharts.Avalonia.Components;

public partial class TimeSeriesViewer : ATimeSeriesViewer<TimeSeriesViewerViewModel>
{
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

    private void PopulateFromViewModel(
        TimeSeriesViewer view,
        TimeSeriesViewerViewModel viewModel,
        MultipleDisposable disposables
    )
    {
        view.HierarchyGrid.ViewModel = viewModel.HierarchyGridViewModel;

        ApplyStyledProperties(view, viewModel);
        RegisterInteractions(viewModel, disposables);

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
                    $"Calling >>AdaptDisplayModeInteraction LIVECHARTS<< with {ctx.Input}"
                );
#endif
                SetHierarchyGridConstraints(
                    view.HierarchyGrid,
                    mode,
                    viewModel.HierarchyGridViewModel,
                    switchPositions
                );
                SetChartConstraints(view.CartesianChart, mode, switchPositions);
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
                handler => view.CartesianChart.PointerPressed += handler,
                handler => view.CartesianChart.PointerPressed -= handler
            )
            .Subscribe(t =>
            {
                var args = t.EventArgs;

                /* Only update selection from left click (except when selection is empty) and if selection mode allows it */
                if (
                    viewModel.SeriesSelectionMode == SelectionMode.None
                    || (!args.Properties.IsLeftButtonPressed && !viewModel.Selection.IsEmpty)
                )
                    return;

                var chart = (CartesianChart)t.Sender!;
                var pos = args.GetPosition(chart);

                // Convert Avalonia point → LiveCharts point
                var lvcPoint = new LvcPoint((float)pos.X, (float)pos.Y);

                // Hit test
                var found = chart.CoreChart.FindHoveredPointsBy(lvcPoint).ToSeq();

                if (found.IsEmpty)
                {
                    viewModel.Selection = LanguageExt.HashSet<Identifier>.Empty;
                    return;
                }

                viewModel.Selection = viewModel.SeriesSelectionMode switch
                {
                    SelectionMode.Single => viewModel
                        .Selection.Clear()
                        .Add((Identifier)found[0].Context.Series.Tag!),
                    SelectionMode.Multiple => viewModel.Selection.TryAdd(
                        (Identifier)found[0].Context.Series.Tag!
                    ),
                    _ => viewModel.Selection,
                };

                if (!viewModel.Selection.IsEmpty && args.Properties.IsLeftButtonPressed)
                {
                    _dragPointerPressedEventArgs = args;
                    _dragStarted = false;
                }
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
            .FromEvent<
                ChartPointHoverHandler,
                (
                    IChartView chart,
                    IEnumerable<ChartPoint>? newItems,
                    IEnumerable<ChartPoint>? oldItems
                )
            >(
                handler => (chart, newItems, oldItems) => handler((chart, newItems, oldItems)),
                h => view.CartesianChart.HoveredPointsChanged += h,
                h => view.CartesianChart.HoveredPointsChanged -= h
            )
            .Throttle(TimeSpan.FromMilliseconds(20))
            .Subscribe(x =>
            {
                var (_, newItems, _) = x;
                var nItems = newItems?.ToSeq() ?? Seq<ChartPoint>.Empty;
                if (!nItems.IsEmpty)
                {
                    var point = nItems[0];
                    if (
                        point.Context is
                        { DataSource: DateTimePoint dtp, Series.Tag: Identifier identifier }
                    )
                    {
                        viewModel.HoveredPoint = (identifier, DateOnly.FromDateTime(dtp.DateTime));
                    }
                    else
                    {
                        viewModel.HoveredPoint = Option<(Identifier, DateOnly)>.None;
                    }
                }
                else
                {
                    viewModel.HoveredPoint = Option<(Identifier, DateOnly)>.None;
                }
            })
            .DisposeWith(disposables);

        viewModel
            .HighlightChartPointInteraction.RegisterHandler(ctx =>
            {
                ctx.Input.IfSome(t =>
                {
                    var (identifier, period) = t;
                    var dateTime = period.ToDateTime(TimeOnly.MinValue);

                    var chartPoints = (
                        from s in view.CartesianChart.Series.Find(s =>
                            s.Tag?.Equals(identifier) == true
                        )
                        from pt in s.Fetch(view.CartesianChart.CoreChart)
                            .Where(p =>
                                p.Context.DataSource is DateTimePoint op && op.DateTime == dateTime
                            )
                        select pt
                    ).ToSeq();

                    /* Don't show tooltip when hovering any empty cell */
                    if (!chartPoints.IsEmpty && !chartPoints[0].IsEmpty)
                        view.CartesianChart.Tooltip?.Show(
                            chartPoints,
                            view.CartesianChart.CoreChart
                        );
                    else
                        view.CartesianChart.Tooltip?.Hide(view.CartesianChart.CoreChart);
                });

                ctx.Input.IfNone(() =>
                {
                    view.CartesianChart.Tooltip?.Hide(view.CartesianChart.CoreChart);
                });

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
                handler => view.CartesianChart.PointerReleased += handler,
                handler => view.CartesianChart.PointerReleased -= handler
            )
            .Subscribe(_ =>
            {
                _dragStarted = false;
                _dragPointerPressedEventArgs = Option<PointerPressedEventArgs>.None;
            })
            .DisposeWith(disposables);

        Signal
            .FromEventPattern<EventHandler<PointerEventArgs>, PointerEventArgs>(
                handler => view.CartesianChart.PointerMoved += handler,
                handler => view.CartesianChart.PointerMoved -= handler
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
                                ?.StorageProvider.TryGetFileFromPathAsync(filePath)!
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
