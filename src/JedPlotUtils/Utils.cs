using JDPlus.WS.Models;
using LanguageExt;

namespace JedPlotUtils;

public static class Utils
{
    public static double ToOADate(this DateOnly date) =>
        date.ToDateTime(TimeOnly.MinValue).ToOADate();

    public static DateOnly ToDateOnly(this double oaDate) =>
        DateOnly.FromDateTime(DateTime.FromOADate(oaDate));

    public static DateOnly FindClosestDate(this DateOnly date, Option<Frequency> frequency) =>
        frequency.Match(
            f => date.FindClosestDate(f),
            () => date.FindClosestDate(Frequency.Undefined)
        );

    /// <summary>
    /// Round the date to the nearest period start
    /// </summary>
    public static DateOnly FindClosestDate(this DateOnly date, Frequency frequency)
    {
        if (frequency == Frequency.Undefined)
            frequency = Frequency.Monthly;

        int monthsPerPeriod = 12 / (int)frequency;

        int startMonth = ((date.Month - 1) / monthsPerPeriod) * monthsPerPeriod + 1;

        var previous = new DateOnly(date.Year, startMonth, 1);
        var next = previous.AddMonths(monthsPerPeriod);

        return date.DayNumber - previous.DayNumber <= next.DayNumber - date.DayNumber
            ? previous
            : next;
    }
}
