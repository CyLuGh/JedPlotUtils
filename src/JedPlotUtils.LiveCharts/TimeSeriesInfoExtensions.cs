using System.Collections.ObjectModel;
using JDPlus.WS.Models;
using JedPlotUtils.Models;
using LanguageExt;
using LiveChartsCore.Defaults;
using MoreLinq.Extensions;

namespace JedPlotUtils.LiveCharts;

public static class TimeSeriesInfoExtensions
{
    public static ObservableCollection<DateTimePoint> GetPoints(
        this TimeSeriesInfo tsi,
        Seq<DateOnly> dates
    ) =>
        [
            .. dates.Map(date =>
            {
                var dt = date.ToDateTime(TimeOnly.MinValue);
                return tsi.Data.Find(
                    date,
                    x => new DateTimePoint(dt, x),
                    () => new DateTimePoint(dt, null)
                );
            }),
        ];

    public static ObservableCollection<DateTimePoint> GetPoints(this TimeSeriesInfo tsi)
    {
        var collection = new ObservableCollection<DateTimePoint>();

        var freq = tsi.Frequency.Match(f => f, () => tsi.Data.Keys.DetectFrequency());

        if (freq == Frequency.Undefined)
        {
            tsi.Data.ForEach(x =>
                collection.Add(new DateTimePoint(x.Key.ToDateTime(TimeOnly.MinValue), x.Value))
            );
        }
        else
        {
            var increment = freq.GetMonthIncrement();
            var end = tsi.Data.Max(x => x.Key);
            var date = tsi.Data.Min(x => x.Key);

            while (date <= end)
            {
                collection.Add(
                    new DateTimePoint(
                        date.ToDateTime(TimeOnly.MinValue),
                        tsi.Data.Find(date).MatchUnsafe<double?>(x => x, () => null)
                    )
                );
                date = date.AddMonths(increment);
            }
        }

        return collection;
    }
}
