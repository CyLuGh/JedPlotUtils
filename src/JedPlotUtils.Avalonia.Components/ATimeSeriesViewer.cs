using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using JedPlotUtils.Models;
using JedPlotUtils.ViewModels;
using LanguageExt;
using ReactiveUI.Avalonia;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Disposables;

namespace JedPlotUtils.Avalonia.Components;

public abstract class ATimeSeriesViewer<T> : ReactiveUserControl<T>
    where T : TimeSeriesViewerViewModelBase
{
    public abstract double RowHeaderWidth { get; set; }
    public abstract bool ShowStatusBar { get; set; }
    public abstract bool EnableDemetra { get; set; }
    public abstract bool Restricted { get; set; }
    public abstract DisplayMode DisplayMode { get; set; }
    public abstract bool HasThousandsSeparator { get; set; }
    public abstract byte Decimals { get; set; }
    public abstract LegendDisplay LegendDisplay { get; set; }
    public abstract string DateFormat { get; set; }
    public abstract string? Palette { get; set; }

    protected abstract ContentControl GetDialog();
    protected abstract ContentControl GetInfo();
    protected abstract Border GetBorder();

    protected bool _isLoaded;

    protected void RegisterInteractions(T viewModel, MultipleDisposable disposables)
    {
        viewModel
            .ShowSettingsInteraction.RegisterHandler(async ctx =>
            {
                var (settings, enableDemetra, restricted) = ctx.Input;
                var cvm = new TimeSeriesViewerConfigurationViewModel(
                    settings,
                    enableDemetra,
                    restricted
                );
                await OpenDialogAnimation(
                    viewModel,
                    new TimeSeriesViewerConfigurationView() { ViewModel = cvm },
                    700,
                    420
                );
                var res = await cvm.Result;
                ctx.SetOutput(res);
                await CloseDialogAnimation(viewModel);
            })
            .DisposeWith(disposables);

        viewModel.ClearInfoInteraction.RegisterHandler(ctx =>
        {
            GetInfo().Content = null;
            ctx.SetOutput(RxVoid.Default);
        });

        viewModel.ShowDisaggregationInfoInteraction.RegisterHandler(ctx =>
        {
            GetInfo().Content = new DisaggregationResultsInfoView() { DataContext = ctx.Input };
            ctx.SetOutput(RxVoid.Default);
        });

        viewModel
            .ShowConnectionSettingsInteraction.RegisterHandler(async ctx =>
            {
                var (settings, enableDemetra, restricted) = ctx.Input;
                var cvm = new TimeSeriesViewerConfigurationViewModel(
                    settings,
                    enableDemetra,
                    restricted
                );
                await OpenDialogAnimation(
                    viewModel,
                    new TimeSeriesViewerConnectionView() { ViewModel = cvm },
                    520,
                    220
                );
                var res = await cvm.Result;
                ctx.SetOutput(res);
                await CloseDialogAnimation(viewModel);
            })
            .DisposeWith(disposables);

        viewModel
            .GetDisaggregationRequestInteraction.RegisterHandler(async ctx =>
            {
                var dovm = new DisaggregationOptionsViewModel();
                await OpenDialogAnimation(
                    viewModel,
                    new DisaggregationOptionsView() { ViewModel = dovm },
                    700,
                    700
                );
                var res = await dovm.Result;
                ctx.SetOutput(res);
                await CloseDialogAnimation(viewModel);
            })
            .DisposeWith(disposables);

        viewModel
            .GetTramoRequestInteraction.RegisterHandler(async ctx =>
            {
                var tfovm = new TramoForecastOptionsViewModel();
                await OpenDialogAnimation(
                    viewModel,
                    new TramoForecastOptionsView() { ViewModel = tfovm },
                    700,
                    700
                );
                var res = await tfovm.Result;
                ctx.SetOutput(res);
                await CloseDialogAnimation(viewModel);
            })
            .DisposeWith(disposables);

        viewModel
            .RenameSeriesInteraction.RegisterHandler(async ctx =>
            {
                var rsvm = new RenameSeriesViewModel() { CurrentName = ctx.Input.Label };
                await OpenDialogAnimation(
                    viewModel,
                    new RenameSeriesView() { ViewModel = rsvm },
                    450,
                    280
                );
                var res = await rsvm.Result;
                ctx.SetOutput(res);
                await CloseDialogAnimation(viewModel);
            })
            .DisposeWith(disposables);

        viewModel
            .GetFrequencyChangeOptionsInteraction.RegisterHandler(async ctx =>
            {
                var tsbvm = new TimeSeriesBuilderViewModel();
                await OpenDialogAnimation(
                    viewModel,
                    new TimeSeriesBuilderView() { ViewModel = tsbvm },
                    450,
                    320
                );
                var res = await tsbvm.Result;
                ctx.SetOutput(res);
                await CloseDialogAnimation(viewModel);
            })
            .DisposeWith(disposables);

        viewModel
            .CopyToClipboardInteraction.RegisterHandler(async ctx =>
            {
                var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
                var series = ctx.Input;

                if (clipboard is not null)
                {
                    using var dataTransfer = new DataTransfer();
                    dataTransfer.Add(
                        DataTransferItem.Create(
                            DataFormat.CreateBytesApplicationFormat("jedplot.timeseries"),
                            series.ToBytes()
                        )
                    );

                    dataTransfer.Add(DataTransferItem.CreateText(series.ToCsv()));

                    var xmlss = series.ToXmlSpreadSheet();
                    dataTransfer.Add(
                        DataTransferItem.Create(
                            DataFormat.CreateStringPlatformFormat("application/vnd.ms-excel"),
                            xmlss
                        )
                    );

                    await clipboard.SetDataAsync(dataTransfer);
                }

                ctx.SetOutput(RxVoid.Default);
            })
            .DisposeWith(disposables);

        viewModel
            .PasteFromClipboardInteraction.RegisterHandler(async ctx =>
            {
                var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;

                if (clipboard is null)
                {
                    ctx.SetOutput(Seq<TimeSeriesInfo>.Empty);
                    return;
                }

                using var data = await clipboard.TryGetDataAsync().ConfigureAwait(false);

                var bytes =
                    await data?.TryGetValueAsync(
                        DataFormat.CreateBytesApplicationFormat("jedplot.timeseries")
                    )! ?? [];

                if (bytes.Length > 0)
                {
                    ctx.SetOutput(bytes.ToTimeSeriesInfo().ToSeq());
                    return;
                }

                /* Text format */
                var text = await data?.TryGetTextAsync()! ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(text))
                {
                    var series = text.FromCsv();
                    if (series.Length > 0)
                    {
                        ctx.SetOutput(series.ToSeq());
                        return;
                    }
                }

                /* File format */
                if (await data?.TryGetFilesAsync()! is { } files)
                {
                    await ParseIStorageItems(files, viewModel);
                }

                ctx.SetOutput(Seq<TimeSeriesInfo>.Empty);
            })
            .DisposeWith(disposables);
    }

    protected static void ApplyStyledProperties(ATimeSeriesViewer<T> view, T viewModel)
    {
        viewModel.Configuration = viewModel.Configuration.Match(
            s => s,
            () =>
                TimeSeriesViewerSettings.Default with
                {
                    DisplayMode = view.DisplayMode,
                    HasThousandsSeparators = view.HasThousandsSeparator,
                    Decimals = view.Decimals,
                    Legend = view.LegendDisplay,
                    DateFormat = view.DateFormat,
                    Palette = view.Palette,
                }
        );

        if (view._isLoaded)
            return;

        viewModel.EnableDemetra = view.EnableDemetra;
        viewModel.ShowStatusBar = view.ShowStatusBar;
        viewModel.Restricted = view.Restricted;

        view._isLoaded = true;
    }

    protected async Task OpenDialogAnimation(
        T viewModel,
        object? content,
        double width = 600,
        double height = 400
    )
    {
        GetDialog().Content = content;
        viewModel.IsDialogOpen = true;
        await Task.Delay(50);

        viewModel.DialogOpacity = 1;
        GetBorder().Width = width;
        GetBorder().Height = height;
    }

    protected async Task CloseDialogAnimation(T viewModel)
    {
        GetBorder().Width = 100;
        GetBorder().Height = 50;
        viewModel.DialogOpacity = 0;
        await Task.Delay(220);
        viewModel.IsDialogOpen = false;
        GetDialog().Content = null;
    }

    protected async Task SeriesDrop(DragEventArgs args, T viewModel)
    {
        /* Internal binary format */
        var bytes = args.DataTransfer.TryGetValue(
            DataFormat.CreateBytesApplicationFormat("jedplot.timeseries")
        );

        if (bytes?.Length > 0)
        {
            viewModel.Add(bytes.ToTimeSeriesInfo());
            return;
        }

        /* Text format */
        var text = args.DataTransfer.TryGetText();
        if (!string.IsNullOrWhiteSpace(text))
        {
            var series = text.FromCsv();
            if (series.Length > 0)
            {
                viewModel.Add(series);
                return;
            }
        }

        /* File format */
        if (args.DataTransfer.TryGetFiles() is { } files)
        {
            await ParseIStorageItems(files, viewModel);
        }
    }

    protected async Task ParseIStorageItems(IStorageItem[] files, T viewModel)
    {
        // TODO: check OpenOffice
        var stackPanel = new StackPanel()
        {
            Orientation = Orientation.Vertical,
            Spacing = 10d,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock()
                {
                    Text = "Parsing file content...",
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    FontSize = 18,
                },
                new ProgressBar()
                {
                    IsIndeterminate = true,
                    Height = 15,
                    Width = 250,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            },
        };

        await OpenDialogAnimation(viewModel, stackPanel, 450, 320);

        await Task.Run(() =>
        {
            foreach (var file in files)
            {
                var extension = Path.GetExtension(file.Path.LocalPath).ToLowerInvariant();
                switch (extension)
                {
                    case ".txt":
                    case ".csv":
                        {
                            var series = File.ReadAllText(file.Path.LocalPath).FromCsv();
                            if (series.Length > 0)
                                viewModel.Add(series);
                        }
                        break;

                    case ".xlsx":
                        {
                            var series = ExcelTimeSeriesInfoParser.FromExcel(file.Path.LocalPath);
                            if (series.Length > 0)
                                viewModel.Add(series);
                        }
                        break;
                }
            }
        });

        await CloseDialogAnimation(viewModel);
    }

    protected static void SetGridDefinitions(Grid grid, DisplayMode displayMode)
    {
        switch (displayMode)
        {
            case DisplayMode.BothVertical:
                grid.ColumnDefinitions = ColumnDefinitions.Parse("*");
                grid.RowDefinitions = RowDefinitions.Parse("2*,Auto,*");
                break;

            case DisplayMode.BothHorizontal:
                grid.ColumnDefinitions = ColumnDefinitions.Parse("2*,Auto,*");
                grid.RowDefinitions = RowDefinitions.Parse("*");
                break;

            case DisplayMode.None:
                grid.ColumnDefinitions = ColumnDefinitions.Parse("0,0,0");
                grid.RowDefinitions = RowDefinitions.Parse("0,0,0");
                break;

            default:
                grid.ColumnDefinitions = ColumnDefinitions.Parse("*");
                grid.RowDefinitions = RowDefinitions.Parse("*");
                break;
        }
    }

    protected static void SetHierarchyGridConstraints(
        HierarchyGrid.Avalonia.Grid hierarchyGrid,
        DisplayMode displayMode,
        HierarchyGrid.Definitions.HierarchyGridViewModel hierarchyGridViewModel,
        bool switchPositions
    )
    {
        switch (displayMode)
        {
            case DisplayMode.BothVertical:
                Grid.SetColumn(hierarchyGrid, 0);
                Grid.SetRow(hierarchyGrid, !switchPositions ? 2 : 0);
                hierarchyGridViewModel.IsTransposed = false;
                break;

            case DisplayMode.BothHorizontal:
                Grid.SetColumn(hierarchyGrid, !switchPositions ? 2 : 0);
                Grid.SetRow(hierarchyGrid, 0);
                hierarchyGridViewModel.IsTransposed = true;
                break;

            default:
                Grid.SetColumn(hierarchyGrid, 0);
                Grid.SetRow(hierarchyGrid, 0);
                hierarchyGridViewModel.IsTransposed = true;
                break;
        }
    }

    protected static void SetChartConstraints(
        Control chart,
        DisplayMode displayMode,
        bool switchPositions
    )
    {
        switch (displayMode)
        {
            case DisplayMode.BothVertical:
                Grid.SetColumn(chart, 0);
                Grid.SetRow(chart, !switchPositions ? 0 : 2);
                break;

            case DisplayMode.BothHorizontal:
                Grid.SetColumn(chart, !switchPositions ? 0 : 2);
                Grid.SetRow(chart, 0);
                break;

            default:
                Grid.SetColumn(chart, 0);
                Grid.SetRow(chart, 0);
                break;
        }
    }

    protected static void SetGridSplitterConstraints(GridSplitter splitter, DisplayMode displayMode)
    {
        switch (displayMode)
        {
            case DisplayMode.BothVertical:
                Grid.SetColumn(splitter, 0);
                Grid.SetRow(splitter, 1);

                splitter.VerticalAlignment = VerticalAlignment.Center;
                splitter.HorizontalAlignment = HorizontalAlignment.Stretch;

                splitter.ResizeBehavior = GridResizeBehavior.PreviousAndNext;
                splitter.ResizeDirection = GridResizeDirection.Rows;

                break;

            case DisplayMode.BothHorizontal:
                Grid.SetColumn(splitter, 1);
                Grid.SetRow(splitter, 0);

                splitter.VerticalAlignment = VerticalAlignment.Stretch;
                splitter.HorizontalAlignment = HorizontalAlignment.Center;

                splitter.ResizeBehavior = GridResizeBehavior.PreviousAndNext;
                splitter.ResizeDirection = GridResizeDirection.Columns;
                break;

            default:
                Grid.SetColumn(splitter, 0);
                Grid.SetRow(splitter, 0);
                break;
        }
    }
}
